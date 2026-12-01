using System.Net.Http;
using OD.GitHubUpdater.Internal;

namespace OD.GitHubUpdater;

/// <summary>
/// Configuration of the update check. <see cref="Owner"/>, <see cref="Repository"/> and
/// <see cref="AssetName"/> are required; the other properties are optional.
/// </summary>
public sealed class UpdateOptions
{
    /// <summary>Repository owner (GitHub organization or user name).</summary>
    public string? Owner { get; set; }

    /// <summary>Repository name, without the owner.</summary>
    public string? Repository { get; set; }

    /// <summary>Exact name of the EXE asset attached to the release.</summary>
    public string? AssetName { get; set; }

    /// <summary>
    /// Stable reference version of the running application. When it is not supplied, the version
    /// of the entry assembly is used. The version of the library assembly is never used.
    /// </summary>
    public Version? CurrentVersion { get; set; }

    /// <summary>Frequency of the automatic checks. Default: 7 days. Must not be negative.</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromDays(7);

    // Internal test seams. They are not part of the shipped public surface and are never
    // required by an integrator.

    /// <summary>Simulated GitHub endpoint; <c>null</c> uses the real network.</summary>
    internal HttpMessageHandler? HttpMessageHandler { get; set; }

    /// <summary>Directory holding the last attempt date; <c>null</c> uses %LOCALAPPDATA%/OD.GitHubUpdater.</summary>
    internal string? StateDirectory { get; set; }

    /// <summary>Metadata timeout. The shipped default is 15 seconds.</summary>
    internal TimeSpan MetadataTimeout { get; set; } = GitHubReleaseClient.DefaultMetadataTimeout;

    /// <summary>Controlled clock.</summary>
    internal Func<DateTimeOffset> UtcNow { get; set; } = static () => DateTimeOffset.UtcNow;

    /// <summary>Local version source; <c>null</c> resolves the entry assembly version.</summary>
    internal Func<Version?>? LocalVersionResolver { get; set; }

    /// <summary>Validates the configuration. Returns a diagnostic when invalid, otherwise <c>null</c>.</summary>
    internal UpdateDiagnostic? Validate()
    {
        if (string.IsNullOrWhiteSpace(Owner))
            return UpdateDiagnostic.InvalidConfiguration("Owner is required and must not be empty.");
        if (string.IsNullOrWhiteSpace(Repository))
            return UpdateDiagnostic.InvalidConfiguration("Repository is required and must not be empty.");
        if (string.IsNullOrWhiteSpace(AssetName))
            return UpdateDiagnostic.InvalidConfiguration("AssetName is required and must not be empty.");
        if (CheckInterval < TimeSpan.Zero)
            return UpdateDiagnostic.InvalidConfiguration(
                $"CheckInterval must not be negative; received {CheckInterval}.");
        if (MetadataTimeout <= TimeSpan.Zero)
            return UpdateDiagnostic.InvalidConfiguration("The metadata timeout must be positive.");
        return null;
    }
}
