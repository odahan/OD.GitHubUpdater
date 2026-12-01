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

    /// <summary>Creates an updater from a configuration.</summary>
    public GitHubUpdater(UpdateOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Executes the full auxiliary update logic: waits for the host to exit, revalidates the
    /// downloaded file under a named mutex, replaces the target EXE with a single backup, and
    /// restarts the installed version. Called by the host at its entry point when
    /// <see cref="TryHandleUpdateMode"/> returned <c>true</c>, before any normal initialization.
    /// Returns <c>null</c> on success, otherwise a diagnostic to report.
    /// </summary>
    public static async Task<UpdateDiagnostic?> ApplyUpdateModeAsync(CancellationToken cancellationToken = default) =>
        await ApplyUpdateModeAsync(cancellationToken, showFailureMessage: true).ConfigureAwait(false);

    internal static async Task<UpdateDiagnostic?> ApplyUpdateModeAsync(
        CancellationToken cancellationToken,
        bool showFailureMessage)
    {
        var diagnostic = await UpdateApplier.ApplyAsync(cancellationToken).ConfigureAwait(false);
        if (diagnostic is not null && showFailureMessage)
            WindowsMessage.ShowError("Update failed", diagnostic.Message);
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
        // Next normal startup: remove the library's own unused temporary files (never blocks).
        WorkingFolderCleaner.Cleanup(ResolveExecutablePath());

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
    /// and starts no auxiliary process. On <see cref="InstallStatus.ReadyToExit"/> the host may
    /// exit: the auxiliary process performs the replacement and the restart. The library never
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

        var executablePath = ResolveExecutablePath();
        if (string.IsNullOrEmpty(executablePath))
            return InstallResult.Failed(UpdateDiagnostic.InvalidConfiguration("The current executable path could not be resolved."));

        // Mandatory integrity: GitHub publishes the digest as "sha256:<hex>" while the downloader
        // returns a bare hex digest. Both are normalized; a missing or malformed digest forbids
        // automatic installation before any byte is downloaded.
        var expectedDigest = Sha256Digest.Normalize(update.AssetDigest);
        if (expectedDigest is null)
        {
            return InstallResult.Failed(UpdateDiagnostic.InvalidResponse(
                "The GitHub metadata does not provide a valid SHA-256 digest; automatic installation is forbidden and the EXE stays untouched."));
        }

        try
        {
            // Working folder next to the current EXE, therefore on the same volume.
            var workingFolder = UpdateLayout.ComputeWorkingFolder(executablePath);
            Directory.CreateDirectory(workingFolder);

            // Download into a distinct working file, with size limit, timeout, progress and host restriction.
            var newFileName = Path.GetFileName(executablePath) + UpdateLayout.NewFileSuffix;
            var newFilePath = Path.Combine(workingFolder, newFileName);
            var digest = await DownloadUpdateAsync(update.AssetDownloadUrl, newFilePath, progress, cancellationToken)
                .ConfigureAwait(false);

            var downloadedSize = new FileInfo(newFilePath).Length;

            // Mandatory integrity: a missing or incorrect digest forbids automatic installation.
            if (!string.Equals(digest, expectedDigest, StringComparison.OrdinalIgnoreCase))
            {
                return InstallResult.Failed(UpdateDiagnostic.InvalidResponse(
                    "The downloaded asset digest does not match the GitHub metadata; the EXE stays untouched."));
            }

            // Consult the host before launching the auxiliary process.
            if (!canClose())
                return InstallResult.Cancelled();

            // Prepare the auxiliary copy (same name as the current EXE) and the handoff facts.
            var auxiliaryPath = Path.Combine(workingFolder, Path.GetFileName(executablePath));
            File.Copy(executablePath, auxiliaryPath, overwrite: true);

            var backupPath = UpdateLayout.ComputeBackupPath(executablePath, workingFolder);

            var facts = new HandoffFacts
            {
                TargetPath = executablePath,
                TargetOriginalHash = UpdateLayout.Sha256HexFile(executablePath),
                NewFilePath = newFilePath,
                ExpectedSize = downloadedSize,
                ExpectedDigest = digest,
                ParentProcessId = Process.GetCurrentProcess().Id,
                ParentStartTime = Process.GetCurrentProcess().StartTime,
                OriginalWorkingDirectory = Environment.CurrentDirectory,
                BackupPath = backupPath,
            };
            File.WriteAllText(Path.Combine(workingFolder, UpdateLayout.HandoffFileName), HandoffFacts.Serialize(facts));

            // Launch the auxiliary process with the reserved argument, without a shell.
            var startInfo = new ProcessStartInfo
            {
                FileName = auxiliaryPath,
                WorkingDirectory = workingFolder,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add(ReservedArgument);

            try
            {
                if (!_options.ProcessLauncher(startInfo))
                {
                    return InstallResult.Failed(UpdateDiagnostic.NetworkFailure(
                        "The auxiliary process could not be launched. The host stays alive and the EXE is untouched."));
                }
            }
            catch (Exception ex)
            {
                return InstallResult.Failed(UpdateDiagnostic.NetworkFailure(
                    $"The auxiliary process could not be launched: {ex.Message}. The host stays alive and the EXE is untouched."));
            }

            return InstallResult.ReadyToExit();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation before the auxiliary launch leaves the installed EXE untouched.
            return InstallResult.Cancelled();
        }
        catch (UpdateDownloadException ex)
        {
            return InstallResult.Failed(ex.Diagnostic);
        }
        catch (Exception ex)
        {
            return InstallResult.Failed(UpdateDiagnostic.NetworkFailure($"Installation preparation failed: {ex.Message}"));
        }
    }

    private string ResolveExecutablePath() =>
        string.IsNullOrEmpty(_options.ExecutablePathOverride)
            ? Environment.ProcessPath ?? AppContext.BaseDirectory
            : _options.ExecutablePathOverride!;

    private async Task<string> DownloadUpdateAsync(
        Uri assetUrl,
        string destination,
        IProgress<long>? progress,
        CancellationToken cancellationToken)
    {
        using var downloader = new UpdateDownloader(_options.HttpMessageHandler, _options.MetadataTimeout);
        return await downloader.DownloadAsync(assetUrl, destination, progress, cancellationToken).ConfigureAwait(false);
    }
}
