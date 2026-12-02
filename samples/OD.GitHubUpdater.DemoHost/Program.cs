using OD.GitHubUpdater;
#if UPDATE_TEST_SOURCE
using OD.GitHubUpdater.Samples;
#endif

if (GitHubUpdater.TryHandleUpdateMode(args, null))
{
    var diagnostic = await GitHubUpdater.ApplyUpdateModeAsync(showFailureMessage: false);
    if (diagnostic is not null)
        Console.Error.WriteLine(diagnostic);
    return diagnostic is null ? 0 : 1;
}

#if UPDATE_TEST_SOURCE
if (Environment.GetEnvironmentVariable("OD_DEMO_RESTART_MARKER") is { Length: > 0 } marker &&
    !args.Contains("--local-update"))
{
    var version = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version;
    File.WriteAllText(marker, $"{Environment.ProcessPath}|{version}|{Environment.CurrentDirectory}|{Environment.ProcessId}");
}

if (args.Contains("--local-update"))
{
    var source = ReadOption(args, "--local-asset");
    if (source is null || !File.Exists(source))
        return 2;

    using var handler = new LocalReleaseHandler(source, "Demo.exe", new Version(1, 1, 0));
    var local = new GitHubUpdater(new UpdateOptions
    {
        Owner = "local",
        Repository = "demo",
        AssetName = "Demo.exe",
        HttpMessageHandler = handler,
        StateDirectory = ReadOption(args, "--local-state"),
    });

    return await RunUpdateAsync(local, install: true);
}
#endif

if (!args.Contains("--check") && !args.Contains("--update"))
{
    Console.WriteLine("Use --check or --update with --owner=NAME --repo=NAME --asset=NAME.exe.");
    return 0;
}

var updater = new GitHubUpdater(new UpdateOptions
{
    Owner = ReadOption(args, "--owner"),
    Repository = ReadOption(args, "--repo"),
    AssetName = ReadOption(args, "--asset"),
});

return await RunUpdateAsync(updater, install: args.Contains("--update"));

static async Task<int> RunUpdateAsync(GitHubUpdater updater, bool install)
{
    var check = await updater.CheckAsync(force: true);
    Console.WriteLine(check.Status);
    if (check.Diagnostic is { } checkError)
    {
        Console.Error.WriteLine(checkError);
        return 1;
    }

    if (check.Update is not { } update)
        return 0;

    Console.WriteLine($"{update.CurrentVersion} → {update.RemoteVersion}");
    Console.WriteLine(update.ReleaseUrl);
    if (!install)
        return 0;

    Console.Write("Update and restart? [y/N] ");
    var answer = Console.ReadLine()?.Trim();
    if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("Update postponed.");
        return 0;
    }

    var result = await updater.InstallAsync(update, canClose: () => true);
    Console.WriteLine(result.Status);
    if (result.Diagnostic is { } installError)
        Console.Error.WriteLine(installError);
    return result.Status == InstallStatus.Failed ? 1 : 0;
}

static string? ReadOption(string[] args, string name) =>
    args.FirstOrDefault(arg => arg.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];
