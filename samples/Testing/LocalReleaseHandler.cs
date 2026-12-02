using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OD.GitHubUpdater.Samples;

/// <summary>Supplies a local release to an explicitly enabled example test build.</summary>
internal sealed class LocalReleaseHandler(string assetPath, string assetName, Version version) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = request.RequestUri?.AbsolutePath;
        if (path?.EndsWith("/releases/latest", StringComparison.Ordinal) == true)
        {
            using var stream = File.OpenRead(assetPath);
            var document = JsonSerializer.Serialize(new
            {
                tag_name = $"v{version}",
                draft = false,
                prerelease = false,
                assets = new[]
                {
                    new
                    {
                        name = assetName,
                        state = "uploaded",
                        size = stream.Length,
                        digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(stream)),
                        browser_download_url = "https://github.com/local/demo/releases/download/v1.1.0/demo.exe",
                    },
                },
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(document, Encoding.UTF8, "application/json"),
            });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(File.OpenRead(assetPath)),
        });
    }
}
