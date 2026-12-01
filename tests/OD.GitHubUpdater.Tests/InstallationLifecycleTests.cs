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
            Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant());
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
            Assert.StartsWith("OD.GitHubUpdater-", Path.GetFileName(workingFolder));
            Assert.Equal(Path.GetDirectoryName(fakeExe), Path.GetDirectoryName(workingFolder));

            var auxiliary = Path.Combine(workingFolder, "MyApp.exe");
            Assert.True(File.Exists(auxiliary));
            Assert.True(File.Exists(Path.Combine(workingFolder, "MyApp.exe" + UpdateLayout.NewFileSuffix)));

            var handoff = HandoffFacts.Deserialize(File.ReadAllText(Path.Combine(workingFolder, UpdateLayout.HandoffFileName)));
            Assert.NotNull(handoff);
            Assert.Equal(fakeExe, handoff!.TargetPath);
            Assert.Equal(data.Length, handoff.ExpectedSize);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(), handoff.ExpectedDigest);
            Assert.Equal(Path.Combine(workingFolder, "MyApp.od-backup"), handoff.BackupPath);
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
            default,
            TimeSpan.FromMilliseconds(100),
            CancellationToken.None);

        Assert.Null(diagnostic);
    }

    [Fact]
    public async Task Mismatched_start_identity_is_refused_without_killing()
    {
        var current = Process.GetCurrentProcess();
        var shifted = new DateTimeOffset(current.StartTime).AddHours(-1);

        var diagnostic = await UpdateApplier.WaitForParentAsync(
            current.Id,
            shifted,
            TimeSpan.FromMilliseconds(100),
            CancellationToken.None);

        Assert.NotNull(diagnostic);
        Assert.Equal(UpdateErrorCode.NetworkFailure, diagnostic!.Code);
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
            default,
            TimeSpan.FromMilliseconds(100),
            CancellationToken.None);

        Assert.Null(diagnostic);
    }

    [Fact]
    public async Task Alive_parent_times_out_within_the_bound()
    {
        var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 > nul")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        Assert.NotNull(process);

        try
        {
            var started = new DateTimeOffset(process!.StartTime);
            var stopwatch = Stopwatch.StartNew();
            var diagnostic = await UpdateApplier.WaitForParentAsync(
                process.Id,
                started,
                TimeSpan.FromMilliseconds(400),
                CancellationToken.None);
            stopwatch.Stop();

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.Timeout, diagnostic!.Code);
            Assert.InRange(stopwatch.Elapsed, TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(5));
            // The library never kills the parent: it is still alive here.
            Assert.False(process.HasExited);
        }
        finally
        {
            try
            {
                if (!process!.HasExited)
                    process.Kill(entireProcessTree: true);
                process.WaitForExit();
                process.Dispose();
            }
            catch
            {
                // Best effort only.
            }
        }
    }
}

/// <summary>Gate G-002-006 — cleanup at next startup.</summary>
public class InstallationCleanupTests
{
    private static string NewTempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static (string exePath, string workingFolder) CreateLayout()
    {
        var folder = NewTempFolder();
        var exePath = Path.Combine(folder, "MyApp.exe");
        File.WriteAllBytes(exePath, Encoding.UTF8.GetBytes("installed-version"));
        var workingFolder = UpdateLayout.ComputeWorkingFolder(exePath);
        Directory.CreateDirectory(workingFolder);
        return (exePath, workingFolder);
    }

