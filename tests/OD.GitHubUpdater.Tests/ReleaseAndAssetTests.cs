using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-001-002 — release stability and asset identification.</summary>
public class ReleaseAndAssetTests
{
    private static async Task<CheckResult> Check(string payload)
    {
        var handler = FakeGitHubHandler.Returning(payload);
        var options = TestOptions.Create(handler);
        var result = await new GitHubUpdater(options).CheckAsync();

        // Exactly one call per check: the `latest` endpoint is used as-is, no history search.
        Assert.Equal(1, handler.CallCount);
        Assert.Equal("/repos/odahan/OD.EditMediaInfo/releases/latest", handler.Requests[0].Uri!.AbsolutePath);

        return result;
    }

    [Fact]
    public async Task A_draft_release_never_yields_an_update()
    {
        var result = await Check(Payloads.Release("v9.9.9", draft: true));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
        Assert.Null(result.Update);
    }

    [Fact]
    public async Task A_prerelease_never_yields_an_update()
    {
        var result = await Check(Payloads.Release("v9.9.9", prerelease: true));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
        Assert.Null(result.Update);
    }

    [Fact]
    public async Task A_missing_asset_yields_no_proposal()
    {
        var result = await Check(Payloads.Release("v9.9.9", assetCount: 0));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
    }

    [Fact]
    public async Task A_close_but_different_asset_name_yields_no_proposal()
    {
        var result = await Check(Payloads.Release("v9.9.9", assetName: "OD.EditMediaInfo64.exe"));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
    }

    [Fact]
    public async Task An_ambiguous_asset_yields_no_proposal()
    {
        var result = await Check(Payloads.Release("v9.9.9", assetCount: 2));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
    }

    [Fact]
    public async Task An_unavailable_asset_yields_no_proposal()
    {
        var result = await Check(Payloads.Release("v9.9.9", assetState: "starter"));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
    }

    [Fact]
    public async Task An_asset_without_download_url_yields_no_proposal()
    {
        var result = await Check(Payloads.Release("v9.9.9", downloadUrl: string.Empty));
        Assert.Equal(CheckStatus.UpToDate, result.Status);
    }

    [Fact]
    public async Task An_exact_unique_and_available_asset_yields_the_candidate()
    {
        var result = await Check(Payloads.Release("v9.9.9"));

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Update);
        Assert.Equal("OD.EditMediaInfo.exe", result.Update!.AssetName);
        Assert.Equal(4194304, result.Update.AssetSize);
        Assert.StartsWith("sha256:", result.Update.AssetDigest);
        Assert.Equal(
            "https://github.com/odahan/OD.EditMediaInfo/releases/download/v1.4.2/OD.EditMediaInfo.exe",
            result.Update.AssetDownloadUrl.ToString());
    }
}
