using System.Diagnostics;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Runs the auxiliary update mode: waits for the host to exit, revalidates the downloaded file,
/// replaces the target EXE under a named mutex with a single backup, and restarts the installed
/// EXE. This code runs in the auxiliary copy launched with <c>--od-update-apply</c>.
/// </summary>
internal static class UpdateApplier
{
    private static readonly TimeSpan ParentWaitTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Entry point for the auxiliary process. Returns <c>null</c> on success, otherwise a
    /// diagnostic that the host (or the auxiliary process itself) can report. No file sharing,
    /// access or disk error may escape as an unhandled exception (REQ-002-013).</summary>
    internal static async Task<UpdateDiagnostic?> ApplyAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ApplyCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return UpdateDiagnostic.NetworkFailure(
                $"The auxiliary update failed unexpectedly: {ex.Message}. The installed EXE may be unchanged; inspect the working folder and the backup before launching it.");
        }
    }

    private static async Task<UpdateDiagnostic?> ApplyCoreAsync(CancellationToken cancellationToken)
    {
        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executablePath))
            return UpdateDiagnostic.InvalidConfiguration("The auxiliary process path could not be resolved.");

        var workingFolder = Path.GetDirectoryName(executablePath);
        if (string.IsNullOrEmpty(workingFolder))
            return UpdateDiagnostic.InvalidConfiguration("The auxiliary working folder could not be resolved.");

        var factsPath = Path.Combine(workingFolder, UpdateLayout.HandoffFileName);
        if (!File.Exists(factsPath))
            return UpdateDiagnostic.InvalidConfiguration("The handoff facts are missing; the replacement cannot proceed.");

        HandoffFacts? facts;
        try
        {
            facts = HandoffFacts.Deserialize(File.ReadAllText(factsPath));
        }
        catch (Exception ex)
        {
            return UpdateDiagnostic.InvalidConfiguration(
                $"The handoff facts could not be read: {ex.Message}. The replacement cannot proceed.");
        }

        if (facts is null)
            return UpdateDiagnostic.InvalidConfiguration("The handoff facts are unreadable; the replacement cannot proceed.");

        // 0. Derive and validate the target from the auxiliary's own folder and file name. No
        // replacement path comes from the handoff file or from GitHub.
        var layoutDiagnostic = ValidateAuxiliaryLayout(executablePath, workingFolder, facts, out var targetPath);
        if (layoutDiagnostic is not null)
            return layoutDiagnostic;

        // 1. Wait for the real termination of the parent, bounded, without killing anything.
        var waitDiagnostic = await WaitForParentAsync(facts.ParentProcessId, facts.ParentStartTime, cancellationToken);
        if (waitDiagnostic is not null)
            return waitDiagnostic;

        // 2. Revalidate the downloaded file and the initial EXE hash under a named mutex.
        var validateDiagnostic = ValidateBeforeReplace(facts, targetPath);
        if (validateDiagnostic is not null)
            return validateDiagnostic;

        // 3. Replace under a named mutex derived from the target path.
        var replaceDiagnostic = ReplaceTarget(facts, targetPath);
        if (replaceDiagnostic is not null)
            return replaceDiagnostic;

        // 4. Restart the installed EXE at its original path and working directory.
        return RestartInstalledExe(facts, targetPath);
    }

    /// <summary>
    /// Validates that the auxiliary copy lives in the reserved working folder derived from the
    /// target, that the target stored in the handoff is exactly the parent folder plus the
    /// auxiliary file name, and that the downloaded file and backup stay inside the working
    /// folder. Network paths and reparse points are refused.
    /// </summary>
    internal static UpdateDiagnostic? ValidateAuxiliaryLayout(
        string executablePath,
        string workingFolder,
        HandoffFacts facts,
        out string targetPath)
    {
        targetPath = string.Empty;

        try
        {
            if (UpdateLayout.IsNetworkPath(workingFolder))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The auxiliary working folder is a network path; the replacement is refused.");

            if (!Directory.Exists(workingFolder))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The auxiliary working folder does not exist; the replacement is refused.");

            if (UpdateLayout.IsReparsePoint(workingFolder))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The auxiliary working folder is a reparse point; the replacement is refused.");

            if (!UpdateLayout.IsWorkingFolderName(Path.GetFileName(workingFolder)))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The auxiliary working folder does not follow the reserved layout; the replacement is refused.");

            var parent = Directory.GetParent(workingFolder)?.FullName;
            if (string.IsNullOrEmpty(parent))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The installation folder could not be resolved from the auxiliary layout.");

            var derivedTarget = Path.Combine(parent, Path.GetFileName(executablePath));
            if (string.IsNullOrWhiteSpace(facts.TargetPath))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The handoff does not designate the installed EXE; the replacement is refused.");

            if (!string.Equals(
                    Path.GetFullPath(derivedTarget),
                    Path.GetFullPath(facts.TargetPath),
                    StringComparison.OrdinalIgnoreCase))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The handoff target does not match the auxiliary folder and file name; the replacement is refused.");

            if (string.IsNullOrWhiteSpace(facts.NewFilePath) ||
                !UpdateLayout.IsInsideFolder(facts.NewFilePath, workingFolder))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The downloaded file is not inside the auxiliary working folder; the replacement is refused.");

            if (!string.IsNullOrWhiteSpace(facts.BackupPath) &&
                !UpdateLayout.IsInsideFolder(facts.BackupPath, workingFolder))
                return UpdateDiagnostic.InvalidConfiguration(
                    "The backup path is not inside the auxiliary working folder; the replacement is refused.");

            targetPath = derivedTarget;
            return null;
        }
        catch (Exception ex)
        {
            return UpdateDiagnostic.InvalidConfiguration(
                $"The auxiliary layout could not be validated: {ex.Message}. The replacement is refused.");
        }
    }

    internal static Task<UpdateDiagnostic?> WaitForParentAsync(
        int parentPid,
        DateTimeOffset parentStartTime,
        CancellationToken cancellationToken) =>
        WaitForParentAsync(parentPid, parentStartTime, ParentWaitTimeout, cancellationToken);

    internal static async Task<UpdateDiagnostic?> WaitForParentAsync(
        int parentPid,
        DateTimeOffset parentStartTime,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        Process? parent = null;
        try
        {
            try
            {
                parent = Process.GetProcessById(parentPid);
            }
            catch
            {
                // The parent already exited before we could open it: nothing to wait for.
                return null;
            }

            // Guard against PID recycling: the start identity must match.
            if (!parentStartTime.Equals(default) && !parent.StartTime.Equals(parentStartTime.DateTime))
                return UpdateDiagnostic.NetworkFailure(
                    $"The parent process (PID {parentPid}) was recycled; the replacement is abandoned for safety.");

            var deadline = DateTimeOffset.UtcNow + timeout;
            while (DateTimeOffset.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    parent.Refresh();
                }
                catch
                {
                    // The parent is gone.
                    return null;
                }

                if (parent.HasExited)
                    return null;

                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }

            return UpdateDiagnostic.Timeout(
                $"The parent process (PID {parentPid}) did not exit within {timeout.TotalSeconds:0.###} seconds; the replacement is abandoned.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return UpdateDiagnostic.NetworkFailure($"Could not observe the parent process: {ex.Message}");
        }
        finally
        {
            parent?.Dispose();
        }
    }

    internal static UpdateDiagnostic? ValidateBeforeReplace(HandoffFacts facts, string? targetPath = null)
    {
        var target = targetPath ?? facts.TargetPath;

        try
        {
            // Revalidate the downloaded file: size and SHA-256.
            if (!File.Exists(facts.NewFilePath))
                return UpdateDiagnostic.InvalidResponse("The downloaded update file is missing; replacement aborted.");

            var downloadInfo = new FileInfo(facts.NewFilePath);
            if (downloadInfo.Length != facts.ExpectedSize)
                return UpdateDiagnostic.InvalidResponse(
                    $"The downloaded file size ({downloadInfo.Length:#,##0}) does not match the expected size ({facts.ExpectedSize:#,##0}); replacement aborted.");

            var downloadDigest = UpdateLayout.Sha256HexFile(facts.NewFilePath);
            if (!string.Equals(downloadDigest, facts.ExpectedDigest, StringComparison.OrdinalIgnoreCase))
                return UpdateDiagnostic.InvalidResponse(
                    "The downloaded file digest does not match the expected digest; replacement aborted.");

            // Revalidate the initial EXE hash: the target must not have changed since preparation.
            if (facts.TargetOriginalHash is { } originalHash && File.Exists(target))
            {
                var targetDigest = UpdateLayout.Sha256HexFile(target);
                if (!string.Equals(targetDigest, originalHash, StringComparison.OrdinalIgnoreCase))
                    return UpdateDiagnostic.InvalidResponse(
                        "The target EXE changed since preparation; the previously installed version is not overwritten.");
            }

            return null;
        }
        catch (Exception ex)
        {
            // A sharing violation, a scanner lock or an access denial must be a clean
            // abandonment, never an unhandled exception in the auxiliary process.
            return UpdateDiagnostic.NetworkFailure(
                $"The downloaded file or the installed EXE could not be read (locked, sharing violation or access denied): {ex.Message}. The replacement is abandoned and the recovery files are kept. The previous version is kept at '{facts.BackupPath}'.");
        }
    }

    internal static UpdateDiagnostic? ReplaceTarget(HandoffFacts facts, string? targetPath = null)
    {
        var target = targetPath ?? facts.TargetPath;
        var mutexName = "OD.GitHubUpdater.Replace." + UpdateLayout.Sha256Hex(target);

        using var mutex = new Mutex(true, mutexName, out var createdNew);
        if (!createdNew)
        {
            // A concurrent replacement of the same installation is already running: bounded abandonment.
            if (!mutex.WaitOne(ParentWaitTimeout))
                return UpdateDiagnostic.Timeout(
                    "Another replacement of the same installation is already running; this attempt is abandoned.");
        }

        try
        {
            // Revalidate once more under the lock.
            var validateDiagnostic = ValidateBeforeReplace(facts, target);
            if (validateDiagnostic is not null)
                return validateDiagnostic;

            // Prepare a non-executable backup name inside the working folder.
            var backupPath = facts.BackupPath;
            if (string.IsNullOrEmpty(backupPath))
            {
                var directory = Path.GetDirectoryName(facts.NewFilePath) ?? Path.GetDirectoryName(target) ?? string.Empty;
                var fileName = Path.GetFileNameWithoutExtension(target);
                backupPath = Path.Combine(directory, fileName + UpdateLayout.BackupSuffix);
            }

            // File.Replace moves the new file over the target and keeps the old target as backup.
            // The target is never deleted first.
            try
            {
                File.Replace(facts.NewFilePath, target, backupPath, ignoreMetadataErrors: true);
            }
            catch (Exception ex)
            {
                // An exception from File.Replace is not a guarantee of target integrity: inspect
                // the state and report accurately rather than declaring success.
                return UpdateDiagnostic.NetworkFailure(
                    $"The replacement of '{target}' failed: {ex.Message}. {InspectReplacementState(facts, target, backupPath)}");
            }

            return null;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static string InspectReplacementState(HandoffFacts facts, string target, string backupPath)
    {
        try
        {
            var sourceStillThere = File.Exists(facts.NewFilePath);
            var targetExists = File.Exists(target);
            var backupExists = File.Exists(backupPath);

            if (!sourceStillThere && targetExists && backupExists)
                return $"The new file was moved and the backup is at '{backupPath}'; verify the installed version before launching.";

            if (sourceStillThere && targetExists)
                return $"The downloaded file is still present and the installed EXE was not replaced; the previous version is intact" +
                       (backupExists ? $" and its backup is at '{backupPath}'." : ".");

            return $"The on-disk state is uncertain (downloaded file present: {sourceStillThere}, target present: {targetExists}, backup present: {backupExists}). " +
                   $"Inspect '{target}' and '{backupPath}' before launching.";
        }
        catch
        {
            return $"Inspect '{target}' and '{backupPath}' before launching.";
        }
    }

    private static UpdateDiagnostic? RestartInstalledExe(HandoffFacts facts, string targetPath)
    {
        if (!File.Exists(targetPath))
            return UpdateDiagnostic.NetworkFailure(
                $"The installed EXE '{targetPath}' could not be found after replacement. The previous version is kept at '{facts.BackupPath}'.");

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = targetPath,
                WorkingDirectory = string.IsNullOrEmpty(facts.OriginalWorkingDirectory)
                    ? Path.GetDirectoryName(targetPath) ?? string.Empty
                    : facts.OriginalWorkingDirectory,
                UseShellExecute = false,
            });
        }
        catch (Exception ex)
        {
            return UpdateDiagnostic.NetworkFailure(
                $"The replacement succeeded but the new version could not be started: {ex.Message}. The previous version is kept at '{facts.BackupPath}'; copy it over '{targetPath}' to restore.");
        }

        return null;
    }
}
