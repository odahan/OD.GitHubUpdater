using System.Globalization;
using Xunit;

namespace OD.GitHubUpdater.Tests;

/// <summary>Gate G-001-004 — checking frequency and last attempt state.</summary>
public class FrequencyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static UpdateOptions Options(FakeGitHubHandler handler, Action<UpdateOptions>? configure = null)
    {
        var options = TestOptions.Create(handler, configure);
        options.UtcNow = () => Now;
        return options;
    }

    private static string StatePath(UpdateOptions options) =>
        Path.Combine(options.StateDirectory!, new GitHubUpdater(options).CreateStateStore().FileName);

    private static int StateFileCount(UpdateOptions options) =>
        Directory.GetFiles(options.StateDirectory!, "*.state").Length;

    private static void WriteState(UpdateOptions options, string content)
    {
        Directory.CreateDirectory(options.StateDirectory!);
        File.WriteAllText(StatePath(options), content);
    }

    [Fact]
    public async Task The_first_launch_checks_immediately()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler);

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
    }

    [Fact]
    public async Task A_check_before_the_due_date_returns_NotDue_without_any_network_call()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.FromDays(7));
        WriteState(options, Now.AddDays(-1).ToString("o", CultureInfo.InvariantCulture));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.NotDue, result.Status);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task A_check_on_or_after_the_due_date_goes_to_the_network()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.FromDays(7));
        WriteState(options, Now.AddDays(-7).ToString("o", CultureInfo.InvariantCulture));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
    }

    [Fact]
    public async Task Zero_interval_checks_at_every_launch()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.Zero);
        WriteState(options, Now.AddSeconds(-1).ToString("o", CultureInfo.InvariantCulture));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
    }

    [Fact]
    public async Task The_default_interval_is_seven_days()
    {
        var options = TestOptions.Create(FakeGitHubHandler.Returning(Payloads.Release("v1.4.2")));
        Assert.Equal(TimeSpan.FromDays(7), options.CheckInterval);
    }

    [Theory]
    [InlineData("not a date")]
    [InlineData("2026-13-45")]
    [InlineData("")]
    public async Task An_absent_invalid_or_corrupted_state_counts_as_unset(string content)
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.FromDays(7));
        WriteState(options, content);

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
    }

    [Fact]
    public async Task A_state_date_in_the_future_counts_as_unset()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.FromDays(7));
        WriteState(options, Now.AddDays(30).ToString("o", CultureInfo.InvariantCulture));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
    }

    [Fact]
    public async Task Force_bypasses_the_interval()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.FromDays(7));
        WriteState(options, Now.AddSeconds(-1).ToString("o", CultureInfo.InvariantCulture));

        Assert.Equal(CheckStatus.NotDue, (await new GitHubUpdater(options).CheckAsync()).Status);
        Assert.Equal(CheckStatus.UpdateAvailable, (await new GitHubUpdater(options).CheckAsync(force: true)).Status);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task A_negative_interval_is_invalid_with_an_explicit_diagnostic()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler, option => option.CheckInterval = TimeSpan.FromDays(-1));

        var result = await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(CheckStatus.Failed, result.Status);
        Assert.Equal(UpdateErrorCode.InvalidConfiguration, result.Diagnostic!.Code);
        Assert.Contains("CheckInterval", result.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task The_state_file_identifies_the_repository_the_asset_and_the_exe_path()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler);

        await new GitHubUpdater(options).CheckAsync();

        var file = StatePath(options);
        Assert.Matches(@"attempt-[0-9a-f]{64}\.state", Path.GetFileName(file));
        Assert.Equal(1, StateFileCount(options));

        // Same directory, other repository: another state file.
        var other = Options(handler, option => option.Repository = "AnotherRepo");
        other.StateDirectory = options.StateDirectory;
        await new GitHubUpdater(other).CheckAsync();
        Assert.Equal(2, StateFileCount(options));
    }

    [Fact]
    public async Task The_attempt_date_is_written_on_success()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler);

        await new GitHubUpdater(options).CheckAsync();

        Assert.Equal(
            Now,
            DateTimeOffset.Parse(File.ReadAllText(StatePath(options)), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
    }

    [Fact]
    public async Task A_persistence_failure_never_blocks_the_check()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler);

        // The state directory path is occupied by a file: every read and write fails.
        var blocker = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.Tests", Guid.NewGuid().ToString("N"));
        File.WriteAllText(blocker, "occupied");
        options.StateDirectory = Path.Combine(blocker, "state");

        var result = await new GitHubUpdater(options).CheckAsync(force: true);

        Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task A_read_only_state_file_never_blocks_the_check()
    {
        var handler = FakeGitHubHandler.Returning(Payloads.Release("v1.4.2"));
        var options = Options(handler);
        Directory.CreateDirectory(options.StateDirectory!);
        var file = StatePath(options);
        File.WriteAllText(file, Now.AddSeconds(-1).ToString("o", CultureInfo.InvariantCulture));
        File.SetAttributes(file, FileAttributes.ReadOnly);

        try
        {
            var result = await new GitHubUpdater(options).CheckAsync(force: true);
            Assert.Equal(CheckStatus.UpdateAvailable, result.Status);
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }
}