    [Fact]
    public void Cleanup_removes_stale_temp_files_and_keeps_backup()
    {
        var (exePath, workingFolder) = CreateLayout();
        try
        {
            var auxiliary = Path.Combine(workingFolder, "MyApp.exe");
            var newFile = Path.Combine(workingFolder, "MyApp.exe" + UpdateLayout.NewFileSuffix);
            var backup = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix);
            File.WriteAllBytes(auxiliary, new byte[] { 1 });
            File.WriteAllBytes(newFile, new byte[] { 2 });
            File.WriteAllBytes(backup, new byte[] { 3 });

            WorkingFolderCleaner.Cleanup(exePath);

            Assert.False(File.Exists(auxiliary));
            Assert.False(File.Exists(newFile));
            Assert.True(File.Exists(backup));
            Assert.False(File.Exists(Path.Combine(workingFolder, UpdateLayout.HandoffFileName)));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(exePath)!);
        }
    }

    [Fact]
    public void Cleanup_preserves_the_running_auxiliary_copy()
    {
        var (exePath, workingFolder) = CreateLayout();
        try
        {
            var auxiliary = Path.Combine(workingFolder, "MyApp.exe");
            var newFile = Path.Combine(workingFolder, "MyApp.exe" + UpdateLayout.NewFileSuffix);
            var backup = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix);
            File.WriteAllBytes(auxiliary, new byte[] { 1 });
            File.WriteAllBytes(newFile, new byte[] { 2 });
            File.WriteAllBytes(backup, new byte[] { 3 });

            // Simulate the auxiliary executing from inside its own working folder.
            WorkingFolderCleaner.Cleanup(auxiliary);

            Assert.True(File.Exists(auxiliary));
            Assert.False(File.Exists(newFile));
            Assert.True(File.Exists(backup));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(exePath)!);
        }
    }

    [Fact]
    public void Cleanup_preserves_everything_while_a_handoff_is_pending()
    {
        var (exePath, workingFolder) = CreateLayout();
        try
        {
            var auxiliary = Path.Combine(workingFolder, "MyApp.exe");
            var newFile = Path.Combine(workingFolder, "MyApp.exe" + UpdateLayout.NewFileSuffix);
            var backup = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix);
            File.WriteAllBytes(auxiliary, new byte[] { 1 });
            File.WriteAllBytes(newFile, new byte[] { 2 });
            File.WriteAllBytes(backup, new byte[] { 3 });

            var facts = new HandoffFacts
            {
                TargetPath = exePath,
                TargetOriginalHash = UpdateLayout.Sha256HexFile(exePath), // target not replaced yet
                NewFilePath = newFile,
                ExpectedSize = 1,
                ExpectedDigest = UpdateLayout.Sha256HexFile(newFile),
                BackupPath = backup,
            };
            File.WriteAllText(Path.Combine(workingFolder, UpdateLayout.HandoffFileName), HandoffFacts.Serialize(facts));

            WorkingFolderCleaner.Cleanup(exePath);

            Assert.True(File.Exists(auxiliary));
            Assert.True(File.Exists(newFile));
            Assert.True(File.Exists(backup));
            Assert.True(File.Exists(Path.Combine(workingFolder, UpdateLayout.HandoffFileName)));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(exePath)!);
        }
    }

    [Fact]
    public void Cleanup_preserves_everything_when_the_handoff_is_corrupted()
    {
        var (exePath, workingFolder) = CreateLayout();
        try
        {
            var auxiliary = Path.Combine(workingFolder, "MyApp.exe");
            var newFile = Path.Combine(workingFolder, "MyApp.exe" + UpdateLayout.NewFileSuffix);
            var backup = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix);
            File.WriteAllBytes(auxiliary, new byte[] { 1 });
            File.WriteAllBytes(newFile, new byte[] { 2 });
            File.WriteAllBytes(backup, new byte[] { 3 });
            File.WriteAllText(Path.Combine(workingFolder, UpdateLayout.HandoffFileName), "{ not valid json");

            WorkingFolderCleaner.Cleanup(exePath);

            Assert.True(File.Exists(auxiliary));
            Assert.True(File.Exists(newFile));
            Assert.True(File.Exists(backup));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(exePath)!);
        }
    }

    [Fact]
    public void Cleanup_cleans_temp_files_after_a_successful_replacement()
    {
        var (exePath, workingFolder) = CreateLayout();
        try
        {
            var auxiliary = Path.Combine(workingFolder, "MyApp.exe");
            var newFile = Path.Combine(workingFolder, "MyApp.exe" + UpdateLayout.NewFileSuffix);
            var backup = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix);
            File.WriteAllBytes(auxiliary, new byte[] { 1 });
            File.WriteAllBytes(newFile, new byte[] { 2 });
            File.WriteAllBytes(backup, new byte[] { 3 });

            // The target now holds the new version, so the recorded initial hash differs.
            var facts = new HandoffFacts
            {
                TargetPath = exePath,
                TargetOriginalHash = "hash-of-the-old-version",
                NewFilePath = newFile,
                ExpectedSize = 1,
                ExpectedDigest = UpdateLayout.Sha256HexFile(newFile),
                BackupPath = backup,
            };
            File.WriteAllText(Path.Combine(workingFolder, UpdateLayout.HandoffFileName), HandoffFacts.Serialize(facts));

            WorkingFolderCleaner.Cleanup(exePath);

            Assert.False(File.Exists(auxiliary));
            Assert.False(File.Exists(newFile));
            Assert.True(File.Exists(backup));
            Assert.False(File.Exists(Path.Combine(workingFolder, UpdateLayout.HandoffFileName)));
            Assert.True(File.Exists(exePath));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(exePath)!);
        }
    }

    [Fact]
    public void Cleanup_keeps_one_and_several_backups()
    {
        var (exePath, workingFolder) = CreateLayout();
        try
        {
            var backup1 = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix);
            var backup2 = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix + ".1");
            var backup3 = Path.Combine(workingFolder, "MyApp" + UpdateLayout.BackupSuffix + ".2");
            File.WriteAllBytes(backup1, new byte[] { 1 });
            File.WriteAllBytes(backup2, new byte[] { 2 });
            File.WriteAllBytes(backup3, new byte[] { 3 });

            WorkingFolderCleaner.Cleanup(exePath);

            Assert.True(File.Exists(backup1));
            Assert.True(File.Exists(backup2));
            Assert.True(File.Exists(backup3));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(exePath)!);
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
