namespace OD.GitHubUpdater;

/// <summary>Result of <see cref="GitHubUpdater.CheckAsync"/>.</summary>
public sealed class CheckResult
{
    private CheckResult(CheckStatus status, UpdateInfo? update, UpdateDiagnostic? diagnostic)
    {
        Status = status;
        Update = update;
        Diagnostic = diagnostic;
    }

    /// <summary>Outcome of the check.</summary>
    public CheckStatus Status { get; }

    /// <summary>Update candidate when <see cref="Status"/> is <see cref="CheckStatus.UpdateAvailable"/>.</summary>
    public UpdateInfo? Update { get; }

    /// <summary>Explicit diagnostic when <see cref="Status"/> is <see cref="CheckStatus.Failed"/>.</summary>
    public UpdateDiagnostic? Diagnostic { get; }

    internal static CheckResult NotDue() => new(CheckStatus.NotDue, null, null);

    internal static CheckResult UpToDate() => new(CheckStatus.UpToDate, null, null);

    internal static CheckResult Available(UpdateInfo update) => new(CheckStatus.UpdateAvailable, update, null);

    internal static CheckResult Failed(UpdateDiagnostic diagnostic) => new(CheckStatus.Failed, null, diagnostic);
}
