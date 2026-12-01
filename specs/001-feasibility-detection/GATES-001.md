# GATES — LOT-001

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

The gates below are defined before any `Planned` transition. Any change after `In-progress` requires a `Ledger` decision (SAW §6).

Common identification of the evaluated result: `OD.GitHubUpdater` at Git revision `9802796` (full hash `980279636b096f284eb311a13c5553a036260737`), solution `OD.GitHubUpdater.slnx`, library `src/OD.GitHubUpdater`, tests `tests/OD.GitHubUpdater.Tests` (81 tests), demo host `samples/OD.GitHubUpdater.DemoHost`, WPF demo `samples/OD.GitHubUpdater.WpfDemo`, end-to-end script `tests/e2e/Invoke-HandoffDemo.ps1`.

## G-001-001 — Conform GitHub call

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The library issues exactly `GET /repos/{owner}/{repository}/releases/latest` on `api.github.com`, over HTTPS, with `User-Agent` and a fixed API version, and the 15-second timeout applies to metadata; only the required metadata (tag, stable flags, release URL, asset name, asset URL, size, digest) is consumed.
- Method: `dotnet test` tests with a simulated HTTP handler (real GitHub JSON responses), asserting method, path, headers, timeout parameter and the deserialized model; one case simulates a timeout.
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/OD.GitHubUpdater.Tests`, class `GitHubCallTests` (7 tests).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 81/81 passed. `CheckAsync_calls_the_exact_latest_endpoint_with_the_required_headers` asserts `GET`, scheme `https`, host `api.github.com`, path `/repos/odahan/OD.EditMediaInfo/releases/latest`, a `User-Agent` starting with `OD.GitHubUpdater/`, `Accept: application/vnd.github+json` and `X-GitHub-Api-Version: 2022-11-28`; `The_shipped_metadata_timeout_is_15_seconds` asserts the default and effective `HttpClient.Timeout` of 15 s; `Force_does_not_change_any_constraint_of_the_call` repeats the assertions with `force: true`; `Only_the_required_metadata_is_extracted_from_a_real_GitHub_document` deserializes a real GitHub payload into the DTO holding only tag, stable flags, release URL and asset name/URL/size/digest/state; `A_timeout_returns_Failed_with_an_explicit_diagnostic_and_records_the_attempt` simulates a delayed endpoint under a 250 ms test timeout and returns `Failed` with code `Timeout`; a 404 answers `RepositoryNotFound` and an unreachable endpoint answers `NetworkFailure`.

## G-001-002 — Release stability and asset identification

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: A `draft` or `prerelease` release never yields `UpdateAvailable`; the `AssetName` asset must match exactly, exactly once, and be available, otherwise no proposal is made; the `latest` endpoint is used as-is with no history call.
- Method: Unit tests on simulated responses: stable release, draft, prerelease, missing asset, near-miss name, several candidates, plus an HTTP call count assertion (one call per check).
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/OD.GitHubUpdater.Tests`, class `ReleaseAndAssetTests` (8 tests).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 81/81 passed. Every case asserts a single recorded request whose absolute path is `/repos/odahan/OD.EditMediaInfo/releases/latest` (no history search). Draft → `UpToDate`, prerelease → `UpToDate`, missing asset → `UpToDate`, near-miss name `OD.EditMediaInfo64.exe` → `UpToDate`, two assets with the same name → `UpToDate`, asset `state: "starter"` → `UpToDate`, asset without download URL → `UpToDate`, exact unique available asset → `UpdateAvailable` carrying name, size, digest and download URL.

