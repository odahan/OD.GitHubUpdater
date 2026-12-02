using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using OD.GitHubUpdater.Internal;

namespace OD.GitHubUpdater;

/// <summary>
/// Public facade of the library: auxiliary mode recognition, update check and installation.
/// The surface stays limited to the operations of specification 5.2 and 6.
/// </summary>
public sealed class GitHubUpdater
{
    /// <summary>Argument that switches the process into auxiliary update mode.</summary>
    public const string ReservedArgument = "--od-update-apply";

    private readonly UpdateOptions _options;

    /// <summary>Creates an updater with a snapshot of the supplied configuration.</summary>
    public GitHubUpdater(UpdateOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Snapshot();
    }

    /// <summary>
    /// Executes the full auxiliary update logic: waits for the host to exit, revalidates the
    /// downloaded file under a named mutex, replaces the target EXE with a single backup, and
    /// restarts the installed version. Called by the host at its entry point when
    /// <see cref="TryHandleUpdateMode"/> returned <c>true</c>, before any normal initialization.
    /// Returns <c>null</c> on success, otherwise a diagnostic to report.
    /// </summary>
    public static async Task<UpdateDiagnostic?> ApplyUpdateModeAsync(CancellationToken cancellationToken = default) =>
        await ApplyUpdateModeAsync(showFailureMessage: true, cancellationToken).ConfigureAwait(false);

