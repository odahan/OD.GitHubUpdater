using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using OD.GitHubUpdater.Internal;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-002-003 — working folder preparation and auxiliary launch.</summary>
public class InstallationLaunchTests
{
    private sealed class FakeDownloadHandler : HttpMessageHandler
    {
        private readonly byte[] _data;
        internal FakeDownloadHandler(byte[] data) => _data = data;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(_data),
            };
            response.Content.Headers.ContentLength = _data.Length;
            return Task.FromResult(response);
        }
    }

    private static string NewTempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static UpdateOptions OptionsWithHandler(HttpMessageHandler handler, string executablePath)
    {
        return new UpdateOptions
        {
            Owner = "odahan",
            Repository = "OD.EditMediaInfo",
            AssetName = "OD.EditMediaInfo.exe",
            CurrentVersion = new Version(1, 0, 0, 0),
            StateDirectory = TestOptions.NewStateDirectory(),
            HttpMessageHandler = handler,
            ExecutablePathOverride = executablePath,
        };
    }

    private static UpdateInfo UpdateFor(byte[] data)
    {
        return new UpdateInfo(
            new Version(1, 0, 0, 0),
            new Version(1, 0, 0, 1),
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/tag/v1.0.0"),
            "OD.EditMediaInfo.exe",
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.0.0/OD.EditMediaInfo.exe"),
            data.Length,
            Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(), "odahan", "OD.EditMediaInfo");
    }

    [Fact]
    public async Task Install_prepares_working_folder_and_launches_auxiliary_without_shell()
    {
        var data = Encoding.UTF8.GetBytes("fake-update-payload");
        var fakeExe = Path.Combine(NewTempFolder(), "MyApp.exe");
        File.WriteAllBytes(fakeExe, Encoding.UTF8.GetBytes("original-exe"));

        ProcessStartInfo? captured = null;
        var options = OptionsWithHandler(new FakeDownloadHandler(data), fakeExe);
        options.ProcessLauncher = info =>
        {
            captured = info;
            return true;
        };

        try
        {
            var result = await new GitHubUpdater(options).InstallAsync(
                UpdateFor(data),
                canClose: () => true,
                progress: null,
                CancellationToken.None);

            Assert.Equal(InstallStatus.ReadyToExit, result.Status);

            var workingFolder = UpdateLayout.ComputeWorkingFolder(fakeExe);
            Assert.True(Directory.Exists(workingFolder));
            Assert.StartsWith(UpdateLayout.WorkingFolderPrefix, Path.GetFileName(workingFolder));
            Assert.Equal(Path.GetDirectoryName(fakeExe), Path.GetDirectoryName(workingFolder));

            var attempt = Assert.Single(Directory.GetDirectories(workingFolder));
            var auxiliary = Path.Combine(attempt, "MyApp.exe");
            Assert.True(File.Exists(auxiliary));
            Assert.True(File.Exists(UpdateLayout.DownloadPath(attempt)));

            var handoff = HandoffFacts.Deserialize(File.ReadAllText(Path.Combine(attempt, UpdateLayout.HandoffFileName)));
            Assert.NotNull(handoff);
            Assert.Equal(fakeExe, handoff!.TargetPath);
            Assert.Equal(data.Length, handoff.ExpectedSize);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(), handoff.ExpectedDigest);
            Assert.Equal(UpdateLayout.RecoveryPath(attempt), handoff.BackupPath);
            Assert.Equal(Environment.CurrentDirectory, handoff.OriginalWorkingDirectory);
            Assert.True(handoff.ParentProcessId > 0);

            Assert.NotNull(captured);
            Assert.Equal(auxiliary, captured!.FileName);
            Assert.Contains(GitHubUpdater.ReservedArgument, captured.ArgumentList);
            Assert.False(captured.UseShellExecute);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(fakeExe)!);
        }
    }

    [Fact]
    public async Task Install_launch_failure_returns_failed_and_keeps_host_alive()
    {
        var data = Encoding.UTF8.GetBytes("fake-update-payload");
        var fakeExe = Path.Combine(NewTempFolder(), "MyApp.exe");
        File.WriteAllBytes(fakeExe, Encoding.UTF8.GetBytes("original-exe"));

        var options = OptionsWithHandler(new FakeDownloadHandler(data), fakeExe);
        options.ProcessLauncher = _ => throw new InvalidOperationException("access denied");

        try
        {
            var result = await new GitHubUpdater(options).InstallAsync(
                UpdateFor(data),
                canClose: () => true,
                progress: null,
                CancellationToken.None);

            Assert.Equal(InstallStatus.Failed, result.Status);
            Assert.NotNull(result.Diagnostic);
            Assert.Contains("could not be launched", result.Diagnostic!.Message);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(fakeExe)!);
        }
    }

    [Fact]
    public async Task Install_launch_returning_false_returns_failed()
    {
        var data = Encoding.UTF8.GetBytes("fake-update-payload");
        var fakeExe = Path.Combine(NewTempFolder(), "MyApp.exe");
        File.WriteAllBytes(fakeExe, Encoding.UTF8.GetBytes("original-exe"));

        var options = OptionsWithHandler(new FakeDownloadHandler(data), fakeExe);
        options.ProcessLauncher = _ => false;

        try
        {
            var result = await new GitHubUpdater(options).InstallAsync(
                UpdateFor(data),
                canClose: () => true,
                progress: null,
                CancellationToken.None);

            Assert.Equal(InstallStatus.Failed, result.Status);
            Assert.NotNull(result.Diagnostic);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(fakeExe)!);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Best effort only.
        }
    }
}

