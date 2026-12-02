using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Stores the UTC date of the last network attempt in a small local file identified by the
/// repository, the asset and the EXE path. A persistence problem never blocks the host.
/// </summary>
internal sealed class CheckStateStore
{
    private readonly string _directory;
    private readonly string _fileName;

    internal CheckStateStore(
        string? directoryOverride,
        string owner,
        string repository,
        string assetName,
        string executablePath)
    {
        _directory = directoryOverride
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OD.GitHubUpdater");

        _fileName = "attempt-" + Sha256Hex(
            string.Concat("https://api.github.com/repos/", owner, "/", repository, "/releases/latest",
                          "|", assetName, "|", executablePath)) + ".state";
    }

    /// <summary>Name of the state file of this identity.</summary>
    internal string FileName => _fileName;

    /// <summary>Directory holding the last attempt date.</summary>
    internal string StateDirectoryPath => _directory;

    /// <summary>Checks and records the last attempt under a short-lived cross-process file lock.</summary>
    internal bool TryRecordAttempt(DateTimeOffset now, TimeSpan interval, bool force)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            using var lease = new FileStream(Path.Combine(_directory, _fileName + ".lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (!force && ReadLastAttempt(now) is { } last && now - last < interval)
                return false;

            WriteLastAttempt(now);
            return true;
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33)
        {
            return force;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Returns the last attempt date, or <c>null</c> when absent, invalid or in the future.</summary>
    internal DateTimeOffset? ReadLastAttempt(DateTimeOffset now)
    {
        try
        {
            var path = Path.Combine(_directory, _fileName);
            if (!File.Exists(path))
                return null;

            var text = File.ReadAllText(path);
            if (!DateTimeOffset.TryParse(
                    text,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var moment))
            {
                return null;
            }

            return moment > now ? null : moment;
        }
        catch
        {
            // Corrupted, unreadable or locked state: considered unset, the check proceeds.
            return null;
        }
    }

    /// <summary>Records the attempt date; any failure is swallowed so the host is never blocked.</summary>
    internal void WriteLastAttempt(DateTimeOffset now)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var path = Path.Combine(_directory, _fileName);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, now.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                File.Delete(temp);
            }
        }
        catch
        {
            // A persistence error must never block the host application (REQ-001-007).
        }
    }

    private static string Sha256Hex(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