    /// <summary>Applies an update. Console hosts can disable the dialog and report the returned diagnostic.</summary>
    public static async Task<UpdateDiagnostic?> ApplyUpdateModeAsync(
        bool showFailureMessage,
        CancellationToken cancellationToken = default)
    {
        var diagnostic = await UpdateApplier.ApplyAsync(cancellationToken).ConfigureAwait(false);
        if (diagnostic is not null && showFailureMessage)
        {
            var isError = diagnostic.Code != UpdateErrorCode.NoPendingUpdate;
            WindowsMessage.Show(isError ? "Update failed" : "No update pending", diagnostic.Message, isError);
        }
        return diagnostic;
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
        cancellationToken.ThrowIfCancellationRequested();

        var configurationError = _options.Validate();
        if (configurationError is not null)
            return CheckResult.Failed(configurationError);

        if (!TryResolveCurrentVersion(out var currentVersion, out var localVersionError))
            return CheckResult.Failed(localVersionError!);

        var due = await Task.Run(() =>
        {
            WorkingFolderCleaner.Cleanup(ResolveExecutablePath());
            return CreateStateStore().TryRecordAttempt(_options.UtcNow(), _options.CheckInterval, force);
        }, cancellationToken).ConfigureAwait(false);
        if (!due)
            return CheckResult.NotDue();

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
            candidate.Digest,
            _options.Owner,
            _options.Repository));
    }

    private static Uri ResolveReleaseUrl(GitHubRelease release, string owner, string repository, string? tag)
    {
        if (Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out var url) &&
            url.Scheme == Uri.UriSchemeHttps && url.Host == "github.com" && url.IsDefaultPort &&
            string.IsNullOrEmpty(url.UserInfo))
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

    internal CheckStateStore CreateStateStore()
    {
        var executablePath = ResolveExecutablePath();
        return new CheckStateStore(
            _options.StateDirectory,
            _options.Owner!,
            _options.Repository!,
            _options.AssetName!,
            executablePath);
    }

    internal GitHubReleaseClient CreateClient() => new(_options.HttpMessageHandler, _options.MetadataTimeout);

    /// <summary>
    /// Prepares and starts the installation of <paramref name="update"/>. The host must have
    /// obtained <paramref name="update"/> from <see cref="CheckAsync"/> and the user must have
    /// agreed. <paramref name="canClose"/> is consulted before the auxiliary process is launched;
    /// a refusal yields <see cref="InstallStatus.Cancelled"/>, leaves the initial EXE untouched
    /// and starts no auxiliary process. The callback can run off the UI thread. On
    /// <see cref="InstallStatus.ReadyToExit"/> the host should exit promptly: the auxiliary process performs the replacement and the restart. The library never
    /// calls <see cref="Environment.Exit"/> on behalf of the host.
    /// </summary>
    public async Task<InstallResult> InstallAsync(
        UpdateInfo update,
        Func<bool> canClose,
        IProgress<long>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (update is null)
            return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration("The update candidate is required."));

        var configError = _options.Validate();
        if (configError is not null)
            return InstallResult.Failed(configError);

        if (canClose is null)
            return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration("A host shutdown callback is required."));

        if (!TryResolveCurrentVersion(out var current, out var versionError))
            return InstallResult.Failed(versionError!);

        if (!string.Equals(update.Owner, _options.Owner, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(update.Repository, _options.Repository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(update.AssetName, _options.AssetName, StringComparison.Ordinal) ||
            update.CurrentVersion != current ||
            !ReleaseVersionParser.IsRemoteNewer(update.RemoteVersion, current))
        {
            return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration("The candidate does not match this application's update configuration and version."));
        }

        if (cancellationToken.IsCancellationRequested)
            return InstallResult.Cancelled();

        var expectedDigest = Sha256Digest.Normalize(update.AssetDigest);
        if (expectedDigest is null || update.AssetSize is <= 0 or > UpdateDownloader.MaxSizeBytes)
            return InstallResult.Failed(UpdateDiagnostic.InvalidResponse("GitHub must provide the asset size (1 byte to 1 GiB) and a valid SHA-256."));

        var executablePath = ResolveExecutablePath();
        try
        {
            UpdateDownloader.ValidateUrl(update.AssetDownloadUrl);
            UpdateLayout.RequireLocalExecutable(executablePath);
            var workspace = UpdateLayout.ComputeWorkingFolder(executablePath);
            var attempt = Path.Combine(workspace, UpdateLayout.AttemptName());
            var auxiliary = Path.Combine(attempt, Path.GetFileName(executablePath));
            if (!UpdateLayout.LaunchPathFits(auxiliary))
                return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration(
                    "The update process path would be too long for Windows. Move the application to a shorter local path."));

            UpdateLayout.RequirePlainEntry(workspace, directory: true, allowMissing: true);
            Directory.CreateDirectory(workspace);
            UpdateLayout.RequirePlainEntry(workspace, directory: true);
            using var lease = UpdateLayout.TryAcquire(workspace);
            if (lease is null)
                return InstallResult.Failed(UpdateDiagnostic.Busy("Another update is using this installation."));

            if (Directory.Exists(attempt) || File.Exists(attempt))
                return InstallResult.Failed(UpdateDiagnostic.Busy("The update directory already exists. Retry the update."));

            Directory.CreateDirectory(attempt);
            var handedOff = false;
            try
            {
                UpdateLayout.RequirePlainEntry(attempt, directory: true);
                var staged = UpdateLayout.DownloadPath(attempt);
                using var downloader = new UpdateDownloader(_options.HttpMessageHandler);
                var digest = await downloader.DownloadAsync(update.AssetDownloadUrl, staged, progress, cancellationToken, update.AssetSize)
                    .ConfigureAwait(false);
                if (!string.Equals(digest, expectedDigest, StringComparison.Ordinal))
                    return InstallResult.Failed(UpdateDiagnostic.InvalidResponse("The downloaded SHA-256 does not match the GitHub release."));

                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (!canClose())
                        return InstallResult.Cancelled();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration($"The host shutdown callback failed: {ex.Message}"));
                }

                UpdateLayout.RequireLocalExecutable(executablePath);
                File.Copy(executablePath, auxiliary);
                using var parent = Process.GetCurrentProcess();
                var facts = new HandoffFacts
                {
                    TargetPath = executablePath,
                    TargetOriginalHash = UpdateLayout.Sha256HexFile(auxiliary),
                    NewFilePath = staged,
                    ExpectedSize = update.AssetSize,
                    ExpectedDigest = expectedDigest,
                    ParentProcessId = parent.Id,
                    ParentStartTime = parent.StartTime.ToUniversalTime(),
                    OriginalWorkingDirectory = Environment.CurrentDirectory,
                    BackupPath = UpdateLayout.RecoveryPath(attempt),
                };
                using (var file = new FileStream(Path.Combine(attempt, UpdateLayout.HandoffFileName), FileMode.CreateNew))
                using (var writer = new StreamWriter(file))
                    writer.Write(HandoffFacts.Serialize(facts));

                cancellationToken.ThrowIfCancellationRequested();
                var start = new ProcessStartInfo
                {
                    FileName = auxiliary,
                    WorkingDirectory = attempt,
                    UseShellExecute = false,
                    ArgumentList = { ReservedArgument },
                };

                try
                {
                    handedOff = _options.ProcessLauncher(start);
                    return handedOff
                        ? InstallResult.ReadyToExit()
                        : InstallResult.Failed(UpdateDiagnostic.ProcessLaunchFailure("The auxiliary process could not be launched."));
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    return InstallResult.Failed(UpdateDiagnostic.ProcessLaunchFailure($"The auxiliary process could not be launched: {ex.Message}"));
                }
            }
            finally
            {
                if (!handedOff)
                    WorkingFolderCleaner.DiscardPreparation(attempt, executablePath);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return InstallResult.Cancelled();
        }
        catch (UpdateDownloadException ex)
        {
            return InstallResult.Failed(ex.Diagnostic);
        }
        catch (InvalidDataException ex)
        {
            return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration(ex.Message));
        }
        catch (HttpRequestException ex)
        {
            return InstallResult.Failed(UpdateDiagnostic.NetworkFailure($"The update download failed: {ex.Message}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or Win32Exception)
        {
            return InstallResult.Failed(UpdateDiagnostic.FileSystemFailure($"The update could not be prepared: {ex.Message}"));
        }
    }

    private string ResolveExecutablePath() =>
        _options.ExecutablePathOverride ?? Environment.ProcessPath ?? string.Empty;
}
