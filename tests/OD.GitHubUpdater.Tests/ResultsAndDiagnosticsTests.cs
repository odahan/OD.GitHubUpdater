using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-001-005 — results and diagnostics.</summary>
public class ResultsAndDiagnosticsTests
{
    [Fact]
    public async Task NotDue_is_returned_without_any_network_call()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v9.9.9"));
        var options = TestOptions.Create(handler);
        Directory.CreateDirectory(options.StateDirectory!);
        File.WriteAllText(
            Path.Combine(options.StateDirectory!, new GitHubUpdater(options).CreateStateStore().FileName),
            DateTimeOffset.UtcNow.AddDays(-1).ToString("O"));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.NotDue, result.Status);
        Assert.Null(result.Update);
        Assert.Null(result.Diagnostic);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task UpToDate_is_returned_when_the_remote_version_is_not_newer()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.3.8"));
        var options = TestOptions.Create(handler);

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.UpToDate, result.Status);
        Assert.Null(result.Update);
        Assert.Null(result.Diagnostic);
    }

    [Fact]
    public async Task UpdateAvailable_carries_a_reusable_candidate()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.StableRelease);
        var options = TestOptions.Create(handler);

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Update);
        Assert.Equal(new Version(1, 3, 8, 0), result.Update!.CurrentVersion);
        Assert.Equal(new Version(1, 4, 2, 0), result.Update.RemoteVersion);
        Assert.Equal("https://github.com/odahan/OD.EditMediaInfo/releases/tag/v1.4.2", result.Update.ReleaseUrl.ToString());
        Assert.Equal("OD.EditMediaInfo.exe", result.Update.AssetName);
        Assert.True(result.Update.AssetSize > 0);
        Assert.NotNull(result.Update.AssetDigest);
        Assert.Null(result.Diagnostic);
    }

    [Fact]
    public async Task Failed_carries_an_actionable_diagnostic()
    {
        var handler = FakeGitHubHandler.Failing();
        var options = TestOptions.Create(handler);

        var result = await new GitHubUpdater(options).CheckAsync(force: true);

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.Null(result.Update);
        Assert.NotNull(result.Diagnostic);
        Assert.False(string.IsNullOrWhiteSpace(result.Diagnostic!.Message));
        Assert.Contains("GitHub", result.Diagnostic.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("NetworkFailure", result.Diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "OD.EditMediaInfo", "OD.EditMediaInfo.exe", "Owner")]
    [InlineData("", "OD.EditMediaInfo", "OD.EditMediaInfo.exe", "Owner")]
    [InlineData("odahan", null, "OD.EditMediaInfo.exe", "Repository")]
    [InlineData("odahan", "OD.EditMediaInfo", null, "AssetName")]
    [InlineData("odahan", "OD.EditMediaInfo", "  ", "AssetName")]
    public async Task An_invalid_configuration_produces_an_explicit_diagnostic_and_no_call(
        string? owner,
        string? repository,
        string? assetName,
        string expectedField)
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v9.9.9"));
        var options = TestOptions.Create(handler);
        options.Owner = owner;
        options.Repository = repository;
        options.AssetName = assetName;

        var result = await new GitHubUpdater(options).CheckAsync(force: true);

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.Equal(UpdateErrorCode.InvalidConfiguration, result.Diagnostic!.Code);
        Assert.Contains(expectedField, result.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task An_unusable_local_version_produces_an_explicit_diagnostic()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v9.9.9"));
        var options = TestOptions.Create(handler, option =>
        {
            option.CurrentVersion = null;
            option.LocalVersionResolver = () => null;
        });

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.Equal(UpdateErrorCode.InvalidLocalVersion, result.Diagnostic!.Code);
        Assert.Contains("CurrentVersion", result.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.CallCount);
    }
}
