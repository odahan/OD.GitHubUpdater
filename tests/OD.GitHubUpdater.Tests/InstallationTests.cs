using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using OD.GitHubUpdater.Internal;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-002-001 — download and integrity checks.</summary>
public class InstallationDownloadTests
{
    internal sealed class FakeDownloadHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;
        internal List<Uri> Requests { get; } = [];

        internal FakeDownloadHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        internal static FakeDownloadHandler ReturningBytes(byte[] data, HttpStatusCode status = HttpStatusCode.OK)
        {
            return new((_, _) =>
            {
                var response = new HttpResponseMessage(status)
                {
                    Content = new ByteArrayContent(data),
                };
                response.Content.Headers.ContentLength = data.Length;
                return Task.FromResult(response);
            });
        }

        internal static FakeDownloadHandler ReturningWithContentLength(byte[] data, long contentLength)
        {
            return new((_, _) =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(data)),
                };
                response.Content.Headers.ContentLength = contentLength;
                return Task.FromResult(response);
            });
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return _responder(request, cancellationToken);
        }
    }

    private static UpdateOptions OptionsWithHandler(HttpMessageHandler handler)
    {
        return new UpdateOptions
        {
            Owner = "odahan",
            Repository = "OD.EditMediaInfo",
            AssetName = "OD.EditMediaInfo.exe",
            CurrentVersion = new Version(1, 0, 0, 0),
            StateDirectory = TestOptions.NewStateDirectory(),
            HttpMessageHandler = handler,
        };
    }

    [Fact]
    public async Task Download_happy_path_writes_file_and_returns_matching_digest()
    {
        var data = Encoding.UTF8.GetBytes("fake-update-payload");
        var expectedDigest = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        var handler = FakeDownloadHandler.ReturningBytes(data);
        var options = OptionsWithHandler(handler);

        var dest = Path.Combine(options.StateDirectory!, "update.new");
        using var downloader = new UpdateDownloader(handler, options.MetadataTimeout);
        var digest = await downloader.DownloadAsync(
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.0.0/OD.EditMediaInfo.exe"),
            dest,
            null,
            CancellationToken.None);

        Assert.Equal(expectedDigest, digest);
        Assert.True(File.Exists(dest));
        Assert.Equal(data.Length, new FileInfo(dest).Length);
        Assert.Single(handler.Requests);
        Assert.StartsWith("https://github.com/", handler.Requests[0]!.ToString());
    }

    [Fact]
    public async Task Download_forbidden_host_is_refused_before_any_request()
    {
        var handler = FakeDownloadHandler.ReturningBytes([]);
        var options = OptionsWithHandler(handler);
        using var downloader = new UpdateDownloader(handler, options.MetadataTimeout);

        var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            downloader.DownloadAsync(
                new Uri("https://evil.example.com/update.exe"),
                Path.Combine(options.StateDirectory!, "update.new"),
                null,
                CancellationToken.None));

        Assert.Equal(UpdateErrorCode.NetworkFailure, ex.Diagnostic.Code);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Download_content_length_over_one_gib_is_refused()
    {
        var data = Encoding.UTF8.GetBytes("small");
        var handler = FakeDownloadHandler.ReturningWithContentLength(data, 2L * 1024 * 1024 * 1024); // 2 GiB
        var options = OptionsWithHandler(handler);
        using var downloader = new UpdateDownloader(handler, options.MetadataTimeout);

        var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            downloader.DownloadAsync(
                new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.0.0/OD.EditMediaInfo.exe"),
                Path.Combine(options.StateDirectory!, "update.new"),
                null,
                CancellationToken.None));

        Assert.Equal(UpdateErrorCode.NetworkFailure, ex.Diagnostic.Code);
        Assert.False(File.Exists(Path.Combine(options.StateDirectory!, "update.new")));
    }

    [Fact]
    public async Task Progress_is_reported_during_download()
    {
        var data = Enumerable.Range(0, 100).SelectMany(i => BitConverter.GetBytes(i)).ToArray();
        var handler = FakeDownloadHandler.ReturningBytes(data);
        var options = OptionsWithHandler(handler);
        using var downloader = new UpdateDownloader(handler, options.MetadataTimeout);

        var reported = new List<long>();
        var progress = new CapturingProgress(reported.Add);

        await downloader.DownloadAsync(
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.0.0/OD.EditMediaInfo.exe"),
            Path.Combine(options.StateDirectory!, "update.new"),
            progress,
            CancellationToken.None);

        Assert.NotEmpty(reported);
        Assert.Equal(data.Length, reported.Last());
    }

    private sealed class CapturingProgress : IProgress<long>
    {
        private readonly Action<long> _onReport;
        public CapturingProgress(Action<long> onReport) => _onReport = onReport;
        public void Report(long value) => _onReport(value);
    }
}

/// <summary>Gate G-002-002 — consent and shutdown consultation.</summary>
public class InstallationConsentTests
{
    private static UpdateOptions OptionsWithHandler(HttpMessageHandler handler)
    {
        return new UpdateOptions
        {
            Owner = "odahan",
            Repository = "OD.EditMediaInfo",
            AssetName = "OD.EditMediaInfo.exe",
            CurrentVersion = new Version(1, 0, 0, 0),
            StateDirectory = TestOptions.NewStateDirectory(),
            HttpMessageHandler = handler,
        };
    }