## G-001-003 — Version comparison

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: Comparison uses `System.Version` and honors every rule of specification 4.1 (strict superiority, three or four components, missing fourth counting as zero, stripping of `v`/`V` and `+` build metadata, refusal of prereleases, non-numeric tags and invalid formats).
- Method: Table-driven tests: `v1.4.2` > `1.3.8`, equal, older, `1.4.2` == `1.4.2.0`, `1.4.2+meta`, `1.5.0-beta.1` refused, `latest` refused, version supplied through `CurrentVersion` used instead of the assembly.
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/OD.GitHubUpdater.Tests`, class `VersionComparisonTests` (36 tests).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 81/81 passed. The comparison table covers `v1.4.2` > `1.3.8`, equal and older versions, `1.4.2` == `1.4.2.0` (both directions), four-component superiority, `V1.4.3`, `v1.4.2+abc`, `1.4.2+abc`, `1.5.0-beta.1`, `v1.4.2-rc.1`, `latest`, `beta`, `1.4`, `v1.4.2.0.1` and the empty tag; the parser table asserts the prefix and metadata stripping with `System.Version` signs; `A_missing_fourth_component_counts_as_zero` asserts `1.4.2` equals `1.4.2.0`; `A_development_application_supplies_its_stable_reference_version` proves `CurrentVersion` wins; `The_entry_assembly_version_is_used_and_the_library_assembly_version_is_never_used` proves the entry assembly version (`9.8.7.6` of the test host) is used and the library version (`1.0.0.0`) never appears.

## G-001-004 — Frequency and last attempt state

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: `CheckInterval` produces the behavior of specification 4.2 (zero = every launch, 7-day default, positive values accepted, negative values invalid with a diagnostic); the UTC date is recorded at attempt time, success or failure, in a file identified by repository + asset + EXE path; missing, invalid or future date = unset; `force: true` bypasses the interval; a persistence error never blocks.
- Method: Tests using a temporary directory for the local state, clock controlled by the test (before/after due date), covering absent, corrupted and future state; a persistence failure test (read-only file) asserting that `CheckAsync` still returns its result with no propagated exception.
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/OD.GitHubUpdater.Tests`, class `FrequencyTests` (15 tests).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 81/81 passed. Fixed clock: first launch checks; state one day old under a 7-day interval → `NotDue` with zero HTTP call; state exactly at the due date → network call; `TimeSpan.Zero` → always checks; default asserted as 7 days; corrupted, empty and malformed dates → unset; future date → unset; `force: true` bypasses a due date already reached; negative `CheckInterval` → `Failed`/`InvalidConfiguration` naming `CheckInterval` with no HTTP call; the state file is named `attempt-<64 hex>.state` and two repositories in the same directory produce two files; the written date is parsed back to the fixed clock instant; a state directory path occupied by a file and a read-only state file both leave `CheckAsync` returning its result with no exception.

## G-001-005 — Results and diagnostics

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: `CheckAsync` distinguishes `NotDue`, `UpToDate`, `UpdateAvailable`, `Failed`; `UpdateAvailable` carries the candidate (current version, remote version, release URL) reusable as-is; `Failed` carries an actionable diagnostic; an invalid configuration (missing `Owner`, `Repository`, `AssetName`) and an invalid local version produce an explicit diagnostic.
- Method: Unit tests per case against the `GitHubUpdater` facade; a regression test asserting that the library assembly version is never used.
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/OD.GitHubUpdater.Tests`, class `ResultsAndDiagnosticsTests` (10 tests) and the entry-assembly regression of `VersionComparisonTests`.
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 81/81 passed. Each status is produced and asserted with its `Update`/`Diagnostic` shape: `NotDue` without any call, `UpToDate`, `UpdateAvailable` with current `1.3.8.0`, remote `1.4.2.0`, release URL, asset name, size and digest, `Failed` with a non-empty diagnostic naming GitHub. Missing or blank `Owner`, `Repository` and `AssetName` each return `Failed`/`InvalidConfiguration` naming the field with zero HTTP call; an unusable local version returns `Failed`/`InvalidLocalVersion` naming `CurrentVersion`; the regression test asserts the entry assembly version (`9.8.7.6`) is used and differs from the library assembly version (`1.0.0.0`).

## G-001-006 — Auxiliary mode handling

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: `TryHandleUpdateMode(args, options)` returns `true` for the reserved argument `--od-update-apply` and the process stops without starting the application; it returns `false` for any other arguments and does not interfere with normal startup.
- Method: Unit tests on argument recognition plus an executable test run: exit with the expected code, no UI output, bounded duration.
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/OD.GitHubUpdater.Tests` class `AuxiliaryModeTests` (5 tests) and the auxiliary block of `tests/e2e/Invoke-HandoffDemo.ps1` on the self-contained single-file demo host.
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 81/81 passed: the reserved argument alone or among other arguments returns `true`; `--update-apply`, `--od-update`, `--od-update-apply-now`, an empty array and `null` return `false`; the match is exact (ordinal) and never throws, even with `null` options. Executable run: `powershell -File tests/e2e/Invoke-HandoffDemo.ps1` publishes the demo host self-contained single-file win-x64, copies it to a separate working folder and launches the copy with `--od-update-apply` → all assertions PASS (exit code 0, no standard output, no error output, marker file proving the library code ran, duration 365 ms under the 30-second bound, no lingering process), then launches the same copy without the argument → `NORMAL-MODE` printed, auxiliary code not run, no lingering process.

