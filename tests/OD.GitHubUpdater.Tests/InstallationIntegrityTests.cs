using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using OD.GitHubUpdater.Internal;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Digest normalization shared by the GitHub metadata and the downloader.</summary>
public class Sha256DigestTests
{
    [Theory]
    [InlineData("874bb7286b73268873f4130cf6396cc28d57599373fc8b0fc51e39bca61ab61c")]
    [InlineData("sha256:874bb7286b73268873f4130cf6396cc28d57599373fc8b0fc51e39bca61ab61c")]
    [InlineData("SHA256:874BB7286B73268873F4130CF6396CC28D57599373FC8B0FC51E39BCA61AB61C")]
    public void Normalizes_bare_prefixed_and_uppercase_forms(string value)
    {
        Assert.Equal(
            "874bb7286b73268873f4130cf6396cc28d57599373fc8b0fc51e39bca61ab61c",
            Sha256Digest.Normalize(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sha256:")]
    [InlineData("sha256:zz")]
    [InlineData("sha512:874bb7286b73268873f4130cf6396cc28d57599373fc8b0fc51e39bca61ab61c")]
    [InlineData("874bb7286b73268873f4130cf6396cc28d57599373fc8b0fc51e39bca61ab61")]
    public void Rejects_missing_or_malformed_values(string? value)
    {
        Assert.Null(Sha256Digest.Normalize(value));
    }
}

/// <summary>REQ-002-003 — the GitHub <c>sha256:</c> prefix must not break a real installation.</summary>
public class InstallDigestTests
{
    private static string NewTempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static UpdateOptions Options(
        HttpMessageHandler handler,
        string executablePath)
    {
        return new UpdateOptions
        {
            Owner = "odahan",
            Repository = "OD.EditMediaInfo",
            AssetName = "odmedia-gui.exe",
            CurrentVersion = new Version(3, 1, 0, 0),
            StateDirectory = TestOptions.NewStateDirectory(),
            HttpMessageHandler = handler,
            ExecutablePathOverride = executablePath,
        };
    }

    private static UpdateInfo Update(byte[] data, string? digest)
    {
        return new UpdateInfo(
            new Version(3, 1, 0, 0),
            new Version(3, 1, 1, 0),
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/tag/v3.1.1"),
            "odmedia-gui.exe",
            new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
            data.Length,
            digest);
    }

    [Fact]
    public async Task Prefixed_correct_digest_passes_the_integrity_check()
    {
        var data = Encoding.UTF8.GetBytes("real-github-digest-format");
        var digest = "sha256:" + Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(data);
        var folder = NewTempFolder();
        var executable = Path.Combine(folder, "odmedia-gui.exe");
        File.WriteAllBytes(executable, Encoding.UTF8.GetBytes("installed"));

        try
        {
            var result = await new GitHubUpdater(Options(handler, executable)).InstallAsync(
                Update(data, digest),
                canClose: () => false,
                progress: null,
                CancellationToken.None);

            // canClose is consulted after the digest check; a Cancelled result proves the
            // prefixed digest matched and the download was verified.
            Assert.Equal(InstallStatus.Cancelled, result.Status);
            Assert.Null(result.Diagnostic);
            Assert.Single(handler.Requests);
        }
        finally
        {
            TryDelete(folder);
        }
    }

    [Fact]
    public async Task Missing_digest_forbids_installation_before_any_download()
    {
        var data = Encoding.UTF8.GetBytes("no-digest");
        var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(data);
        var folder = NewTempFolder();
        var executable = Path.Combine(folder, "odmedia-gui.exe");
        File.WriteAllBytes(executable, Encoding.UTF8.GetBytes("installed"));

        try
        {
            var result = await new GitHubUpdater(Options(handler, executable)).InstallAsync(
                Update(data, digest: null),
                canClose: () => true,
                progress: null,
                CancellationToken.None);

            Assert.Equal(InstallStatus.Failed, result.Status);
            Assert.Equal(UpdateErrorCode.InvalidResponse, result.Diagnostic!.Code);
            Assert.Empty(handler.Requests);
        }
        finally
        {
            TryDelete(folder);
        }
    }

    [Fact]
    public async Task Malformed_digest_forbids_installation_before_any_download()
    {
        var data = Encoding.UTF8.GetBytes("bad-digest");
        var handler = InstallationDownloadTests.FakeDownloadHandler.ReturningBytes(data);
        var folder = NewTempFolder();
        var executable = Path.Combine(folder, "odmedia-gui.exe");
        File.WriteAllBytes(executable, Encoding.UTF8.GetBytes("installed"));

        try
        {
            var result = await new GitHubUpdater(Options(handler, executable)).InstallAsync(
                Update(data, digest: "sha256:not-a-sha256"),
                canClose: () => true,
                progress: null,
                CancellationToken.None);

            Assert.Equal(InstallStatus.Failed, result.Status);
            Assert.Equal(UpdateErrorCode.InvalidResponse, result.Diagnostic!.Code);
            Assert.Empty(handler.Requests);
        }
        finally
        {
            TryDelete(folder);
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch
        {
            // Best effort only.
        }
    }
}

/// <summary>REQ-002-002 — the 1 GiB and 30-minute bounds cover the whole transfer.</summary>
public class DownloadBoundTests
{
    private sealed class TruncatedHandler : HttpMessageHandler
    {
        private readonly byte[] _data;

        internal TruncatedHandler(byte[] data) => _data = data;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new MemoryStream(_data)),
            };
            // The server promises more bytes than it actually sends.
            response.Content.Headers.ContentLength = _data.Length + 1024;
            return Task.FromResult(response);
        }
    }

    private sealed class StallingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class StallingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new StallingStream()),
            };
            return Task.FromResult(response);
        }
    }

    private static string NewDestination()
    {
        var folder = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "update.new");
    }

    [Fact]
    public async Task Truncated_body_is_refused_as_an_invalid_response()
    {
        var data = Encoding.UTF8.GetBytes("only-a-few-bytes");
        var destination = NewDestination();
        try
        {
            using var downloader = new UpdateDownloader(new TruncatedHandler(data), TimeSpan.FromSeconds(15));
            var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                downloader.DownloadAsync(
                    new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
                    destination,
                    null,
                    CancellationToken.None));

            Assert.Equal(UpdateErrorCode.InvalidResponse, ex.Diagnostic.Code);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(destination)!);
        }
    }

    [Fact]
    public async Task Stalled_body_is_abandoned_when_the_overall_timeout_elapses()
    {
        var destination = NewDestination();
        try
        {
            using var downloader = new UpdateDownloader(
                new StallingHandler(),
                TimeSpan.FromSeconds(15),
                downloadTimeout: TimeSpan.FromMilliseconds(250));

            var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                downloader.DownloadAsync(
                    new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
                    destination,
                    null,
                    CancellationToken.None));

            Assert.Equal(UpdateErrorCode.Timeout, ex.Diagnostic.Code);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(destination)!);
        }
    }

    private static void TryDeleteDirectory(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch
        {
            // Best effort only.
        }
    }
}

