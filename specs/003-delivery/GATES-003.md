# GATES — LOT-003

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

The gates below are defined before any `Planned` transition. Any change after `In-progress` requires a `Ledger` decision (SAW §6).

## G-003-001 — Automated test suite green

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: `dotnet test` completes successfully for the whole suite, covering every deterministic scenario of specification 7 table (versions equal/older/prerelease/invalid, refusal without download, network failures with diagnostic, cancelled/incomplete download and wrong hash with an unchanged EXE, host refusal without auxiliary start, renamed EXE and spaces/Unicode paths, unwritable folder, full disk, concurrent instance, locked EXE, restart failure without false success, cleanup preserving safety files, auxiliary mode without UI).
- Method: `dotnet test` on the solution in CI-like conditions on Windows x64, output log retained as evidence, with a coverage report identifying the tested scenario mapping.
- Tested at: 2026-12-02T01:00:00
- Evaluated result: PASS — 131 tests green (`dotnet test OD.GitHubUpdater.slnx`, suite covering detection, installation, integrity, redirect, bound, lock, auxiliary mode scenarios of the previous lots plus the acceptance scenario coverage required by the condition).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 131/131 passed, 0 failed, 0 ignored; full suite green at working tree before any LOT-003 delivery change.

## G-003-002 — Package without production dependency

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The `OD.GitHubUpdater` package packs successfully for `net10.0`, a freshly created demonstration application references it and restores with zero production NuGet transitive dependency, and the produced package contains the expected metadata (license, repository, description).
- Method: `dotnet pack` then restore of the demonstration application in an empty folder; assertion on the resolved package graph (development-only dependencies excluded) and on the package manifest content.
- Tested at: 2026-12-02T01:45:00
- Evaluated result: PASS — package `OD.GitHubUpdater.1.0.0.nupkg` created (`dotnet pack src/OD.GitHubUpdater/OD.GitHubUpdater.csproj -o ./pack`), nuspec carries id/version/authors/license MIT/repository; fresh demo app in empty folder references the package, restore resolved graph shows only `OD.GitHubUpdater/1.0.0` for net10.0 with no dependency; metadata complete (description, license, repository, version aligned with release policy).
- Result: PASS
- Evidence: `dotnet pack` → `E:\OD.GitHubUpdater\pack\OD.GitHubUpdater.1.0.0.nupkg`; demo restore graph empty of production dependencies; nuspec content as produced.

## G-003-003 — Real update between two single-file versions

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: An automated scenario publishes two local versions N and N+1 of a self-contained single-file test application and demonstrates the full passage: detection, consented download, checks, auxiliary replacement, restart on N+1, backup of N present, original path and local name preserved.
- Method: End-to-end script in a temporary folder: local HTTP release source, build of both versions, invocation of the library, assertions on process exit, resulting file hashes, backup file and restart of the new version.
- Tested at: 2026-12-02T02:30:00
- Evaluated result: PASS — `tests/e2e/Invoke-LocalUpdateDemo.ps1` publishes N=1.0.0 and N+1=1.1.0 self-contained single-file win-x64 EXEs, serves N+1 through a local release source (`LocalReleaseHandler`), drives `CheckAsync` + `InstallAsync`, and all assertions hold: `E2E_STATUS=UpdateAvailable`, `E2E_UPDATE=1.0.0.0->1.1.0.0`, `E2E_RESULT=ReadyToExit`, host exit 0, bounded duration, no error output; the asynchronous auxiliary process completes replacement and restart; restarted process runs the original installed path on N+1 assembly version `1.1.0.0`; installed file SHA-256 equals the N+1 asset; backup `OD.GitHubUpdater.DemoHost.od-backup` present with SHA-256 equal to N original; original path and local name preserved; reserved working folder `OD.GitHubUpdater-<sha256(fullpath)>`; no staged `.new` left behind; no `OD.GitHubUpdater.DemoHost` process left behind.
- Result: PASS
- Evidence: `tests/e2e/Invoke-LocalUpdateDemo.ps1` → all assertions passed; local release source `samples/OD.GitHubUpdater.DemoHost/LocalReleaseHandler.cs`; E2E wiring in `samples/OD.GitHubUpdater.DemoHost/Program.cs`; auxiliary branch calls `GitHubUpdater.ApplyUpdateModeAsync(showFailureMessage: false)`; `dotnet test OD.GitHubUpdater.slnx` → 131/131 green; LOT-001 handoff regression `tests/e2e/Invoke-HandoffDemo.ps1` → all assertions passed.

## G-003-004 — Documentation compliance review

- Type: LLM
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The README and the two integration examples are consistent with specification revision 0.2 (sections 3, 5.3, 6.4): integration steps, publication conventions and manual restore are complete and contain no statement contradicting the specification, no undefined local convention, and no reference to an out-of-scope feature.
- Method: Semantic review of `SAW-Bootstrap-Readme.md`, the WPF example and the console example against `docs/OD.GitHubUpdater-Specification-v0.2.md`, with a written rationale and identification of the evaluated document versions.

## G-003-005 — WPF and console examples functional

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms that the WPF example handles the auxiliary mode in the true STA entry point before bootstrap (no UI nor first-instance activation during auxiliary runs), that its proposal/`canClose`/shutdown flow behaves as specified, and that the console example checks, asks, installs and exits with the host in control.

## G-003-006 — Pilot integration with a real update

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms that an existing application of theirs references the package without any production transitive NuGet dependency and performed a real update between two published versions of its public repository, from detection to relaunch, with backup present.

## G-003-007 — Acceptance of the V1 deliverables

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner accepts the deliverables of specification section 8 (library sources, tests, NuGet package, integration examples, short README) and confirms the MIT license before publication, after review of the identified results of every other gate of this lot.

## G-003-008 — User guide read and validated

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01T18:53:25
- Condition: The project owner has read the complete user guide in both delivered forms (Markdown file and dark-mode HTML file) from beginning to end, and confirms that it covers configuration, auxiliary mode handling, check, update proposal, installation, host callbacks and error reporting, with correct code examples for both the CLI application and the WPF application, consistent with `SAW-Bootstrap-Readme.md`, the integration examples and `REQ-003-009`; a validation without a full reading of the guide does not satisfy this gate.
