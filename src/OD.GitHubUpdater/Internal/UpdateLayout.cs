using System.Security.Cryptography;
using System.Text;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Shared naming, layout and hashing helpers for the working folder. The folder name is derived
/// from the target EXE path so that one installation always maps to one predictable folder.
/// </summary>
internal static class UpdateLayout
{
    internal const string WorkingFolderPrefix = "OD.GitHubUpdater-";
    internal const string HandoffFileName = "handoff.json";
    internal const string NewFileSuffix = ".new";
    internal const string BackupSuffix = ".od-backup";

    internal static string ComputeWorkingFolder(string executablePath)
    {
        var fullPath = Path.GetFullPath(executablePath);
        var directory = Path.GetDirectoryName(fullPath) ?? string.Empty;
        return Path.Combine(directory, WorkingFolderPrefix + Sha256Hex(fullPath));
    }

    internal static string ComputeBackupPath(string executablePath, string workingFolder)
    {
        var fileName = Path.GetFileNameWithoutExtension(executablePath);
        return Path.Combine(workingFolder, fileName + BackupSuffix);
    }

    internal static string Sha256Hex(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    internal static string Sha256HexFile(string path)
    {
        using var stream = File.OpenRead(path);
        using var hash = SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(stream)).ToLowerInvariant();
    }

    /// <summary>True when the folder name is exactly the reserved prefix followed by a 64-hex hash.</summary>
    internal static bool IsWorkingFolderName(string? name)
    {
        if (string.IsNullOrEmpty(name) || !name.StartsWith(WorkingFolderPrefix, StringComparison.Ordinal))
            return false;

        var hash = name[WorkingFolderPrefix.Length..];
        if (hash.Length != 64)
            return false;

        foreach (var c in hash)
        {
            if (!Uri.IsHexDigit(c))
                return false;
        }

        return true;
    }

    /// <summary>True for UNC paths and their slash variants.</summary>
    internal static bool IsNetworkPath(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) ||
        path.StartsWith("//", StringComparison.Ordinal);

    /// <summary>True when the entry exists and is a reparse point (symlink, junction, mount point).</summary>
    internal static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>True when the file sits directly in the given folder.</summary>
    internal static bool IsInsideFolder(string filePath, string folder)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (string.IsNullOrEmpty(directory))
                return false;

            return string.Equals(
                Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
