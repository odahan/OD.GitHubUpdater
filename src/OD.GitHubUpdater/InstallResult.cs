namespace OD.GitHubUpdater;

/// <summary>Result of <see cref="GitHubUpdater.InstallAsync"/>.</summary>
public sealed class InstallResult
{
    private InstallResult(InstallStatus status, UpdateDiagnostic? diagnostic)
    {
        Status = status;
        Diagnostic = diagnostic;
    }

    /// <summary>Outcome of the installation preparation.</summary>
    public InstallStatus Status { get; }

    /// <summary>Explicit diagnostic when <see cref="Status"/> is <see cref="InstallStatus.Failed"/>.</summary>
    public UpdateDiagnostic? Diagnostic { get; }

    internal static InstallResult ReadyToExit() => new(InstallStatus.ReadyToExit, null);

    internal static InstallResult Cancelled() => new(InstallStatus.Cancelled, null);

    internal static InstallResult Failed(UpdateDiagnostic diagnostic) => new(InstallStatus.Failed, diagnostic);
}

/// <summary>Status of an installation produced by <see cref="GitHubUpdater.InstallAsync"/>.</summary>
public enum InstallStatus
{
    /// <summary>The download and preparation succeeded. The host may now exit; the auxiliary process
    /// performs the replacement and the restart once the host has left.</summary>
    ReadyToExit,

    /// <summary>The host refused to shut down (<see cref="Func{TResult}"/> returned <c>false</c>).
    /// The initial EXE is left intact and no auxiliary process is started.</summary>
    Cancelled,

    /// <summary>The installation could not be prepared or executed; see the diagnostic.</summary>
    Failed,
}
