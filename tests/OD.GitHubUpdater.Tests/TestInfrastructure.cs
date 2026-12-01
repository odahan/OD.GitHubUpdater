using System.Net;
using System.Text;

namespace OD.GitHubUpdater.Tests;

/// <summary>A request captured at send time, used by the assertions on the GitHub call.</summary>
internal sealed class RecordedRequest
{
    internal HttpMethod Method { get; init; } = HttpMethod.Get;

    internal Uri? Uri { get; init; }

    internal List<string> Headers { get; init; } = [];

    internal bool HasHeader(string name) =>
        Headers.Any(header => header.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase));

    internal string Header(string name) =>
        Headers.First(header => header.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Simulated GitHub endpoint: no real network in the pure logic tests.</summary>
internal sealed class FakeGitHubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

    internal FakeGitHubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    internal List<RecordedRequest> Requests { get; } = [];

    internal int CallCount => Requests.Count;

    internal static FakeGitHubHandler Returning(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new((_, _) => Task.FromResult(Response(json, status)));

    internal static FakeGitHubHandler Delaying(TimeSpan delay, string json) =>
        new(async (_, cancellationToken) =>
        {
            await Task.Delay(delay, cancellationToken);
            return Response(json, HttpStatusCode.OK);
        });

    internal static FakeGitHubHandler Failing() =>
        new((_, _) => throw new HttpRequestException("simulated network failure"));

    internal static HttpResponseMessage Response(string json, HttpStatusCode status) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var record = new RecordedRequest
        {
            Method = request.Method,
            Uri = request.RequestUri,
            Headers = request.Headers
                .Select(header => $"{header.Key}: {string.Join(", ", header.Value)}")
                .ToList(),
        };
        Requests.Add(record);

        return _responder(request, cancellationToken);
    }
}

/// <summary>Options wired to a simulated endpoint and to an isolated local state directory.</summary>
internal static class TestOptions
{
    internal static UpdateOptions Create(FakeGitHubHandler handler, Action<UpdateOptions>? configure = null)
    {
        var options = new UpdateOptions
        {
            Owner = "odahan",
            Repository = "OD.EditMediaInfo",
            AssetName = "OD.EditMediaInfo.exe",
            CurrentVersion = new Version(1, 3, 8, 0),
            StateDirectory = NewStateDirectory(),
            HttpMessageHandler = handler,
        };

        configure?.Invoke(options);
        return options;
    }

    internal static string NewStateDirectory() =>
        Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
}

/// <summary>Release documents in the exact shape returned by the GitHub API.</summary>
internal static class Payloads
{
    internal const string StableRelease = """
    {
      "url": "https://api.github.com/repos/odahan/OD.EditMediaInfo/releases/253141041",
      "assets_url": "https://api.github.com/repos/odahan/OD.EditMediaInfo/releases/253141041/assets",
      "html_url": "https://github.com/odahan/OD.EditMediaInfo/releases/tag/v1.4.2",
      "id": 253141041,
      "author": { "login": "odahan", "id": 123456, "type": "User" },
      "node_id": "RE_kwDOAbc1234",
      "tag_name": "v1.4.2",
      "target_commitish": "main",
      "name": "1.4.2",
      "draft": false,
      "prerelease": false,
      "created_at": "2026-11-20T18:00:00Z",
      "published_at": "2026-11-21T09:30:00Z",
      "body": "Bug fixes.",
      "assets": [
        {
          "url": "https://api.github.com/repos/odahan/OD.EditMediaInfo/releases/assets/2711000001",
          "id": 2711000001,
          "node_id": "RE_kgDOAbc1",
          "name": "OD.EditMediaInfo.exe",
          "label": null,
          "content_type": "application/vnd.microsoft.portable-exec",
          "state": "uploaded",
          "size": 4194304,
          "digest": "sha256:2f23c9a1e3d6df6e5e1a7a4d0e4c1a9b8c7d6e5f4a3b2c1d0e9f8a7b6c5d4e3f",
          "download_count": 42,
          "created_at": "2026-11-21T09:29:00Z",
          "updated_at": "2026-11-21T09:29:10Z",
          "browser_download_url": "https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.4.2/OD.EditMediaInfo.exe"
        }
      ],
      "tarball_url": "https://api.github.com/repos/odahan/OD.EditMediaInfo/tarball/v1.4.2",
      "zipball_url": "https://api.github.com/repos/odahan/OD.EditMediaInfo/zipball/v1.4.2",
      "discussion_url": "https://github.com/odahan/OD.EditMediaInfo/discussions/12"
    }
    """;

    internal static string Release(
        string tagName,
        bool draft = false,
        bool prerelease = false,
        string assetName = "OD.EditMediaInfo.exe",
        string assetState = "uploaded",
        string downloadUrl = "https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.4.2/OD.EditMediaInfo.exe",
        int assetCount = 1) =>
        $$"""
        {
          "html_url": "https://github.com/odahan/OD.EditMediaInfo/releases/tag/{{tagName}}",
          "tag_name": "{{tagName}}",
          "name": "{{tagName}}",
          "draft": {{draft.ToString().ToLowerInvariant()}},
          "prerelease": {{prerelease.ToString().ToLowerInvariant()}},
          "assets": [
            {{(assetCount <= 0 ? string.Empty : string.Join(", ", Enumerable.Range(0, assetCount).Select(index => $$"""
            {
              "name": "{{assetName}}",
              "state": "{{assetState}}",
              "size": 4194304,
              "digest": "sha256:2f23c9a1e3d6df6e5e1a7a4d0e4c1a9b8c7d6e5f4a3b2c1d0e9f8a7b6c5d4e3f",
              "browser_download_url": "{{downloadUrl}}"
            }
            """)))}}
          ]
        }
        """;
}
