namespace OD.GitHubUpdater;

/// <summary>Nature of a check or installation failure.</summary>
public enum UpdateErrorCode
{
    /// <summary>Missing or invalid configuration (<c>Owner</c>, <c>Repository</c>, <c>AssetName</c>, interval).</summary>
    InvalidConfiguration,

    /// <summary>The local version of the application is missing or unusable.</summary>
    InvalidLocalVersion,

    /// <summary>The metadata endpoint could not be reached (DNS, TLS, connection, GitHub quota).</summary>
    NetworkFailure,

    /// <summary>The metadata request exceeded the 15-second timeout.</summary>
    Timeout,

    /// <summary>GitHub answered that the API rate limit is exhausted or the request is forbidden.</summary>
    RateLimited,

    /// <summary>GitHub answered 404: unknown repository or release.</summary>
    RepositoryNotFound,

    /// <summary>GitHub answered something that is not a usable release document.</summary>
    InvalidResponse,
    /// <summary>A local file or directory could not be accessed, prepared or replaced.</summary>
    FileSystemFailure,
    /// <summary>An auxiliary process or the installed executable could not be launched.</summary>
    ProcessLaunchFailure,
    /// <summary>A concurrent update already holds the installation.</summary>
    Busy,
    /// <summary>Auxiliary mode was requested without a prepared update.</summary>
    NoPendingUpdate,
}

/// <summary>Explicit, actionable description of an update failure.</summary>
public sealed class UpdateDiagnostic
{
    private UpdateDiagnostic(UpdateErrorCode code, string message)
    {
        Code = code;
        Message = message;
    }

    /// <summary>Nature of the failure.</summary>
    public UpdateErrorCode Code { get; }

    /// <summary>Human-readable explanation of what happened and what to do.</summary>
    public string Message { get; }

    internal static UpdateDiagnostic InvalidConfiguration(string message) => new(UpdateErrorCode.InvalidConfiguration, message);

    internal static UpdateDiagnostic InvalidLocalVersion(string message) => new(UpdateErrorCode.InvalidLocalVersion, message);

    internal static UpdateDiagnostic NetworkFailure(string message) => new(UpdateErrorCode.NetworkFailure, message);

    internal static UpdateDiagnostic Timeout(string message) => new(UpdateErrorCode.Timeout, message);

    internal static UpdateDiagnostic RateLimited(string message) => new(UpdateErrorCode.RateLimited, message);

    internal static UpdateDiagnostic RepositoryNotFound(string message) => new(UpdateErrorCode.RepositoryNotFound, message);

    internal static UpdateDiagnostic InvalidResponse(string message) => new(UpdateErrorCode.InvalidResponse, message);

    internal static UpdateDiagnostic FileSystemFailure(string message) => new(UpdateErrorCode.FileSystemFailure, message);
    internal static UpdateDiagnostic ProcessLaunchFailure(string message) => new(UpdateErrorCode.ProcessLaunchFailure, message);
    internal static UpdateDiagnostic Busy(string message) => new(UpdateErrorCode.Busy, message);

    internal static UpdateDiagnostic NoPendingUpdate() =>
        new(UpdateErrorCode.NoPendingUpdate, "There is no update waiting to be installed. You can open the app as usual.");

    /// <summary>Code and message, ready to be logged by the host.</summary>
    public override string ToString() => $"{Code}: {Message}";
}
