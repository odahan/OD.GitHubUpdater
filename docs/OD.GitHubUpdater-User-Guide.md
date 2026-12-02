# OD.GitHubUpdater user guide

## Install and configure

Add the NuGet package to the application project.

```powershell
dotnet add package OD.GitHubUpdater
```

This guide assumes a Windows x64 .NET 10 app published as one self-contained EXE and installed in a writable local NTFS directory. The updater uses standard user rights. Use one public GitHub repository and one stable asset name per executable. Configure the GitHub asset name even if the user later renames their local EXE.

```csharp
var updater = new GitHubUpdater(new UpdateOptions
{
    Owner = "your-account",
    Repository = "your-app",
    AssetName = "YourApp.exe",
    CheckInterval = TimeSpan.FromDays(7)
});
```

The updater captures these options when constructed. By default, the current version comes from the entry assembly. Set `CurrentVersion` explicitly when the application uses a different stable release version. A normal check runs immediately on first use and then respects `CheckInterval`. A manual check passes `force: true`.

## Console application

Handle the reserved mode before normal startup. In a console host, choosing `showFailureMessage: false` lets the host report auxiliary errors on standard error. Use the same candidate returned by the check, and only call `InstallAsync` after the user agrees.

```csharp
using OD.GitHubUpdater;

if (GitHubUpdater.TryHandleUpdateMode(args, null))
{
    var auxiliaryError = await GitHubUpdater.ApplyUpdateModeAsync(showFailureMessage: false);
    if (auxiliaryError is not null)
        Console.Error.WriteLine(auxiliaryError);
    return auxiliaryError is null ? 0 : 1;
}

var updater = new GitHubUpdater(new UpdateOptions
{
    Owner = "your-account",
    Repository = "your-app",
    AssetName = "YourApp.exe"
});

var check = await updater.CheckAsync(force: true);
if (check.Diagnostic is { } checkError)
{
    Console.Error.WriteLine(checkError);
    return 1;
}

if (check.Update is not { } update)
    return 0;

Console.Write($"Version {update.RemoteVersion} is available. Update and restart? [y/N] ");
if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
    return 0;

var result = await updater.InstallAsync(update, canClose: () => true);
if (result.Diagnostic is { } error)
    Console.Error.WriteLine(error);

return result.Status == InstallStatus.Failed ? 1 : 0;
```

Replace the example callback with the application's shutdown check if it has state to save. On `ReadyToExit`, the console entry point returns promptly. A long-running console app should exit its application loop at that point.

## WPF application

Set the project's startup object to your own `Program` and use an STA entry point. Match the names of the example `App` and `MainWindow` to your own classes. For an app with a single-instance lock, the marked position is where its existing single-instance setup belongs.

```csharp
using System;
using OD.GitHubUpdater;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (GitHubUpdater.TryHandleUpdateMode(args, null))
            return GitHubUpdater.ApplyUpdateModeAsync().GetAwaiter().GetResult() is null ? 0 : 1;

        // Acquire the application's single-instance lock here when applicable.
        var app = new App();
        app.InitializeComponent();
        return app.Run(new MainWindow());
    }
}
```

Call the following window method after `Loaded` or from a manual command. The sample callback authorizes shutdown because the example has no state to save. A real application can save work and return `false` if it needs to keep running. The callback may run outside the UI thread, so dispatch any WPF work.

```csharp
private async Task OfferUpdateAsync(GitHubUpdater updater, bool manual, CancellationToken token)
{
    var check = await updater.CheckAsync(force: manual, cancellationToken: token);
    if (check.Diagnostic is { } checkError && manual)
        MessageBox.Show(this, checkError.Message, "Update check");

    if (check.Update is not { } update)
        return;

    var answer = MessageBox.Show(this,
        $"Install version {update.RemoteVersion} and restart?",
        "Update available", MessageBoxButton.YesNo);
    if (answer != MessageBoxResult.Yes)
        return;

    var result = await updater.InstallAsync(update,
        canClose: () => Dispatcher.Invoke(() => true),
        cancellationToken: token);

    if (result.Status == InstallStatus.ReadyToExit)
        Application.Current.Shutdown();
    else if (result.Diagnostic is { } installError)
        MessageBox.Show(this, installError.Message, "Update failed");
}
```

Handle caller cancellation from `CheckAsync` at the window or command boundary. On a manual check, show `Failed` distinctly from `UpToDate`. Keep automatic check errors discreet. The WPF demo shows **Update** and **Later** buttons instead of a Yes/No dialog.

## Publish and recover

1. Build the Windows x64 EXE as self-contained single-file. Include native libraries in the bundle if required.
2. Publish a stable GitHub release with a numeric tag matching the app version, such as `v1.2.3`. Attach the EXE with the exact configured name and verify that GitHub reports its size and SHA-256.
3. When offered the release, the user can postpone it without downloading the EXE. The library verifies the published size and digest after consent, then asks whether the host can close.
4. `Cancelled` or `Failed` before handoff leaves the installed version in place. `ReadyToExit` means the auxiliary process was launched. It waits for the host to exit, replaces the EXE and launches the installed version at the original path and working directory.
5. The auxiliary reports a failure to replace or relaunch. Keep the error detail if you need help. See [manual restore](OD.GitHubUpdater-Manual-Restore.md) to copy back the previous EXE. For an unsupported path, install in a shorter writable local NTFS directory.

For repository verification, run `./tests/Verify-Release.ps1` from PowerShell 7 on Windows x64. Test builds of the examples can use a local asset. For a real pilot, use the candidate `.nupkg`, the published GitHub releases and the normal application update menu.
