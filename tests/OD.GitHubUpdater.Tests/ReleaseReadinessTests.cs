using System.Net;
using System.Security.Cryptography;
using OD.GitHubUpdater.Internal;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Regressions for bounded metadata, candidate integrity and concurrent installation.</summary>
public class ReleaseReadinessTests
{
    private static readonly byte[] Payload = [1, 2, 3];

    private static UpdateInfo Candidate(long size, string repository = "demo") =>
        new(new Version(1, 0, 0, 0), new Version(1, 1, 0, 0),
            new Uri("https://github.com/example/demo/releases/tag/v1.1.0"), "App.exe",
            new Uri("https://github.com/example/demo/releases/download/v1.1.0/App.exe"),
            size, Convert.ToHexStringLower(SHA256.HashData(Payload)), "example", repository);

    private static GitHubUpdater Updater(string exe, HttpMessageHandler handler, Func<bool>? launch = null) =>
        new(new UpdateOptions
        {
            Owner = "example", Repository = "demo", AssetName = "App.exe",
            CurrentVersion = new Version(1, 0, 0),
            ExecutablePathOverride = exe, StateDirectory = TestOptions.NewStateDirectory(),
            HttpMessageHandler = handler, ProcessLauncher = _ => launch?.Invoke() ?? false,
        });

    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 4)]
    [InlineData(true, 4)]
    public async Task Install_rejects_an_asset_that_disagrees_with_the_release_size(bool hasLength, int size)
    {
        using var installation = new TestInstallation();
        using var handler = new FakeGitHubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = hasLength ? new ByteArrayContent(Payload) : new NoLengthContent(Payload),
        }));
        var result = await Updater(installation.Executable, handler)
            .InstallAsync(Candidate(size), () => throw new InvalidOperationException("The host must not be consulted."));
        Assert.Equal(UpdateErrorCode.InvalidResponse, result.Diagnostic!.Code);
        Assert.Equal("original", File.ReadAllText(installation.Executable));
    }

    [Fact]
    public async Task Another_repository_candidate_is_refused_before_download()
    {
        using var installation = new TestInstallation();
        using var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(Payload);
        var result = await Updater(installation.Executable, handler)
            .InstallAsync(Candidate(Payload.Length, "another"), () => true);
        Assert.Equal(UpdateErrorCode.InvalidConfiguration, result.Diagnostic!.Code);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Cancellation_before_the_auxiliary_launch_leaves_the_host_in_place()
    {
        using var installation = new TestInstallation();
        using var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(Payload);
        using var cancellation = new CancellationTokenSource();
        var updater = Updater(installation.Executable, handler, () => throw new InvalidOperationException("Must not launch."));
        var result = await updater.InstallAsync(Candidate(Payload.Length), () =>
        {
            cancellation.Cancel();
            return true;
        }, cancellationToken: cancellation.Token);
        Assert.Equal(InstallStatus.Cancelled, result.Status);
        Assert.Empty(Directory.GetDirectories(UpdateLayout.ComputeWorkingFolder(installation.Executable)));
        Assert.Equal("original", File.ReadAllText(installation.Executable));
    }

    [Fact]
    public async Task A_second_updater_cannot_write_into_an_active_preparation()
    {
        using var installation = new TestInstallation();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new FakeGitHubHandler(async (_, token) =>
        {
            requested.TrySetResult();
            await release.Task.WaitAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) };
        });
        using var secondHandler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(Payload);
        var first = Updater(installation.Executable, handler)
            .InstallAsync(Candidate(Payload.Length), () => false, cancellationToken: timeout.Token);
        try
        {
            await requested.Task.WaitAsync(timeout.Token);
            var second = await Updater(installation.Executable, secondHandler)
                .InstallAsync(Candidate(Payload.Length), () => true, cancellationToken: timeout.Token);
            Assert.Equal(UpdateErrorCode.Busy, second.Diagnostic!.Code);
            Assert.Empty(secondHandler.Requests);
        }
        finally
        {
            release.TrySetResult();
            Assert.Equal(InstallStatus.Cancelled, (await first).Status);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unsupported_installation_paths_fail_before_download(bool longPath)
    {
        using var installation = new TestInstallation();
        using var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(Payload);
        var target = installation.Executable;
        if (longPath)
        {
            var directory = Directory.CreateDirectory(Path.Combine(
                Path.GetDirectoryName(target)!, new string('a', 200)));
            target = Path.Combine(directory.FullName, "App.exe");
            File.WriteAllText(target, "original");
        }
        else
        {
            File.WriteAllText(UpdateLayout.ComputeWorkingFolder(target), "unrelated file");
        }

        var result = await Updater(target, handler)
            .InstallAsync(Candidate(Payload.Length), () => true);
        Assert.Equal(UpdateErrorCode.InvalidConfiguration, result.Diagnostic!.Code);
        Assert.Empty(handler.Requests);
        Assert.Equal("original", File.ReadAllText(target));
    }

    [Fact]
    public void A_locked_previous_backup_leaves_both_recovery_copies_available()
    {
        using var installation = new TestInstallation();
        var target = installation.Executable;
        var workspace = UpdateLayout.ComputeWorkingFolder(target);
        var attempt = Directory.CreateDirectory(Path.Combine(workspace, UpdateLayout.AttemptName())).FullName;
        var staged = UpdateLayout.DownloadPath(attempt);
        var backup = UpdateLayout.ComputeBackupPath(target, workspace);
        var recovery = UpdateLayout.RecoveryPath(attempt);
        File.WriteAllBytes(staged, Payload);
        File.WriteAllText(backup, "earlier release");

        var facts = new HandoffFacts
        {
            TargetPath = target, TargetOriginalHash = UpdateLayout.Sha256HexFile(target),
            NewFilePath = staged, ExpectedSize = Payload.Length,
            ExpectedDigest = UpdateLayout.Sha256HexFile(staged), BackupPath = recovery,
        };
        using (File.Open(backup, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = UpdateApplier.ReplaceTarget(facts, target, backup);
            Assert.Equal(UpdateErrorCode.FileSystemFailure, error!.Code);
            Assert.Contains(recovery, error.Message, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal("earlier release", File.ReadAllText(backup));
        Assert.Equal("original", File.ReadAllText(recovery));
        Assert.Equal(Payload, File.ReadAllBytes(target));
    }

    [Fact]
    public async Task The_metadata_deadline_includes_the_response_body()
    {
        using var handler = new FakeGitHubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new DelayedContent(),
        }));
        var options = TestOptions.Create(handler, option => option.MetadataTimeout = TimeSpan.FromMilliseconds(100));
        using var safety = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = await new GitHubUpdater(options).CheckAsync(cancellationToken: safety.Token);
        Assert.Equal(UpdateErrorCode.Timeout, result.Diagnostic!.Code);
    }

    [Fact]
    public async Task The_last_successful_quota_request_can_still_return_metadata()
    {
        using var handler = new FakeGitHubHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"tag_name":"v1.1.0","assets":[]}"""),
            };
            response.Headers.Add("X-RateLimit-Remaining", "0");
            return Task.FromResult(response);
        });
        Assert.Equal(CheckStatus.UpToDate, (await new GitHubUpdater(TestOptions.Create(handler)).CheckAsync()).Status);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[null]")]
    public async Task Malformed_asset_lists_report_a_diagnostic(string assets)
    {
        using var handler = new FakeGitHubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"tag_name":"v1.1.0","assets":{{assets}}}"""),
        }));
        var result = await new GitHubUpdater(TestOptions.Create(handler)).CheckAsync();
        Assert.Equal(UpdateErrorCode.InvalidResponse, result.Diagnostic!.Code);
    }

    private sealed class NoLengthContent(byte[] bytes) : ByteArrayContent(bytes)
    {
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class DelayedContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new InvalidOperationException("Metadata reads must supply a cancellation token.");

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token) =>
            Task.Delay(Timeout.Infinite, token);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
