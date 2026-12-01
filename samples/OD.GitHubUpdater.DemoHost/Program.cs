using OD.GitHubUpdater;

// Configuration shared by the normal start and by the auxiliary mode.
var options = new UpdateOptions
{
    Owner = ReadOption(args, "--owner") ?? "odahan",
    Repository = ReadOption(args, "--repo") ?? "OD.EditMediaInfo",
    AssetName = ReadOption(args, "--asset") ?? "OD.EditMediaInfo.exe",
};

if (ReadOption(args, "--current") is { } current && Version.TryParse(current, out var currentVersion))
    options.CurrentVersion = currentVersion;

// Entry point treatment, before any normal initialization (UI, DI, mutex, business code).
// Returns true: the process stops without starting the application.
if (GitHubUpdater.TryHandleUpdateMode(args, options))
{
    var marker = Environment.GetEnvironmentVariable("OD_DEMO_MARKER");
    if (!string.IsNullOrEmpty(marker))
        File.WriteAllText(marker, DateTimeOffset.UtcNow.ToString("o"));

    return 0;
}

// Normal mode: the host application starts.
Console.WriteLine("NORMAL-MODE");

if (args.Contains("--info"))
{
    Console.WriteLine($"PROCESS={Environment.ProcessPath}");
}

if (ReadOption(args, "--info-file") is { } infoFile)
    File.WriteAllText(infoFile, Environment.ProcessPath ?? string.Empty, System.Text.Encoding.UTF8);

if (args.Contains("--check"))
{
    var updater = new GitHubUpdater(options);
    var check = await updater.CheckAsync(force: true);

    Console.WriteLine($"STATUS={check.Status}");
    if (check.Update is { } update)
        Console.WriteLine($"UPDATE={update.CurrentVersion}->{update.RemoteVersion} {update.ReleaseUrl}");
    else if (check.Diagnostic is { } diagnostic)
        Console.WriteLine($"DIAGNOSTIC={diagnostic}");
}

return 0;

static string? ReadOption(string[] args, string name)
{
    foreach (var arg in args)
    {
        if (arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
            return arg[(name.Length + 1)..];
    }

    return null;
}
