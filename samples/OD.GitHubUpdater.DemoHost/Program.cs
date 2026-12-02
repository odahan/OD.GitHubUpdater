using System.Net;
using OD.GitHubUpdater;
using OD.GitHubUpdater.DemoHost;

// Configuration shared by the normal start and by the auxiliary mode.
var options = new UpdateOptions
{
    Owner = ReadOption(args, "--owner") ?? "odahan",
    Repository = ReadOption(args, "--repo") ?? "OD.EditMediaInfo",
    AssetName = ReadOption(args, "--asset") ?? "OD.GitHubUpdater.DemoHost.exe",
};

if (ReadOption(args, "--current") is { } current && Version.TryParse(current, out var currentVersion))
    options.CurrentVersion = currentVersion;

// LOT-003, G-003-003: automated end-to-end update scenario against a local release source.
var e2eAssetPath = ReadOption(args, "--e2e-asset-path");
Version? e2eCurrentVersion = null;
Version? e2eRemoteVersion = null;
if (e2eAssetPath is not null)
{
    options.Owner = ReadOption(args, "--e2e-owner") ?? "odahan";
    options.Repository = ReadOption(args, "--e2e-repo") ?? "OD.EditMediaInfo";
    options.AssetName = ReadOption(args, "--e2e-asset") ?? "OD.GitHubUpdater.DemoHost.exe";
    if (ReadOption(args, "--e2e-current") is { } e2eCurrent && Version.TryParse(e2eCurrent, out var parsedE2eCurrentVersion))
        e2eCurrentVersion = parsedE2eCurrentVersion;
    if (ReadOption(args, "--e2e-remote") is { } e2eRemote && Version.TryParse(e2eRemote, out var parsedE2eRemoteVersion))
        e2eRemoteVersion = parsedE2eRemoteVersion;

    options.CurrentVersion = e2eCurrentVersion;
    options.StateDirectory = Path.Combine(Path.GetTempPath(), "OD.GitHubUpdater.DemoE2E", Guid.NewGuid().ToString("N"));
    options.HttpMessageHandler = new LocalReleaseHandler(e2eAssetPath, options.AssetName ?? "OD.GitHubUpdater.DemoHost.exe", e2eRemoteVersion ?? new Version(1, 0, 0));
}

// Entry point treatment, before any normal initialization (UI, DI, mutex, business code).
// Returns true: the process stops without starting the application.
if (GitHubUpdater.TryHandleUpdateMode(args, options))
{
    // LOT-003, G-003-003: run the real auxiliary update logic (wait, revalidate, replace, restart on N+1).
    // showFailureMessage is disabled for the automated scenario; no diagnostic is printed.
    _ = await GitHubUpdater.ApplyUpdateModeAsync(cancellationToken: default, showFailureMessage: false);

    var marker = Environment.GetEnvironmentVariable("OD_DEMO_MARKER");
    if (!string.IsNullOrEmpty(marker))
        File.WriteAllText(marker, DateTimeOffset.UtcNow.ToString("o"));

    return 0;
}

// LOT-003, G-003-003: local-source end-to-end update flow (check, consent, install, exit on ReadyToExit).
if (ReadOption(args, "--e2e-local") is not null)
{
    var updater = new GitHubUpdater(options);
    var check = await updater.CheckAsync(force: true);

    Console.WriteLine($"E2E_STATUS={check.Status}");
    if (check.Update is { } update)
    {
        Console.WriteLine($"E2E_UPDATE={update.CurrentVersion}->{update.RemoteVersion} {update.ReleaseUrl}");
        var result = await updater.InstallAsync(update, canClose: () => true);
        Console.WriteLine($"E2E_RESULT={result.Status}");

        // On ReadyToExit the host exits and the auxiliary process performs replacement + restart.
        return 0;
    }

    if (check.Diagnostic is { } e2eDiagnostic)
        Console.WriteLine($"E2E_DIAGNOSTIC={e2eDiagnostic}");

    return 0;
}

// Normal mode: the host application starts.
Console.WriteLine("NORMAL-MODE");

// Restart marker for the automated end-to-end update scenario (LOT-003, G-003-003).
// The auxiliary process restarts the installed EXE in normal mode; this records the
// restarted original path and the running assembly version (N+1 after an update).
if (Environment.GetEnvironmentVariable("OD_DEMO_RESTART_MARKER") is { Length: > 0 } restartMarker)
{
    var restartedVersion = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? string.Empty;
    File.WriteAllText(restartMarker, (Environment.ProcessPath ?? string.Empty) + "|" + restartedVersion, System.Text.Encoding.UTF8);
}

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

// LOT-003, G-003-005: console example checks, asks, installs and exits with the host in control.
if (args.Contains("--update"))
{
    var updater = new GitHubUpdater(options);
    var check = await updater.CheckAsync(force: true);

    Console.WriteLine($"STATUS={check.Status}");
    if (check.Diagnostic is { } diagnostic)
        Console.WriteLine($"DIAGNOSTIC={diagnostic}");

    if (check.Update is { } update)
    {
        Console.WriteLine($"UPDATE={update.CurrentVersion}->{update.RemoteVersion} {update.ReleaseUrl}");
        Console.WriteLine($"A new version {update.RemoteVersion} is available (you have {update.CurrentVersion}). Update now? [y/N] ");

        var answer = Console.ReadLine();
        if (answer is "y" or "Y" or "yes" or "Yes" or "o" or "O" or "oui" or "OUI")
        {
            // canClose: called after download, before the auxiliary process; saving in-progress work
            // would happen here. Authorizing shutdown (true) means the host must actually exit;
            // the library never calls Environment.Exit. The auxiliary replaces and restarts on N+1.
            var result = await updater.InstallAsync(update, canClose: () => true);
            Console.WriteLine($"INSTALL={result.Status}");

            return result.Status switch
            {
                InstallStatus.ReadyToExit => 0,   // host shuts itself down; auxiliary replaces + restarts
                InstallStatus.Cancelled => 0,     // refused shutdown; initial EXE intact, no auxiliary
                InstallStatus.Failed => WriteFailure(result.Diagnostic),
                _ => 1,
            };
        }

        // Later / no: nothing was downloaded; no EXE was modified.
        Console.WriteLine("Update declined; nothing was downloaded or modified.");
    }
}

return 0;

static int WriteFailure(UpdateDiagnostic? diagnostic)
{
    Console.WriteLine($"ERROR={diagnostic}");
    return 1;
}

static string? ReadOption(string[] args, string name)
{
    foreach (var arg in args)
    {
        if (arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
            return arg[(name.Length + 1)..];

    }

    return null;
}
