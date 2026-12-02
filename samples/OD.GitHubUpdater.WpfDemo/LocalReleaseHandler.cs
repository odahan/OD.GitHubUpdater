using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OD.GitHubUpdater.WpfDemo;

/// <summary>
/// Local release source for manual validation (G-003-005). Serves a GitHub-compatible latest-release
/// document and the bytes of a local N+1 single-file asset, so the real check/download/replace/restart
/// logic runs without any network. Test instrumentation, not a product convention.
/// </summary>
internal sealed class LocalReleaseHandler : HttpMessageHandler
{
    private readonly string _assetPath;
    private readonly string _assetName;
    private readonly Version _remoteVersion;

    internal LocalReleaseHandler(string assetPath, string assetName, Version remoteVersion)
    {
        _assetPath = assetPath;
        _assetName = assetName;
        _remoteVersion = remoteVersion;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath ?? string.Empty;

        if (path.EndsWith("/releases/latest", StringComparison.Ordinal))
        {
            var assetBytes = File.ReadAllBytes(_assetPath);
            var digest = Convert.ToHexString(SHA256.HashData(assetBytes)).ToLowerInvariant();
            var json = $$"""
                {
                  "html_url": "https://github.com/odahan/OD.EditMediaInfo/releases/tag/v{{_remoteVersion}}",
                  "tag_name": "v{{_remoteVersion}}",
                  "name": "{{_remoteVersion}}",
                  "draft": false,
                  "prerelease": false,
                  "assets": [
                    {
                      "name": "{{_assetName}}",
                      "state": "uploaded",
                      "size": {{assetBytes.Length}},
                      "digest": "sha256:{{digest}}",
                      "browser_download_url": "https://api.github.com/assets/{{_assetName}}"
                    }
                  ]
                }
                """;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }

        if (path.StartsWith("/assets/", StringComparison.Ordinal))
        {
            var content = new ByteArrayContent(File.ReadAllBytes(_assetPath));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
