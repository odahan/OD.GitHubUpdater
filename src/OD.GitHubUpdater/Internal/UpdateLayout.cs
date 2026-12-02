using System.Security.Cryptography;
using System.Text;

namespace OD.GitHubUpdater.Internal;

/// <summary>Derives all updater paths from the installed executable and the attempt directory.</summary>
internal static class UpdateLayout
{
    internal const string WorkingFolderPrefix = ".odu-";
    internal const string HandoffFileName = "handoff.json";
    internal const string NewFileSuffix = ".new";
    internal const string BackupSuffix = ".od-backup";
    internal const string CompletedFileName = "complete";
    private const int MaxLaunchPathLength = 259;

    internal static string ComputeWorkingFolder(string executablePath)
    {
        var path = Path.GetFullPath(executablePath);
        var key = Sha256Hex(path.ToUpperInvariant())[..24];
        return Path.Combine(Path.GetDirectoryName(path)!, WorkingFolderPrefix + key);
    }

    internal static string ComputeBackupPath(string executablePath, string workingFolder) =>
        Path.Combine(workingFolder, Path.GetFileNameWithoutExtension(executablePath) + BackupSuffix);

    internal static string AttemptName() => Guid.NewGuid().ToString("N")[..12];

    internal static bool IsAttemptName(string name) =>
        name.Length == 12 && name.All(Uri.IsHexDigit);

    internal static string DownloadPath(string attempt) => Path.Combine(attempt, "payload" + NewFileSuffix);

    internal static string RecoveryPath(string attempt) => Path.Combine(attempt, "previous" + BackupSuffix);

    internal static bool LaunchPathFits(string path) => path.Length <= MaxLaunchPathLength;

    internal static string Sha256Hex(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    internal static string Sha256HexFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    internal static bool SamePath(string actual, string expected) =>
        Path.IsPathFullyQualified(actual) &&
        string.Equals(Path.GetFullPath(actual), expected, StringComparison.OrdinalIgnoreCase);

    internal static void RequireLocalExecutable(string path)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.StartsWith("//", StringComparison.Ordinal) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Updates require a Windows EXE on a local NTFS volume.");
        }

        var drive = new DriveInfo(Path.GetPathRoot(path)!);
        if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable) ||
            !string.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Updates require a local NTFS volume. Network drives are unsupported.");
        }

        for (var directory = new DirectoryInfo(Path.GetDirectoryName(path)!); directory is not null; directory = directory.Parent)
            RequirePlainEntry(directory.FullName, directory: true);

        RequirePlainEntry(path, directory: false);
    }

    internal static void RequirePlainEntry(string path, bool directory, bool allowMissing = false)
    {
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (FileNotFoundException) when (allowMissing)
        {
            return;
        }
        catch (DirectoryNotFoundException) when (allowMissing)
        {
            return;
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException($"The update path is a reparse point: '{path}'.");
        if (((attributes & FileAttributes.Directory) != 0) != directory)
            throw new InvalidDataException($"The update path has an unexpected file type: '{path}'.");
    }

    internal static FileStream? TryAcquire(string workspace)
    {
        var path = Path.Combine(workspace, "lock");
        RequirePlainEntry(path, directory: false, allowMissing: true);
        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33)
        {
            return null;
        }
    }
}