/// <summary>REQ-002-004 / G-002-001 — every redirect hop stays on an authorized HTTPS host.</summary>
public class DownloadRedirectTests
{
    internal sealed class RedirectHandler : HttpMessageHandler
    {
        private readonly Func<int, HttpResponseMessage> _responder;
        internal List<Uri> Requests { get; } = [];

        internal RedirectHandler(Func<int, HttpResponseMessage> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(_responder(Requests.Count));
        }

        internal static HttpResponseMessage Redirect(string location) => new(HttpStatusCode.Found)
        {
            Headers = { Location = new Uri(location, UriKind.RelativeOrAbsolute) },
        };

        internal static HttpResponseMessage Payload(byte[] data)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(data),
            };
            response.Content.Headers.ContentLength = data.Length;
            return response;
        }
    }

    private static string NewDestination()
    {
        var folder = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "update.new");
    }

    [Fact]
    public async Task Allowed_redirect_to_the_release_cdn_is_followed()
    {
        var data = Encoding.UTF8.GetBytes("cdn-payload");
        var handler = new RedirectHandler(call => call == 1
            ? RedirectHandler.Redirect("https://release-assets.githubusercontent.com/github-production-release-asset/abc?sp=r")
            : RedirectHandler.Payload(data));

        var destination = NewDestination();
        try
        {
            using var downloader = new UpdateDownloader(handler, TimeSpan.FromSeconds(15));
            var digest = await downloader.DownloadAsync(
                new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
                destination,
                null,
                CancellationToken.None);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Equal("release-assets.githubusercontent.com", handler.Requests[1].Host);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(), digest);
            Assert.True(File.Exists(destination));
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(destination)!);
        }
    }

    [Fact]
    public async Task Redirect_to_a_foreign_host_is_refused_before_the_second_request()
    {
        var handler = new RedirectHandler(_ =>
            RedirectHandler.Redirect("https://evil.example.com/update.exe"));

        var destination = NewDestination();
        try
        {
            using var downloader = new UpdateDownloader(handler, TimeSpan.FromSeconds(15));
            var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                downloader.DownloadAsync(
                    new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
                    destination,
                    null,
                    CancellationToken.None));

            Assert.Equal(UpdateErrorCode.NetworkFailure, ex.Diagnostic.Code);
            Assert.Single(handler.Requests);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(destination)!);
        }
    }

    [Fact]
    public async Task Redirect_to_http_is_refused()
    {
        var handler = new RedirectHandler(_ =>
            RedirectHandler.Redirect("http://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"));

        var destination = NewDestination();
        try
        {
            using var downloader = new UpdateDownloader(handler, TimeSpan.FromSeconds(15));
            var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                downloader.DownloadAsync(
                    new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
                    destination,
                    null,
                    CancellationToken.None));

            Assert.Equal(UpdateErrorCode.NetworkFailure, ex.Diagnostic.Code);
            Assert.Single(handler.Requests);
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(destination)!);
        }
    }

    [Fact]
    public async Task Redirect_loop_is_bounded()
    {
        var handler = new RedirectHandler(_ =>
            RedirectHandler.Redirect("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"));

        var destination = NewDestination();
        try
        {
            using var downloader = new UpdateDownloader(handler, TimeSpan.FromSeconds(15));
            var ex = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                downloader.DownloadAsync(
                    new Uri("https://github.com/odahan/OD.EditMediaInfo/releases/download/v3.1.1/odmedia-gui.exe"),
                    destination,
                    null,
                    CancellationToken.None));

            Assert.Equal(UpdateErrorCode.NetworkFailure, ex.Diagnostic.Code);
            Assert.Equal(6, handler.Requests.Count); // initial request + 5 followed redirects
        }
        finally
        {
            TryDeleteDirectory(Path.GetDirectoryName(destination)!);
        }
    }

    private static void TryDeleteDirectory(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch
        {
            // Best effort only.
        }
    }
}
