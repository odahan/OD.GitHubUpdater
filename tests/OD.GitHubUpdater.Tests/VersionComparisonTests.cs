using System.Reflection;
using Xunit;
using OD.GitHubUpdater.Internal;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-001-003 — version comparison with <c>System.Version</c>.</summary>
public class VersionComparisonTests
{
    [Theory]
    [InlineData("1.3.8", "v1.4.2", true)]
    [InlineData("1.3.8", "1.4.2", true)]
    [InlineData("1.4.2", "1.4.2", false)]
    [InlineData("1.5.0", "1.4.2", false)]
    [InlineData("1.4.2", "1.4.2.0", false)]
    [InlineData("1.4.2.0", "1.4.2", false)]
    [InlineData("1.4.2", "1.4.2.1", true)]
    [InlineData("1.4.2", "V1.4.3", true)]
    [InlineData("1.4.1", "v1.4.2+abc", true)]
    [InlineData("1.4.2", "1.4.2+abc", false)]
    [InlineData("1.4.2", "1.5.0-beta.1", false)]
    [InlineData("1.4.2", "v1.4.2-rc.1", false)]
    [InlineData("1.4.2", "latest", false)]
    [InlineData("1.4.2", "beta", false)]
    [InlineData("1.4.2", "1.4", false)]
    [InlineData("1.4.2", "v1.4.2.0.1", false)]
    [InlineData("1.4.2", "", false)]
    public async Task The_remote_version_must_be_strictly_greater(string current, string tag, bool expectUpdate)
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release(tag));
        var options = TestOptions.Create(handler, option => option.CurrentVersion = new Version(current));

        var result = await new GitHubUpdater(options).CheckAsync();

        if (expectUpdate)
        {
            Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
            Assert.Equal(ReleaseVersionParser.Normalize(new Version(current)).ToString(), result.Update!.CurrentVersion.ToString());
        }
        else
        {
            Assert.Equal(CheckStatus.UpToDate, result.Status);
            Assert.Null(result.Update);
        }
    }

    [Theory]
    [InlineData("1.4.2", "1.4.2.0", 0)]
    [InlineData("v1.4.2", "1.4.2.0", 0)]
    [InlineData("1.4.2+build.7", "1.4.2.0", 0)]
    [InlineData("1.4.3", "1.4.2.0", 1)]
    [InlineData("1.4.1", "1.4.2.0", -1)]
    [InlineData("1.4.2.1", "1.4.2.0", 1)]
    public void The_parser_strips_the_prefix_and_the_build_metadata(string tag, string reference, int expectedSign)
    {
        Assert.True(ReleaseVersionParser.TryParse(tag, out var version));
        Assert.Equal(expectedSign, Math.Sign(version.CompareTo(ReleaseVersionParser.Normalize(Version.Parse(reference)))));
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("beta")]
    [InlineData("1.5.0-beta.1")]
    [InlineData("v1.4.2-rc.1")]
    [InlineData("1.4")]
    [InlineData("v1.4.2.0.1")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("v")]
    public void Prereleases_non_numeric_tags_and_invalid_formats_are_refused(string tag)
    {
        Assert.False(ReleaseVersionParser.TryParse(tag, out _));
    }

    [Fact]
    public void A_missing_fourth_component_counts_as_zero()
    {
        Assert.True(ReleaseVersionParser.TryParse("1.4.2", out var three));
        Assert.True(ReleaseVersionParser.TryParse("1.4.2.0", out var four));
        Assert.Equal(0, three.CompareTo(four));
    }

    [Fact]
    public async Task A_development_application_supplies_its_stable_reference_version()
    {
        // The explicit value is used even though it is higher than every remote version.
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v9.9.9"));
        var options = TestOptions.Create(handler, option => option.CurrentVersion = new Version(9, 8, 7, 6));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(new Version(9, 8, 7, 6), result.Update!.CurrentVersion);
    }

    [Fact]
    public async Task The_entry_assembly_version_is_used_and_the_library_assembly_version_is_never_used()
    {
        var entryVersion = Assembly.GetEntryAssembly()?.GetName().Version;
        var libraryVersion = typeof(GitHubUpdater).Assembly.GetName().Version;
        Assert.NotNull(entryVersion);
        Assert.NotEqual(libraryVersion, entryVersion);

        var handler = FakeGitHubHandler.Returning(Payloads.Release("v99.99.99"));
        var options = TestOptions.Create(handler, option => option.CurrentVersion = null);

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(ReleaseVersionParser.Normalize(entryVersion!), result.Update!.CurrentVersion);
        Assert.NotEqual(libraryVersion, result.Update.CurrentVersion);
    }

    [Fact]
    public async Task An_explicit_version_supplies_the_local_version_when_the_assembly_is_not_usable()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = TestOptions.Create(handler, option =>
        {
            option.CurrentVersion = new Version(1, 3, 8, 0);
            option.LocalVersionResolver = () => null;
        });

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(new Version(1, 3, 8, 0), result.Update!.CurrentVersion);
    }
}