/// <summary>Gate G-002-005 — bounded wait of the parent process.</summary>
public class InstallationParentWaitTests
{
    [Fact]
    public async Task Absent_parent_is_considered_already_exited()
    {
        var diagnostic = await UpdateApplier.WaitForParentAsync(
            int.MaxValue,
            DateTimeOffset.UtcNow,
            TimeSpan.FromMilliseconds(100),
            CancellationToken.None);

        Assert.Null(diagnostic);
    }

    [Fact]
    public async Task Mismatched_start_identity_is_refused_without_killing()
    {
        using var current = Process.GetCurrentProcess();
        var shifted = new DateTimeOffset(current.StartTime).AddHours(-1);

        var diagnostic = await UpdateApplier.WaitForParentAsync(
            current.Id,
            shifted,
            TimeSpan.FromMilliseconds(100),
            CancellationToken.None);

        Assert.NotNull(diagnostic);
        Assert.Equal(UpdateErrorCode.InvalidConfiguration, diagnostic!.Code);
        Assert.Contains("recycled", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Already_exited_parent_returns_null()
    {
        var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit 0")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        Assert.NotNull(process);
        var pid = process!.Id;
        process.WaitForExit();
        process.Dispose();

        var diagnostic = await UpdateApplier.WaitForParentAsync(
            pid,
            DateTimeOffset.UtcNow,
            TimeSpan.FromMilliseconds(100),
            CancellationToken.None);

        Assert.Null(diagnostic);
    }

    [Fact]
    public async Task Alive_parent_times_out_within_the_bound()
    {
        using var process = Process.GetCurrentProcess();
        var started = new DateTimeOffset(process.StartTime);
        var stopwatch = Stopwatch.StartNew();

        var diagnostic = await UpdateApplier.WaitForParentAsync(
            process.Id, started, TimeSpan.FromMilliseconds(400), CancellationToken.None);

        Assert.Equal(UpdateErrorCode.Timeout, diagnostic!.Code);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(5));
        Assert.False(process.HasExited);
    }
}

/// <summary>Only completed attempts are cleaned, and recovery files are preserved.</summary>
public class InstallationCleanupTests
{
    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    public void Cleanup_requires_completion_and_keeps_recovery(
        bool completed, bool recovery, bool held, bool removed)
    {
        using var installation = new TestInstallation();
        var target = installation.Executable;
        var workspace = UpdateLayout.ComputeWorkingFolder(target);
        var attempt = Directory.CreateDirectory(Path.Combine(workspace, UpdateLayout.AttemptName())).FullName;
        var backup = UpdateLayout.ComputeBackupPath(target, workspace);
        var staged = UpdateLayout.DownloadPath(attempt);
        File.WriteAllText(backup, "previous");
        File.WriteAllText(staged, "payload");
        File.WriteAllText(Path.Combine(attempt, "personal.new"), "keep");
        if (completed)
            File.WriteAllText(Path.Combine(attempt, UpdateLayout.CompletedFileName), string.Empty);
        if (recovery)
            File.WriteAllText(UpdateLayout.RecoveryPath(attempt), "recoverable");

        using var lease = held ? UpdateLayout.TryAcquire(workspace) : null;
        WorkingFolderCleaner.Cleanup(target);

        Assert.Equal(!removed, File.Exists(staged));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(attempt, "personal.new")));
        Assert.Equal("previous", File.ReadAllText(backup));
    }
}