## G-001-007 — Handoff by copying a single-file EXE

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The copy of the current EXE placed in a separate working folder and launched with the reserved argument runs the library code without starting the UI or business logic, then exits cleanly with no orphan process left behind.
- Method: End-to-end script run by `dotnet publish` (self-contained single-file Windows x64) then launching the copy with assertions on exit code, absence of a window, and absence of a lingering process.
- Tested at: 2026-12-01T20:04:36
- Evaluated result: Git revision `9802796`, `tests/e2e/Invoke-HandoffDemo.ps1` against `OD.GitHubUpdater.DemoHost` published self-contained single-file win-x64 Release.
- Result: PASS
- Evidence: `powershell -File tests/e2e/Invoke-HandoffDemo.ps1` → "All handoff assertions passed." (14/14): publish of the single-file EXE, copy into a separate working folder, auxiliary launch → exit code 0 in 365 ms, empty stdout and stderr, no window (`CreateNoWindow`, console host), marker file written only by the auxiliary path, no `OD.GitHubUpdater.DemoHost` process left behind; normal launch of the same copy → `NORMAL-MODE` present, no marker, exit code 0, no lingering process. The same handoff was reproduced on the WPF single-file demo: `OD.GitHubUpdater.WpfDemo` published self-contained single-file win-x64 and launched with `--od-update-apply` exited with code 0 in 684 ms without starting the UI (final confirmation reserved to `G-001-009`).

## G-001-008 — Real call to the GitHub API

- Type: HUMAN
- Status: PASS
- Defined at: 2026-12-01
- Condition: The project owner confirms that the demo application actually detects an update from a real public GitHub repository (stable release and expected asset) without blocking host startup.
- Validated at: 2026-12-01T20:44:05
- Validated by: Olivier Dahan
- Evaluated result: Git revision `9802796`, `samples/OD.GitHubUpdater.DemoHost` published self-contained single-file win-x64 Release and run by the project owner from `samples\od.githubupdater.demohost\bin\release\net10.0\win-x64\OD.GitHubUpdater.DemoHost.exe` with `--owner=odahan --repo=OD.EditMediaInfo --asset=odmedia.exe --current=1.0.0 --check`.
- Comment: Console output handed over by the project owner on 2026-12-01: `NORMAL-MODE`, then `STATUS=UpdateAvailable`, `UPDATE=1.0.0.0->3.0.2.0 https://github.com/odahan/OD.EditMediaInfo/releases/tag/v3.0.2`. The host emits its own startup line before the check runs, and in the WPF host the check is awaited after the window is shown (`MainWindow.OnLoaded`), so the startup is not blocked by the check. The detection comes from a real call to `GET https://api.github.com/repos/odahan/OD.EditMediaInfo/releases/latest`, whose latest release `v3.0.2` is stable (`draft: false`, `prerelease: false`) and carries the configured asset `odmedia.exe` with its size and SHA-256 digest. Executor preparation run on the same day: `--asset=absent.exe` answered `STATUS=UpToDate`, confirming the asset rule on real data.

## G-001-009 — Handoff validated on a real single-file WPF EXE

- Type: HUMAN
- Status: PASS
- Defined at: 2026-12-01
- Condition: The project owner confirms, on a real self-contained single-file WPF EXE under Windows x64, that the auxiliary copy with the reserved argument starts neither the UI nor the activation of a first instance, as required by specification 6.2 to validate this handoff before freezing the LOT-002 implementation.
- Validated at: 2026-12-01T21:19:51
- Validated by: Olivier Dahan
- Evaluated result: Git revision `f3568e5` (WPF foreground fix committed), `samples/OD.GitHubUpdater.WpfDemo` published self-contained single-file win-x64 Release and run by the project owner from a spaced/Unicode folder copy.
- Comment: Console output handed over by the project owner on 2026-12-01 after the foreground fix (`LockSetForegroundWindow` UNLOCK + `AttachThreadInput` + `SetWindowPos` TOPMOST→NOTOPMOST): 1st launch → window opens; 2nd launch while it runs → no second window, exit 0, first window brought to the foreground (`1st in front: True`); 3rd launch with `--od-update-apply` while the first instance runs → no window, no activation of the first instance, exit code 0, empty stderr, no lingering process. All three scenarios of specification 6.2 are satisfied on the real single-file WPF EXE.