    [Fact]
    public async Task Install_with_canClose_false_returns_cancelled()
    {
        var data = Encoding.UTF8.GetBytes("fake-update-payload");
        var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(data);
        var options = OptionsWithHandler(handler);

        var updater = new GitHubUpdater(options);
        var update = new UpdateInfo(
            new Version(1, 0, 0, 0),
            new Version(1, 0, 0, 1),
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/tag/v1.0.0"),
            "OD.EditMediaInfo.exe",
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.0.0/OD.EditMediaInfo.exe"),
            data.Length,
            Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant());

        // The running executable may not be a real installable target; canClose refuses before any
        // auxiliary process is launched, so the host stays alive.
        var result = await updater.InstallAsync(
            update,
            canClose: () => false,
            progress: null,
            CancellationToken.None);

        Assert.Equal(InstallStatus.Cancelled, result.Status);
        Assert.Null(result.Diagnostic);
    }

    [Fact]
    public async Task Install_with_wrong_declared_digest_returns_failed_before_consultation()
    {
        var data = Encoding.UTF8.GetBytes("fake-update-payload");
        var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(data);
        var options = OptionsWithHandler(handler);

        var updater = new GitHubUpdater(options);
        var update = new UpdateInfo(
            new Version(1, 0, 0, 0),
            new Version(1, 0, 0, 1),
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/tag/v1.0.0"),
            "OD.EditMediaInfo.exe",
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.0.0/OD.EditMediaInfo.exe"),
            data.Length,
            assetDigest: "sha256:" + new string('0', 64)); // deliberately wrong digest

        var result = await updater.InstallAsync(
            update,
            canClose: () => true,
            progress: null,
            CancellationToken.None);

        Assert.Equal(InstallStatus.Failed, result.Status);
        Assert.NotNull(result.Diagnostic);
        Assert.Equal(UpdateErrorCode.InvalidResponse, result.Diagnostic!.Code);
    }
}

/// <summary>Gate G-002-004 — auxiliary target validation and replacement under lock.</summary>
public class InstallationApplyTests
{
    [Fact]
    public void Validate_before_replace_rejects_missing_download_file()
    {
        var facts = new HandoffFacts
        {
            TargetPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".exe"),
            NewFilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".new"),
            ExpectedSize = 123,
            ExpectedDigest = "abc",
        };

        var diagnostic = UpdateApplier.ValidateBeforeReplace(facts);
        Assert.NotNull(diagnostic);
        Assert.Equal(UpdateErrorCode.InvalidResponse, diagnostic.Code);
    }

    [Fact]
    public void Validate_before_replace_rejects_wrong_size()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var target = Path.Combine(folder, "target.exe");
            var download = Path.Combine(folder, "download.new");
            File.WriteAllBytes(target, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(download, new byte[] { 9, 9 }); // 2 bytes, expected 3

            var facts = new HandoffFacts
            {
                TargetPath = target,
                TargetOriginalHash = Sha256HexFile(target),
                NewFilePath = download,
                ExpectedSize = 3,
                ExpectedDigest = Sha256HexFile(download),
            };

            var diagnostic = UpdateApplier.ValidateBeforeReplace(facts);
            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidResponse, diagnostic.Code);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Validate_before_replace_rejects_changed_target()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var target = Path.Combine(folder, "target.exe");
            var download = Path.Combine(folder, "download.new");
            File.WriteAllBytes(target, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(download, new byte[] { 1, 2, 3 });

            var facts = new HandoffFacts
            {
                TargetPath = target,
                TargetOriginalHash = "wrong-hash",
                NewFilePath = download,
                ExpectedSize = 3,
                ExpectedDigest = Sha256HexFile(download),
            };

            var diagnostic = UpdateApplier.ValidateBeforeReplace(facts);
            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.InvalidResponse, diagnostic.Code);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Replace_target_under_mutex_keeps_backup_and_replaces()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var target = Path.Combine(folder, "target.exe");
            var download = Path.Combine(folder, "download.new");
            var backup = Path.Combine(folder, "target.od-backup");
            File.WriteAllBytes(target, Encoding.UTF8.GetBytes("old-version"));
            File.WriteAllBytes(download, Encoding.UTF8.GetBytes("new-version"));

            var facts = new HandoffFacts
            {
                TargetPath = target,
                TargetOriginalHash = Sha256HexFile(target),
                NewFilePath = download,
                ExpectedSize = new FileInfo(download).Length,
                ExpectedDigest = Sha256HexFile(download),
                BackupPath = backup,
            };

            var diagnostic = UpdateApplier.ReplaceTarget(facts);
            Assert.Null(diagnostic);

            Assert.False(File.Exists(download)); // consumed by File.Replace
            Assert.True(File.Exists(backup));
            Assert.Equal("new-version", Encoding.UTF8.GetString(File.ReadAllBytes(target)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Validate_before_replace_reports_a_locked_target_without_throwing()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("Exclusive sharing locks are Windows-specific.");

        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var target = Path.Combine(folder, "target.exe");
            var download = Path.Combine(folder, "download.new");
            File.WriteAllBytes(target, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(download, new byte[] { 4, 5, 6 });

            var facts = new HandoffFacts
            {
                TargetPath = target,
                TargetOriginalHash = Sha256HexFile(target),
                NewFilePath = download,
                ExpectedSize = 3,
                ExpectedDigest = Sha256HexFile(download),
                BackupPath = Path.Combine(folder, "target.od-backup"),
            };

            // A scanner or another process holds the installed EXE without sharing.
            UpdateDiagnostic? diagnostic;
            using (var holder = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                diagnostic = UpdateApplier.ValidateBeforeReplace(facts);
            }

            Assert.NotNull(diagnostic);
            Assert.Equal(UpdateErrorCode.NetworkFailure, diagnostic!.Code);
            Assert.Contains("locked", diagnostic.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static string Sha256HexFile(string path)
    {
        using var stream = File.OpenRead(path);
        using var hash = SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(stream)).ToLowerInvariant();
    }
}
