namespace OD.GitHubUpdater.Internal;

/// <summary>Removes known staging files after logged completion and preserves the backup.</summary>
internal static class WorkingFolderCleaner
{
    internal static void Cleanup(string executablePath)
    {
        try
        {
            UpdateLayout.RequireLocalExecutable(executablePath);
            var workspace = UpdateLayout.ComputeWorkingFolder(executablePath);
            if (!Directory.Exists(workspace))
                return;

            UpdateLayout.RequirePlainEntry(workspace, directory: true);
            using var lease = UpdateLayout.TryAcquire(workspace);
            if (lease is not null)
                CleanupCompleted(executablePath, workspace);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            // A cleanup problem must never interrupt the host.
        }
    }

    internal static void CleanupCompleted(string target, string workspace)
    {
        foreach (var attempt in Directory.EnumerateDirectories(workspace))
        {
            if (!UpdateLayout.IsAttemptName(Path.GetFileName(attempt)))
                continue;

            try
            {
                UpdateLayout.RequirePlainEntry(attempt, directory: true);
                var marker = Path.Combine(attempt, UpdateLayout.CompletedFileName);
                if (!File.Exists(marker) || File.Exists(UpdateLayout.RecoveryPath(attempt)))
                    continue;

                UpdateLayout.RequirePlainEntry(marker, directory: false);
                var handoff = Path.Combine(attempt, UpdateLayout.HandoffFileName);
                var auxiliary = Path.Combine(attempt, Path.GetFileName(target));
                var staged = UpdateLayout.DownloadPath(attempt);
                foreach (var path in new[] { auxiliary, staged, handoff })
                    UpdateLayout.RequirePlainEntry(path, directory: false, allowMissing: true);

                if (new FileInfo(marker).Length != 0 || !File.Exists(UpdateLayout.ComputeBackupPath(target, workspace)))
                    continue;

                File.Delete(auxiliary);
                File.Delete(staged);
                File.Delete(handoff);
                File.Delete(marker);
                if (!Directory.EnumerateFileSystemEntries(attempt).Any())
                    Directory.Delete(attempt);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // A locked or uncertain attempt can be inspected later.
            }
        }
    }

    internal static void DiscardPreparation(string attempt, string target)
    {
        try
        {
            UpdateLayout.RequirePlainEntry(attempt, directory: true);
            foreach (var path in new[]
                     {
                         UpdateLayout.DownloadPath(attempt),
                         Path.Combine(attempt, Path.GetFileName(target)),
                         Path.Combine(attempt, UpdateLayout.HandoffFileName)
                     })
            {
                UpdateLayout.RequirePlainEntry(path, directory: false, allowMissing: true);
                File.Delete(path);
            }

            Directory.Delete(attempt, recursive: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Any unexpected entry is preserved.
        }
    }
}
