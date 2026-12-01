namespace OD.GitHubUpdater;

/// <summary>Status of a check produced by <see cref="GitHubUpdater.CheckAsync"/>.</summary>
public enum CheckStatus
{
    /// <summary>The <see cref="UpdateOptions.CheckInterval"/> has not elapsed; no network call was made.</summary>
    NotDue,

    /// <summary>No newer stable release with the expected asset was found.</summary>
    UpToDate,

    /// <summary>A newer stable release carries the expected asset; the candidate is available.</summary>
    UpdateAvailable,

    /// <summary>The check could not be completed; see the diagnostic.</summary>
    Failed,
}
