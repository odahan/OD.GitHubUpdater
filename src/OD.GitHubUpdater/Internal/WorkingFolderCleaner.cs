namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Cleans the library's own working folder at the next normal startup. Only files created by the
/// library and no longer in use are removed; backups are always preserved, and any uncertain state
/// (pending or corrupted handoff) leaves every file untouched. No user folder is ever scanned.
/// </summary>
internal static class WorkingFolderCleaner
{
    /// <summary>Runs the conservative cleanup for the given running executable path. Never throws.</summary>
    internal static void Cleanup(string executablePath)
    {
        try
        {
            if (string.IsNullOrEmpty(executablePath))
                return;

            var workingFolder = ResolveWorkingFolder(executablePath);
            if (!Directory.Exists(workingFolder))
                return;

            var handoffPath = Path.Combine(workingFolder, UpdateLayout.HandoffFileName);

            // Uncertain state: a handoff exists but could not be read, or the target was not yet
            // replaced. Preserve everything rather than risk deleting files still needed.
            if (File.Exists(handoffPath))
            {
                var facts = HandoffFacts.Deserialize(File.ReadAllText(handoffPath));
                if (facts is null)
                    return;
                if (!ReplacementCompleted(facts))
                    return;
            }

            // Safe to remove the library's temporary files. Backups are never deleted here.
            var runningAuxiliary = IsInsideFolder(executablePath, workingFolder);
            var auxiliaryPath = Path.Combine(workingFolder, Path.GetFileName(executablePath));
            if (!runningAuxiliary && File.Exists(auxiliaryPath))
                TryDeleteFile(auxiliaryPath);

            foreach (var newFile in Directory.EnumerateFiles(workingFolder, "*" + UpdateLayout.NewFileSuffix))
                TryDeleteFile(newFile);

            if (File.Exists(handoffPath))
                TryDeleteFile(handoffPath);
        }
        catch
        {
            // Cleanup must never block nor crash the host.
        }
    }

    private static string ResolveWorkingFolder(string executablePath)
    {
        var fullPath = Path.GetFullPath(executablePath);
        var directory = Path.GetDirectoryName(fullPath) ?? string.Empty;
        var directoryName = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        // Auxiliary mode: the running copy already lives inside its own working folder.
        if (directoryName.StartsWith(UpdateLayout.WorkingFolderPrefix, StringComparison.OrdinalIgnoreCase))
            return directory;

        return UpdateLayout.ComputeWorkingFolder(fullPath);
    }

    private static bool ReplacementCompleted(HandoffFacts facts)
    {
        if (!File.Exists(facts.TargetPath))
            return false;
        if (string.IsNullOrEmpty(facts.TargetOriginalHash))
            return false;

        var current = UpdateLayout.Sha256HexFile(facts.TargetPath);
        return !string.Equals(current, facts.TargetOriginalHash, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInsideFolder(string path, string folder)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
        return string.Equals(
            Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
            // Locked or running file: preserve it rather than force anything.
        }
    }
}
