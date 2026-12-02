using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace OD.GitHubUpdater.DemoHost;

/// <summary>
/// Local release source for the automated end-to-end update scenario of LOT-003 (gate G-003-003).
/// Serves the GitHub latest-release document and the bytes of the N+1 single-file asset for the
/// simulated endpoint, so the library runs its real check/download/replace/restart logic against
/// local content without any network dependency.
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

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }

        if (path.StartsWith("/assets/", StringComparison.Ordinal))
        {
            var assetBytes = File.ReadAllBytes(_assetPath);
            var content = new ByteArrayContent(assetBytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
