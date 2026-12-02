# OD.GitHubUpdater

[![NuGet](https://img.shields.io/nuget/v/OD.GitHubUpdater)](https://www.nuget.org/packages/OD.GitHubUpdater)

Add consented updates to a Windows x64 .NET 10 app distributed as one self-contained EXE. The library uses public GitHub Releases and has zero production NuGet dependencies.

## Integrate

```powershell
dotnet add package OD.GitHubUpdater
```

Package page: [OD.GitHubUpdater on nuget.org](https://www.nuget.org/packages/OD.GitHubUpdater).

At the real entry point, handle `GitHubUpdater.TryHandleUpdateMode(args, null)` before starting the normal app or taking its single-instance mutex. If it returns `true`, call `ApplyUpdateModeAsync` and exit that process.

Configure the repository owner, repository name, and published EXE name. Call `CheckAsync()` after startup or `CheckAsync(force: true)` for a manual check. Offer **Update** and **Later** when a candidate is available. After consent, pass the candidate to `InstallAsync`. The library calls `canClose` after verification so the host can save its work or refuse shutdown. The host exits promptly on `ReadyToExit`. The auxiliary process replaces the EXE, saves the previous version, and starts the installed version.

## Publish the application

Publish a Windows x64 self-contained single-file EXE. Include native libraries in the bundle if the application requires them. Use a public repository and a stable GitHub release with a numeric tag matching the application version, such as `v1.2.3`. Attach the EXE under the exact configured asset name, using the same name for each release. GitHub must report the size and SHA-256. Install the app in a writable local NTFS directory.

## Restore the previous version

Close the app and any auxiliary update process. Keep a copy of the failing EXE if needed, then copy the verified `.od-backup` file to the original EXE name and path. Start the restored app. See [manual restore](docs/OD.GitHubUpdater-Manual-Restore.md) for interrupted updates.

## Guides and verification

- [User guide](docs/OD.GitHubUpdater-User-Guide.md) · [Dark HTML guide](docs/OD.GitHubUpdater-User-Guide.html)
- [Console example](samples/OD.GitHubUpdater.DemoHost) · [WPF example](samples/OD.GitHubUpdater.WpfDemo)
- From PowerShell 7 on Windows x64, run `./tests/Verify-Release.ps1`. The script reports its package and evidence directory.

For repository work, start with the [SAW bootstrap](SAW-Bootstrap-Readme.md) and [current status](STATUS.md).
