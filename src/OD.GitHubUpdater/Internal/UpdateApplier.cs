using System.ComponentModel;
using System.Diagnostics;

namespace OD.GitHubUpdater.Internal;

/// <summary>Applies the prepared update after the original host has exited.</summary>
internal static class UpdateApplier
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);
    private const int MaxHandoffBytes = 16 * 1024;

    internal static async Task<UpdateDiagnostic?> ApplyAsync(CancellationToken cancellationToken)
    {
        try
        {
            var auxiliary = Environment.ProcessPath;
            if (string.IsNullOrEmpty(auxiliary))
                return UpdateDiagnostic.InvalidConfiguration("The auxiliary process path could not be resolved.");

            if (ResolveAuxiliaryTarget(auxiliary) is null)
                return UpdateDiagnostic.NoPendingUpdate();

            UpdateLayout.RequireLocalExecutable(auxiliary);
            var attempt = Path.GetDirectoryName(auxiliary)!;
            var handoff = Path.Combine(attempt, UpdateLayout.HandoffFileName);
            UpdateLayout.RequirePlainEntry(handoff, directory: false);
            var facts = new FileInfo(handoff).Length <= MaxHandoffBytes
                ? HandoffFacts.Deserialize(File.ReadAllText(handoff))
                : null;
            if (facts is null)
                return UpdateDiagnostic.InvalidConfiguration("The update handoff is unreadable.");

            var layout = ValidateAuxiliaryLayout(auxiliary, attempt, facts, out var target);
            if (layout is not null)
                return layout;

            var wait = await WaitForParentAsync(facts.ParentProcessId, facts.ParentStartTime, cancellationToken)
                .ConfigureAwait(false);
            if (wait is not null)
                return wait;

            cancellationToken.ThrowIfCancellationRequested();
            return ApplyUnderLock(auxiliary, attempt, target, facts, cancellationToken);
        }
        catch (InvalidDataException ex)
        {
            return UpdateDiagnostic.InvalidConfiguration(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or ArgumentException)
        {
            return UpdateDiagnostic.FileSystemFailure($"The auxiliary update was stopped: {ex.Message}");
        }
    }

    private static UpdateDiagnostic? ApplyUnderLock(
        string auxiliary, string attempt, string target, HandoffFacts facts, CancellationToken cancellationToken)
    {
        var workspace = UpdateLayout.ComputeWorkingFolder(target);
        using var mutex = new Mutex(false, @"Global\OD.GitHubUpdater-" + Path.GetFileName(workspace));
        try
        {
            if (!mutex.WaitOne(WaitTimeout))
                return UpdateDiagnostic.Busy("Another update is replacing this installation.");
        }
        catch (AbandonedMutexException)
        {
            mutex.ReleaseMutex();
            return UpdateDiagnostic.Busy("A previous replacement was interrupted. Inspect the recovery files before retrying.");
        }

        try
        {
            var layout = ValidateAuxiliaryLayout(auxiliary, attempt, facts, out _);
            if (layout is not null)
                return layout;

            using var lease = UpdateLayout.TryAcquire(workspace);
            if (lease is null)
                return UpdateDiagnostic.Busy("Another update is using this installation.");

            var backup = UpdateLayout.ComputeBackupPath(target, workspace);
            UpdateLayout.RequirePlainEntry(backup, directory: false, allowMissing: true);
            cancellationToken.ThrowIfCancellationRequested();
            var replacement = ReplaceTarget(facts, target, backup);
            if (replacement is not null)
                return replacement;

            var restart = Restart(target, facts.OriginalWorkingDirectory, backup);
            if (restart is not null)
                return restart;

            try
            {
                using var marker = new FileStream(
                    Path.Combine(attempt, UpdateLayout.CompletedFileName), FileMode.CreateNew);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A missing marker preserves the staging directory for later inspection.
            }

            return null;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    internal static UpdateDiagnostic? ValidateAuxiliaryLayout(
        string auxiliary, string attempt, HandoffFacts facts, out string target)
    {
        target = string.Empty;
        try
        {
            UpdateLayout.RequireLocalExecutable(auxiliary);
            var candidate = ResolveAuxiliaryTarget(auxiliary);
            if (candidate is null || !UpdateLayout.SamePath(attempt, Path.GetDirectoryName(auxiliary)!))
                return UpdateDiagnostic.InvalidConfiguration("The auxiliary process is outside its reserved update directory.");

            if (!UpdateLayout.SamePath(facts.TargetPath, candidate) ||
                !UpdateLayout.SamePath(facts.NewFilePath, UpdateLayout.DownloadPath(attempt)) ||
                !UpdateLayout.SamePath(facts.BackupPath, UpdateLayout.RecoveryPath(attempt)))
            {
                return UpdateDiagnostic.InvalidConfiguration("The handoff paths do not match the reserved update layout.");
            }

            UpdateLayout.RequireLocalExecutable(candidate);
            UpdateLayout.RequirePlainEntry(facts.NewFilePath, directory: false);
            UpdateLayout.RequirePlainEntry(facts.BackupPath, directory: false, allowMissing: true);
            if (facts.ParentProcessId <= 0 || facts.ParentStartTime == default ||
                !Path.IsPathFullyQualified(facts.OriginalWorkingDirectory) ||
                Sha256Digest.Normalize(facts.TargetOriginalHash) != facts.TargetOriginalHash || facts.TargetOriginalHash is null)
            {
                return UpdateDiagnostic.InvalidConfiguration("The update handoff is missing the original process or file identity.");
            }

            target = candidate;
            return null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return UpdateDiagnostic.InvalidConfiguration($"The auxiliary layout is unusable: {ex.Message}");
        }
    }

    private static string? ResolveAuxiliaryTarget(string auxiliary)
    {
        var attempt = Path.GetDirectoryName(auxiliary);
        if (attempt is null || !UpdateLayout.IsAttemptName(Path.GetFileName(attempt)))
            return null;

        var workspace = Path.GetDirectoryName(attempt);
        var installation = workspace is null ? null : Path.GetDirectoryName(workspace);
        if (workspace is null || installation is null)
            return null;

        var target = Path.Combine(installation, Path.GetFileName(auxiliary));
        return UpdateLayout.SamePath(workspace, UpdateLayout.ComputeWorkingFolder(target)) ? target : null;
    }

    private static Task<UpdateDiagnostic?> WaitForParentAsync(
        int pid, DateTimeOffset start, CancellationToken token) =>
        WaitForParentAsync(pid, start, WaitTimeout, token);

    internal static async Task<UpdateDiagnostic?> WaitForParentAsync(
        int pid, DateTimeOffset start, TimeSpan timeout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (pid <= 0 || start == default)
            return UpdateDiagnostic.InvalidConfiguration("The original process identity is missing.");

        Process process;
        try
        {
            process = Process.GetProcessById(pid);
        }
        catch (ArgumentException)
        {
            return null; // No process with this ID exists.
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return UpdateDiagnostic.FileSystemFailure($"The original process could not be observed: {ex.Message}");
        }

        using (process)
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            deadline.CancelAfter(timeout);
            try
            {
                if (process.HasExited)
                    return null;
                if (process.StartTime.ToUniversalTime() != start.UtcDateTime)
                    return UpdateDiagnostic.InvalidConfiguration("The original process ID was recycled. The update was stopped.");

                await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
                return null;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                return UpdateDiagnostic.Timeout($"The original process did not exit within {timeout.TotalSeconds:0.###} seconds.");
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                return UpdateDiagnostic.FileSystemFailure($"The original process could not be observed: {ex.Message}");
            }
        }
    }

    internal static UpdateDiagnostic? ValidateBeforeReplace(HandoffFacts facts, string? targetPath = null)
    {
        var target = targetPath ?? facts.TargetPath;
        try
        {
            if (facts.ExpectedSize is <= 0 or > UpdateDownloader.MaxSizeBytes ||
                !File.Exists(facts.NewFilePath) ||
                new FileInfo(facts.NewFilePath).Length != facts.ExpectedSize ||
                !Matches(facts.NewFilePath, facts.ExpectedDigest))
            {
                return UpdateDiagnostic.InvalidResponse("The staged update does not match the expected size and SHA-256.");
            }

            if (!Matches(target, facts.TargetOriginalHash))
                return UpdateDiagnostic.InvalidResponse("The installed EXE changed since this update was prepared.");

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UpdateDiagnostic.FileSystemFailure($"The installed or staged EXE could not be read (possibly locked): {ex.Message}");
        }
    }

    internal static UpdateDiagnostic? ReplaceTarget(HandoffFacts facts, string? targetPath = null, string? backup = null)
    {
        var target = targetPath ?? facts.TargetPath;
        var validation = ValidateBeforeReplace(facts, target);
        if (validation is not null)
            return validation;

        var recovery = facts.BackupPath;
        try
        {
            if (File.Exists(recovery))
                return UpdateDiagnostic.FileSystemFailure($"Recovery file already exists at '{recovery}'. Inspect it before retrying.");

            File.Replace(facts.NewFilePath, target, recovery, ignoreMetadataErrors: false);
            if (!Matches(recovery, facts.TargetOriginalHash) || !Matches(target, facts.ExpectedDigest))
                return UpdateDiagnostic.FileSystemFailure(DescribeFiles(facts, target, backup));

            if (backup is not null)
                File.Move(recovery, backup, overwrite: true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UpdateDiagnostic.FileSystemFailure($"Replacement did not complete: {ex.Message} {DescribeFiles(facts, target, backup)}");
        }
    }

    private static bool Matches(string path, string? digest) =>
        digest is not null && File.Exists(path) &&
        string.Equals(UpdateLayout.Sha256HexFile(path), digest, StringComparison.OrdinalIgnoreCase);

    private static string DescribeFiles(HandoffFacts facts, string target, string? previousBackup)
    {
        var paths = $"Inspect '{target}' and the recovery file '{facts.BackupPath}' before launching.";
        if (previousBackup is not null)
            paths += $" The last backup location is '{previousBackup}'.";

        try
        {
            if (Matches(target, facts.TargetOriginalHash))
                return $"The previous EXE is still installed. {paths}";
            if (Matches(target, facts.ExpectedDigest) && Matches(facts.BackupPath, facts.TargetOriginalHash))
                return $"The new EXE is installed and the previous EXE is verified in the recovery file. {paths}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The verification could not read one of the files.
        }

        return $"The recovery state could not be confirmed. {paths}";
    }

    private static UpdateDiagnostic? Restart(string target, string workingDirectory, string backup)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = target,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
            });
            if (process is not null)
                return null;

            return UpdateDiagnostic.ProcessLaunchFailure($"No process was created for '{target}'. Restore the previous EXE from '{backup}' if needed.");
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            return UpdateDiagnostic.ProcessLaunchFailure(
                $"The new EXE could not be launched: {ex.Message}. Restore the previous EXE from '{backup}' if needed.");
        }
    }
}
