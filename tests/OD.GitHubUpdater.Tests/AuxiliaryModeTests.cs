using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-001-006 — auxiliary mode handling.</summary>
public class AuxiliaryModeTests
{
    [Fact]
    public void The_reserved_argument_returns_true()
    {
        Assert.True(GitHubUpdater.TryHandleUpdateMode(
            [GitHubUpdater.ReservedArgument],
            new UpdateOptions()));
    }

    [Fact]
    public void The_reserved_argument_among_other_arguments_returns_true()
    {
        Assert.True(GitHubUpdater.TryHandleUpdateMode(
            ["--business-argument", GitHubUpdater.ReservedArgument, "value"],
            new UpdateOptions()));
    }

    [Fact]
    public void Any_other_argument_returns_false()
    {
        Assert.False(GitHubUpdater.TryHandleUpdateMode(["--update-apply"], new UpdateOptions()));
        Assert.False(GitHubUpdater.TryHandleUpdateMode(["--od-update"], new UpdateOptions()));
        Assert.False(GitHubUpdater.TryHandleUpdateMode(["--od-update-apply-now"], new UpdateOptions()));
        Assert.False(GitHubUpdater.TryHandleUpdateMode([], new UpdateOptions()));
        Assert.False(GitHubUpdater.TryHandleUpdateMode(null, new UpdateOptions()));
    }

    [Fact]
    public void The_recognition_is_exact_and_never_throws()
    {
        Assert.False(GitHubUpdater.TryHandleUpdateMode(["--OD-UPDATE-APPLY"], new UpdateOptions()));
        Assert.True(GitHubUpdater.TryHandleUpdateMode([GitHubUpdater.ReservedArgument], null));
    }

    [Fact]
    public void The_normal_start_is_not_interfered_with()
    {
        var options = new UpdateOptions { Owner = "odahan", Repository = "OD.EditMediaInfo", AssetName = "OD.EditMediaInfo.exe" };

        Assert.False(GitHubUpdater.TryHandleUpdateMode([], options));
        Assert.False(GitHubUpdater.TryHandleUpdateMode(["--owner=odahan"], options));

        // The configuration stays usable for the normal start.
        var updater = new GitHubUpdater(options);
        Assert.NotNull(updater);
    }
}
