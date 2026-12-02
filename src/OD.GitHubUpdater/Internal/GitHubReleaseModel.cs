using System.Text.Json;
using System.Text.Json.Serialization;

namespace OD.GitHubUpdater.Internal;

/// <summary>Release metadata extracted from <c>releases/latest</c>; nothing else is consumed.</summary>
internal sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string? TagName { get; init; }

    [JsonPropertyName("draft")]
    public bool Draft { get; init; }

    [JsonPropertyName("prerelease")]
    public bool Prerelease { get; init; }

    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; init; }

    [JsonPropertyName("assets")]
    public List<GitHubAsset> Assets { get; init; } = [];
}

/// <summary>Asset metadata required for the identification and later installation.</summary>
internal sealed class GitHubAsset
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("browser_download_url")]
    public string? BrowserDownloadUrl { get; init; }

    [JsonPropertyName("size")]
    public long Size { get; init; }

    [JsonPropertyName("digest")]
    public string? Digest { get; init; }

    [JsonPropertyName("state")]
    public string? State { get; init; }
}

/// <summary>Deserialized document of <c>GET /repos/{owner}/{repository}/releases/latest</c>.</summary>
internal static class GitHubJson
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    internal static GitHubRelease Parse(string payload)
    {
        var release = JsonSerializer.Deserialize<GitHubRelease>(payload, Options);
        if (release is null || release.Assets is null || release.Assets.Any(static asset => asset is null))
            throw new JsonException("The release document has no usable asset list.");
        return release;
    }
}
