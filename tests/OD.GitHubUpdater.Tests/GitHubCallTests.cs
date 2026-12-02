using Xunit;
using OD.GitHubUpdater.Internal;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-001-001 — conform GitHub call.</summary>
public class GitHubCallTests
{
    [Fact]
    public async Task CheckAsync_calls_the_exact_latest_endpoint_with_the_required_headers()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.StableRelease);
        var options = TestOptions.Create(handler);
        var updater = new GitHubUpdater(options);

        var result = await updater.CheckAsync();

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.NotNull(request.Uri);
        Assert.Equal("https", request.Uri.Scheme);
        Assert.Equal("api.github.com", request.Uri.Host);
        Assert.Equal("/repos/odahan/OD.EditMediaInfo/releases/latest", request.Uri.AbsolutePath);

        Assert.True(request.HasHeader("User-Agent"));
        Assert.StartsWith("User-Agent: OD.GitHubUpdater/", request.Header("User-Agent"));
        Assert.Contains("application/vnd.github+json", request.Header("Accept"));
        Assert.EndsWith(GitHubReleaseClient.ApiVersion, request.Header("X-GitHub-Api-Version"));
    }

    [Fact]
    public void The_shipped_metadata_timeout_is_15_seconds()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.StableRelease);
        var options = TestOptions.Create(handler);
        var updater = new GitHubUpdater(options);

        Assert.Equal(TimeSpan.FromSeconds(15), options.MetadataTimeout);
        using var client = updater.CreateClient();
        Assert.Equal(TimeSpan.FromSeconds(15), client.Timeout);
    }

    [Fact]
    public async Task Force_does_not_change_any_constraint_of_the_call()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.StableRelease);
        var options = TestOptions.Create(handler);
        var updater = new GitHubUpdater(options);

        var result = await updater.CheckAsync(force: true);

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.github.com/repos/odahan/OD.EditMediaInfo/releases/latest", request.Uri!.ToString());
        Assert.True(request.HasHeader("User-Agent"));
        Assert.EndsWith(GitHubReleaseClient.ApiVersion, request.Header("X-GitHub-Api-Version"));
        Assert.Equal(TimeSpan.FromSeconds(15), updater.CreateClient().Timeout);
    }

    [Fact]
    public async Task Only_the_required_metadata_is_extracted_from_a_real_GitHub_document()
    {
        var release = GitHubJson.Parse(Payloads.StableRelease);

        Assert.Equal("v1.4.2", release.TagName);
        Assert.False(release.Draft);
        Assert.False(release.Prerelease);
        Assert.Equal("https://github.com/odahan/OD.EditMediaInfo/releases/tag/v1.4.2", release.HtmlUrl);

        var asset = Assert.Single(release.Assets);
        Assert.Equal("OD.EditMediaInfo.exe", asset.Name);
        Assert.Equal(4194304, asset.Size);
        Assert.StartsWith("sha256:", asset.Digest);
        Assert.Equal("uploaded", asset.State);
        Assert.Equal(
            "https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.4.2/OD.EditMediaInfo.exe",
            asset.BrowserDownloadUrl);
    }

    [Fact]
    public async Task A_timeout_returns_Failed_with_an_explicit_diagnostic_and_records_the_attempt()
    {
        var handler = FakeGitHubHandler.Delaying(TimeSpan.FromSeconds(10), Payloads.StableRelease);
        var options = TestOptions.Create(handler, option => option.MetadataTimeout = TimeSpan.FromMilliseconds(250));
        var updater = new GitHubUpdater(options);

        var result = await updater.CheckAsync();

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.NotNull(result.Diagnostic);
        Assert.Equal(UpdateErrorCode.Timeout, result.Diagnostic!.Code);
        Assert.Contains("seconds", result.Diagnostic.Message, StringComparison.OrdinalIgnoreCase);

        // The attempt date is written even when the network attempt fails.
        var stateFile = Assert.Single(Directory.GetFiles(options.StateDirectory!, "*.state"));
        Assert.Matches(@"attempt-[0-9a-f]{64}\.state", Path.GetFileName(stateFile));
    }

    [Fact]
    public async Task An_unreachable_GitHub_returns_Failed_with_a_diagnostic()
    {
        var handler = FakeGitHubHandler.Failing();
        var options = TestOptions.Create(handler);
        var updater = new GitHubUpdater(options);

        var result = await updater.CheckAsync();

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.Equal(UpdateErrorCode.NetworkFailure, result.Diagnostic!.Code);
        Assert.NotEmpty(result.Diagnostic.Message);
    }

    [Fact]
    public async Task A_404_is_reported_as_RepositoryNotFound()
    {
        var handler = FakeGitHubHandler.Returning("{}", System.Net.HttpStatusCode.NotFound);
        var options = TestOptions.Create(handler);

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.Equal(UpdateErrorCode.RepositoryNotFound, result.Diagnostic!.Code);
    }
}
