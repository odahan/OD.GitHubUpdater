using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using OD.GitHubUpdater.Internal;

namespace OD.GitHubUpdater;

/// <summary>
/// Public facade of the library: auxiliary mode recognition and update check.
/// The surface stays limited to the operations of specification 5.2.
/// </summary>
public sealed class GitHubUpdater
{
    /// <summary>Argument that switches the process into auxiliary update mode.</summary>
    public const string ReservedArgument = "--od-update-apply";

    private readonly UpdateOptions _options;

    /// <summary>Creates an updater from a configuration.</summary>
    public GitHubUpdater(UpdateOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Must be called at the entry point, before any normal initialization (UI, DI,
    /// single-instance mutex, business code). Returns <c>true</c> when the reserved argument is
    /// present: the process must stop without starting the application nor activating an
    /// existing first instance.
    /// </summary>
    public static bool TryHandleUpdateMode(string[]? args, UpdateOptions? options)
    {
        _ = options;

        if (args is null || args.Length == 0)
            return false;

        foreach (var arg in args)
        {
            if (string.Equals(arg, ReservedArgument, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Checks the frequency and GitHub. <c>force</c> bypasses the interval (manual check) without
    /// changing any other constraint. The call never blocks the host: failures come back as
    /// <see cref="CheckStatus.Failed"/> with an explicit diagnostic.
    /// </summary>
    public async Task<CheckResult> CheckAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        var configurationError = _options.Validate();
        if (configurationError is not null)
            return CheckResult.Failed(configurationError);

        if (!TryResolveCurrentVersion(out var currentVersion, out var localVersionError))
            return CheckResult.Failed(localVersionError!);

        var now = _options.UtcNow();
        var store = CreateStateStore();

        if (!force && !IsDue(store, now))
            return CheckResult.NotDue();

        // Recorded at the time of the attempt, success or failure, so an unavailable GitHub is not
        // retried at each launch.
        store.WriteLastAttempt(now);

        GitHubRelease release;
        try
        {
            using var client = CreateClient();
            release = await client
                .GetLatestReleaseAsync(_options.Owner!, _options.Repository!, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return CheckResult.Failed(UpdateDiagnostic.Timeout(
                $"No answer within {Math.Max(_options.MetadataTimeout.TotalSeconds, 0.001):0.###} seconds from the GitHub latest release endpoint."));
        }
        catch (GitHubApiException ex)
        {
            return CheckResult.Failed(ex.Diagnostic);
        }
        catch (HttpRequestException ex)
        {
            return CheckResult.Failed(UpdateDiagnostic.NetworkFailure(
                $"The GitHub latest release endpoint could not be reached: {ex.Message}"));
        }
        catch (JsonException ex)
        {
            return CheckResult.Failed(UpdateDiagnostic.InvalidResponse(
                $"GitHub did not return a usable release document: {ex.Message}"));
        }

        return Evaluate(release, currentVersion);
    }

    /// <summary>Applies the stability, version and asset rules to the release designated as latest.</summary>
    private CheckResult Evaluate(GitHubRelease release, Version currentVersion)
    {
        // Only a stable release can yield an update.
        if (release.Draft || release.Prerelease)
            return CheckResult.UpToDate();

        if (!ReleaseVersionParser.TryParse(release.TagName, out var remoteVersion))
            return CheckResult.UpToDate();

        if (!ReleaseVersionParser.IsRemoteNewer(remoteVersion, currentVersion))
            return CheckResult.UpToDate();

        // The asset must match exactly, exactly once and be available.
        GitHubAsset? candidate = null;
        var matches = 0;
        foreach (var asset in release.Assets)
        {
            if (!string.Equals(asset.Name, _options.AssetName, StringComparison.Ordinal))
                continue;

            matches++;
            candidate = asset;
        }

        if (matches != 1 || candidate is null)
            return CheckResult.UpToDate();

        if (candidate.State is not null && !string.Equals(candidate.State, "uploaded", StringComparison.OrdinalIgnoreCase))
            return CheckResult.UpToDate();

        if (!Uri.TryCreate(candidate.BrowserDownloadUrl, UriKind.Absolute, out var assetUrl))
            return CheckResult.UpToDate();

        return CheckResult.Available(new UpdateInfo(
            ReleaseVersionParser.Normalize(currentVersion),
            remoteVersion,
            ResolveReleaseUrl(release, _options.Owner!, _options.Repository!, release.TagName),
            candidate.Name!,
            assetUrl,
            candidate.Size,
            candidate.Digest));
    }

    private static Uri ResolveReleaseUrl(GitHubRelease release, string owner, string repository, string? tag)
    {
        if (Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out var url))
            return url;

        return new Uri($"https://github.com/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/tag/{Uri.EscapeDataString(tag ?? string.Empty)}");
    }

    /// <summary>
    /// Resolves the local version: the value supplied by the host, otherwise the entry assembly
    /// version. The library assembly version is never used.
    /// </summary>
    private bool TryResolveCurrentVersion(out Version version, out UpdateDiagnostic? diagnostic)
    {
        version = null!;
        diagnostic = null;

        if (_options.CurrentVersion is { } supplied)
        {
            version = ReleaseVersionParser.Normalize(supplied);
            return true;
        }

        var local = _options.LocalVersionResolver is { } resolver
            ? resolver()
            : Assembly.GetEntryAssembly()?.GetName().Version;

        if (local is null || (local.Major == 0 && local.Minor == 0 && local.Build <= 0 && local.Revision <= 0))
        {
            diagnostic = UpdateDiagnostic.InvalidLocalVersion(
                "The application version is missing or invalid; set UpdateOptions.CurrentVersion to the stable reference version of the application.");
            return false;
        }

        version = ReleaseVersionParser.Normalize(local);
        return true;
    }

    /// <summary>A network attempt is due when the interval has elapsed since the last attempt.</summary>
    private bool IsDue(CheckStateStore store, DateTimeOffset now)
    {
        var lastAttempt = store.ReadLastAttempt(now);
        if (lastAttempt is null)
            return true; // First launch, corrupted state or future date: check immediately.

        return now - lastAttempt.Value >= _options.CheckInterval;
    }

    internal CheckStateStore CreateStateStore()
    {
        var executablePath = Environment.ProcessPath ?? AppContext.BaseDirectory;
        return new CheckStateStore(
            _options.StateDirectory,
            _options.Owner!,
            _options.Repository!,
            _options.AssetName!,
            executablePath);
    }

    internal GitHubReleaseClient CreateClient() => new(_options.HttpMessageHandler, _options.MetadataTimeout);
}
