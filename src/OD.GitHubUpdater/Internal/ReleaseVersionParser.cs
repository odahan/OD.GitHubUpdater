using System.Text.RegularExpressions;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Parses and compares versions with <see cref="System.Version"/>: never lexicographically.
/// Three or four numeric components are accepted, a missing fourth counts as zero, the
/// <c>v</c>/<c>V</c> prefix and the <c>+</c> build metadata are stripped, and prereleases,
/// non-numeric tags and invalid formats are refused.
/// </summary>
internal static partial class ReleaseVersionParser
{
    [GeneratedRegex(@"^\d{1,10}(\.\d{1,10}){2,3}$")]
    private static partial Regex StableVersionRegex();

    /// <summary>Parses a release tag into a normalized stable version.</summary>
    internal static bool TryParse(string? tag, out Version version)
    {
        version = null!;

        if (string.IsNullOrWhiteSpace(tag))
            return false;

        var value = tag.Trim();

        var metadata = value.IndexOf('+');
        if (metadata >= 0)
            value = value[..metadata];

        if (value.Length > 0 && (value[0] == 'v' || value[0] == 'V'))
            value = value[1..];

        value = value.Trim();

        // A hyphen is the prerelease marker (1.5.0-beta.1): prereleases are refused.
        if (value.Length == 0 || value.Contains('-') || !StableVersionRegex().IsMatch(value))
            return false;

        if (!Version.TryParse(value, out var parsed))
            return false;

        version = Normalize(parsed);
        return true;
    }

    /// <summary>Pads a version to four components so that 1.4.2 equals 1.4.2.0.</summary>
    internal static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));

    /// <summary>Strict superiority of the remote version over the current one.</summary>
    internal static bool IsRemoteNewer(Version remote, Version current) =>
        Normalize(remote).CompareTo(Normalize(current)) > 0;
}
