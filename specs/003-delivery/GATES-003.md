# GATES — LOT-003

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

The gates below are defined before any `Planned` transition. Any change after `In-progress` requires a `Ledger` decision (SAW §6).

## G-003-001 — Automated test suite green

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Run the xUnit stage of tests/Verify-Release.ps1 on Windows x64. Keep the result and explain any skipped Windows fixture.

- Tested at: 2026-12-02T08:19:46
- Evaluated result: 1.0.0-rc.1, working tree based on bab7566, verification run artifacts/odu-verify-c483061a.
- Evidence: Windows x64, SDK 10.0.404. Build succeeded with zero warnings and zero errors. xUnit: 142 passed, zero failed, one skipped because this Windows environment did not permit creating the test junction.

- RC2 recheck at 2026-12-02T09:09:35: The solution rebuilt with zero warnings and zero errors. xUnit passed 142 tests with zero failures and one skipped junction fixture. Run: artifacts/odu-verify-eae2106f.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: `dotnet test` completes successfully for the whole suite, covering every deterministic scenario of specification 7 table (versions equal/older/prerelease/invalid, refusal without download, network failures with diagnostic, cancelled/incomplete download and wrong hash with an unchanged EXE, host refusal without auxiliary start, renamed EXE and spaces/Unicode paths, unwritable folder, full disk, concurrent instance, locked EXE, restart failure without false success, cleanup preserving safety files, auxiliary mode without UI).
- Method: `dotnet test` on the solution in CI-like conditions on Windows x64, output log retained as evidence, with a coverage report identifying the tested scenario mapping.
- Tested at: 2026-12-02T01:00:00
- Evaluated result: PASS — 131 tests green (`dotnet test OD.GitHubUpdater.slnx`, suite covering detection, installation, integrity, redirect, bound, lock, auxiliary mode scenarios of the previous lots plus the acceptance scenario coverage required by the condition).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` → 131/131 passed, 0 failed, 0 ignored; full suite green at working tree before any LOT-003 delivery change.

</details>

## G-003-002 — Package without production dependency

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Build the package and compile both samples against it from the local feed. Verify the net10.0 manifest has zero production dependencies.

- Tested at: 2026-12-02T08:19:46
- Evaluated result: 1.0.0-rc.1, working tree based on bab7566, verification run artifacts/odu-verify-c483061a.
- Evidence: The package manifest declares zero production dependencies and contains the library, XML API docs, README and license text. Both samples built from the candidate feed through PackageReference. SHA-256: dcfc1eedde68799d98f08c649ae98f25b6a05bf8670572da337043cfb502ae6c.

- RC2 recheck at 2026-12-02T09:09:35: Both examples compiled against the local package. Package SHA-256: 7ea574635a015bb5d8263143e6f493612299c5f51d2e6aad06736f074484dab6. Run: artifacts/odu-verify-eae2106f.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The `OD.GitHubUpdater` package packs successfully for `net10.0`, a freshly created demonstration application references it and restores with zero production NuGet transitive dependency, and the produced package contains the expected metadata (license, repository, description).
- Method: `dotnet pack` then restore of the demonstration application in an empty folder; assertion on the resolved package graph (development-only dependencies excluded) and on the package manifest content.
- Tested at: 2026-12-02T01:45:00
- Evaluated result: PASS — package `OD.GitHubUpdater.1.0.0.nupkg` created (`dotnet pack src/OD.GitHubUpdater/OD.GitHubUpdater.csproj -o ./pack`), nuspec carries id/version/authors/license MIT/repository; fresh demo app in empty folder references the package, restore resolved graph shows only `OD.GitHubUpdater/1.0.0` for net10.0 with no dependency; metadata complete (description, license, repository, version aligned with release policy).
- Result: PASS
- Evidence: `dotnet pack` → `E:\OD.GitHubUpdater\pack\OD.GitHubUpdater.1.0.0.nupkg`; demo restore graph empty of production dependencies; nuspec content as produced.

</details>

## G-003-003 — Real update between two single-file versions

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Run the local single-file scenario and verify refusal, original-path relaunch, SHA-256 of the installed EXE and backup, and manual restore.

- Tested at: 2026-12-02T08:19:46
- Evaluated result: 1.0.0-rc.1, working tree based on bab7566, verification run artifacts/odu-verify-c483061a.
- Evidence: The local 1.0.0 to 1.1.0 scenario passed under a renamed EXE, spaces, Unicode and a 198-character installed EXE path. It covered refusal without staging, verified replacement and backup SHA-256, restart at the original path and working directory, and manual restore. A separate local failure run confirmed the restart diagnostic and the preserved previous EXE with an invalid executable fixture.

- RC2 recheck at 2026-12-02T09:09:35: The local single-file update, refusal, restart and restore all passed. Calling the installed executable in auxiliary mode reported NoPendingUpdate and skipped normal startup. Run: artifacts/odu-verify-eae2106f.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: An automated scenario publishes two local versions N and N+1 of a self-contained single-file test application and demonstrates the full passage: detection, consented download, checks, auxiliary replacement, restart on N+1, backup of N present, original path and local name preserved.
- Method: End-to-end script in a temporary folder: local HTTP release source, build of both versions, invocation of the library, assertions on process exit, resulting file hashes, backup file and restart of the new version.
- Tested at: 2026-12-02T02:30:00
- Evaluated result: PASS — `tests/e2e/Invoke-LocalUpdateDemo.ps1` publishes N=1.0.0 and N+1=1.1.0 self-contained single-file win-x64 EXEs, serves N+1 through a local release source (`LocalReleaseHandler`), drives `CheckAsync` + `InstallAsync`, and all assertions hold: `E2E_STATUS=UpdateAvailable`, `E2E_UPDATE=1.0.0.0->1.1.0.0`, `E2E_RESULT=ReadyToExit`, host exit 0, bounded duration, no error output; the asynchronous auxiliary process completes replacement and restart; restarted process runs the original installed path on N+1 assembly version `1.1.0.0`; installed file SHA-256 equals the N+1 asset; backup `OD.GitHubUpdater.DemoHost.od-backup` present with SHA-256 equal to N original; original path and local name preserved; reserved working folder `OD.GitHubUpdater-<sha256(fullpath)>`; no staged `.new` left behind; no `OD.GitHubUpdater.DemoHost` process left behind.
- Result: PASS
- Evidence: `tests/e2e/Invoke-LocalUpdateDemo.ps1` → all assertions passed; local release source `samples/OD.GitHubUpdater.DemoHost/LocalReleaseHandler.cs`; E2E wiring in `samples/OD.GitHubUpdater.DemoHost/Program.cs`; auxiliary branch calls `GitHubUpdater.ApplyUpdateModeAsync(showFailureMessage: false)`; `dotnet test OD.GitHubUpdater.slnx` → 131/131 green; LOT-001 handoff regression `tests/e2e/Invoke-HandoffDemo.ps1` → all assertions passed.

</details>

## G-003-004 — Documentation compliance review

- Type: LLM
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Read the README and Markdown/HTML guide against the public API and examples. Verify that setup, release, shutdown, error reporting and restore instructions agree.

- Tested at: 2026-12-02T08:19:46
- Evaluated result: 1.0.0-rc.1, working tree based on bab7566, verification run artifacts/odu-verify-c483061a.
- Evidence: The README and guide describe the public API consumed by the two sample builds, including startup, consent, callback dispatch, shutdown, publication, and recovery. The rendered HTML body matches the Markdown guide.

- RC2 recheck at 2026-12-02T09:09:35: The validated guides are unchanged. The RC2 presentation changes preserve the described entry-point, consent and restart flow. Run: artifacts/odu-verify-eae2106f.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: LLM
- Status: PASS
- Defined at: 2026-12-01
- Condition: The README and the two integration examples are consistent with specification revision 0.2 (sections 3, 5.3, 6.4): integration steps, publication conventions and manual restore are complete and contain no statement contradicting the specification, no undefined local convention, and no reference to an out-of-scope feature.
- Method: Semantic review of `SAW-Bootstrap-Readme.md`, the WPF example and the console example against `docs/OD.GitHubUpdater-Specification-v0.2.md`, with a written rationale and identification of the evaluated document versions.
- Tested at: 2026-12-02T03:00:00
- Result: PASS
- Evidence: Written rationale below; fixes applied in this gate (auxiliary `ApplyUpdateModeAsync`, root README bootstrap); `dotnet test OD.GitHubUpdater.slnx` 131/131; WPF example builds; `Invoke-HandoffDemo.ps1` console regression passes; `Invoke-LocalUpdateDemo.ps1` G-003-003 passes.

### Review rationale (G-003-004)

Scope: specification `docs/OD.GitHubUpdater-Specification-v0.2.md` revision **0.2**, sections **3, 5.3, 6.4** (+ 5.2/6.2 cited for auxiliary clarity). Language: the product's own artifacts are US English; the reviewed specification source file is itself written in French and is compared in original language (not a contradiction of a reviewed document's content).

Evaluated documents and versions (master before this gate's fixes + after):
- `README.md` root — GitHub homepage (created for the project homepage; lot table; quick links; manual restore; spec link). 
- `SAW-Bootstrap-Readme.md` — S.A.W. 3.2 protocol bootstrap (not product README); references spec revision 0.2; mandatory read order; gate/ledger rules. Gate method names this file; condition says "README". Both are reviewed.
- `docs/OD.GitHubUpdater-Manual-Restore.md` — manual restore.
- Console example `samples/OD.GitHubUpdater.DemoHost` (`Program.cs`, `LocalReleaseHandler.cs`, `OD.GitHubUpdater.DemoHost.csproj`).
- WPF example `samples/OD.GitHubUpdater.WpfDemo` (`Program.cs`, `App.xaml.cs`, `MainWindow.xaml(.cs)`, `ForegroundWindow.cs`, `OD.GitHubUpdater.WpfDemo.csproj`).

Section 3 (publication on GitHub): stable latest release; numeric tag `v1.4.2`/`1.4.2`; `v`/`V` prefix + `+` build metadata stripped; `System.Version`, 3 or 4 numeric components, missing 4th = 0; prerelease/invalid refused; stable only; app version == tag; single self-contained single-file EXE, known stable name; per-architecture explicit asset; no token, no server, no manifest, no signing file; `latest` endpoint as-is. No reviewed document contradicts this; no publication convention is left undefined. Noted (not contradiction): spec §3 example asset `OD.EditMediaInfo.exe`, real pilot (`F-003-001`) `odahan/OD.EditMediaInfo` asset `odmedia.exe`, and examples use app-specific asset names; `--asset` is overridable and spec says each app names its own asset.

Section 5.3 (integration): configuration shared at normal start and auxiliary; `TryHandleUpdateMode(args, options)` called at entry before UI, DI, single-instance mutex and business code; returns `true` → stop without starting app nor activating first instance. WPF does this in the true STA `Main` before bootstrap (no window, no activation, no mutex). `CheckAsync(force:false,...)`; host shows proposal; two answers (update / later); no version-skip/preferences; `InstallAsync(update, canClose,...)`; `canClose` after download before auxiliary, for saving in-progress work; `ReadyToExit` → host closes itself, no `Environment.Exit`, no re-confirmation after auxiliary started; `Failed` → report; host remains in control; host-provided callbacks; manual check distinguishes failed / no-update / update-available; no production NuGet dependency; no out-of-scope feature. 

Section 6.4 (failure and backup): before replacement any cancellation/error leaves original EXE intact; on replacement failure inspect file state, keep useful elements, don't assume `File.Replace` exception = intact target; after successful replacement keep old EXE under non-executable backup; if new version fails to start keep backup and report restorable path; no automatic rollback, no application-start validation, no automatic resume in V1; auxiliary signals post-shutdown failure with at least local diagnostic + simple Windows message (system API, no WPF) + backup path; backup remains accessible; at next normal start clean only unused library temporaries, don't delete auxiliary while running, keep last successful backup, delete prior known backups only after a new successful replacement, preserve rescue on uncertainty, no folder scanning; manual procedure documented. `docs/OD.GitHubUpdater-Manual-Restore.md` matches §6.4 exactly: close app + auxiliary, keep failing EXE, backup `<application-name>.od-backup`, working folder `OD.GitHubUpdater-<hash>`, copy/rename backup to original name, relaunch, no application-data restore, single backup overwritten after next success. Root `README.md` and both examples reference it; no undefined local convention is introduced (reserved `--od-update-apply`, `OD.GitHubUpdater-<hash>`, `.new`, `.od-backup`, `%LOCALAPPDATA%/OD.GitHubUpdater`, named mutex all come from spec/library).

Contradictions found and corrected in this gate:
1. Auxiliary contradiction: `GitHubUpdater.TryHandleUpdateMode` only detects `--od-update-apply`, but spec §6.2/§6.4 require replacement + restart + failure signalling. Both delivered examples returned without applying. Fixed: console `DemoHost` calls `GitHubUpdater.ApplyUpdateModeAsync(showFailureMessage: false)` (internal, `InternalsVisibleTo`, no output, no blocking dialog; G-003-003 + LOT-001 regression); WPF calls public `GitHubUpdater.ApplyUpdateModeAsync()` (`showFailureMessage: true`, Windows message per §6.4) blocking in true-STA `Main` before any UI/mutex, no normal UI, no first-instance activation. 
2. Bootstrap contradiction: root `README.md` listed `README.md` first and omitted `SAW-Bootstrap-Readme.md`/`LEDGER.md`. Fixed to defer to `SAW-Bootstrap-Readme.md` mandatory order.

Notable observations (do not affect the verdict on reviewed scope):
- Spec §5.2 lists three operations sufficient + §5.3 minimal `if (TryHandleUpdateMode(...)) return;`, while §6.2/§6.4 require the auxiliary to actually replace/restart and signal; library exposes `ApplyUpdateModeAsync`. Examples now call it. Reconciling spec wording would require a `LEDGER.md` decision (SAW: no spec change in meaning without ledger); no spec edit made here. 
- Console adds LOT-003 G-003-003 test-only instrumentation (`--e2e-local`, `--e2e-asset-path`, `--e2e-current`, `--e2e-remote`, `--e2e-owner/--e2e-repo/--e2e-asset`, `LocalReleaseHandler`, `OD_DEMO_MARKER`, `OD_DEMO_RESTART_MARKER`); these are explicit automated-test scaffolding, not product integration conventions, do not contradict spec, and are not used in normal operation. 
- WPF example's `MainWindow` currently checks and displays status + release URL; full proposal / `canClose` / shutdown flow functional validation is separately tracked by **G-003-005 (HUMAN)**, outside this documentation-consistency gate. 
- Spec §4.4/5.3 use `CanCloseAsync`/`ConfirmUpdateAsync`; console uses `canClose: () => true` in its automated E2E mode; host-provided callbacks are host adaptable per spec.

</details>

## G-003-005 — WPF and console examples functional

- Type: HUMAN
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Run the console and WPF examples. Verify Later, Update and host-controlled shutdown. The WPF auxiliary launch must skip normal UI and instance activation.
- Owner observation: The local WPF update reached 1.1.0. The owner requested clearer messages when the auxiliary mode is invoked without a pending update and when the updated demo opens again. The revised presentation was tested by the owner.

- Retest build: RC2 WPF sample, versions 1.0.0 and 1.1.0, artifacts/lot003-wpf-rc2-e277dd5f. An auxiliary launch of the installed executable reports No update pending. The restarted window shows the application is ready.

- Validated at: 2026-12-02T09:22:41
- Validated by: Olivier Dahan
- Owner evidence: Auxiliary mode reports no pending update. The WPF demo offers the update, installs it after consent and opens again in the ready state. The owner accepted this gate and asked that the welcome page display the running version without requiring another validation. The welcome page update compiled without warnings and was staged in artifacts/lot003-wpf-welcome-3e313d88.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms that the WPF example handles the auxiliary mode in the true STA entry point before bootstrap (no UI nor first-instance activation during auxiliary runs), that its proposal/`canClose`/shutdown flow behaves as specified, and that the console example checks, asks, installs and exits with the host in control.

</details>

## G-003-006 — Pilot integration with a real update

- Type: HUMAN
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Using the candidate NuGet package, update an existing app between two public GitHub releases. Record the app versions, package version, relaunch and backup.
- Preparation: The OD.EditMediaInfo CLI and GUI pin OD.GitHubUpdater 1.0.0-rc.2. Released v3.1.3 (27cfd01) and v3.1.4 (9638ea3), and verified the GitHub SHA-256 and size for all four assets. GitHub designated v3.1.4 as latest.
- Local proof: Downloaded the public v3.1.3 CLI asset and ran the real update from public GitHub Releases. Verified the v3.1.4 installed hash, the auxiliary restart marker, and the v3.1.3 backup hash. The relaunched CLI reported its normal redirected-terminal limitation. Evidence: artifacts/odmedia-pilot-3.1.3-3.1.4/public-cli-00610a29/update.log.
- Human check: The GUI copy of v3.1.3 is ready in artifacts/odmedia-pilot-3.1.3-3.1.4/GUI validation. The owner confirmed that the manual Help command finds the newer version. Installation was deferred while checking whether startup should show a dialog. In v3.1.3, a due startup check runs in the background and changes the Help menu label when an update is found. The manual command is the intended way to open the installation dialog. Owner confirmation of the GUI installation remains pending.
- Related owner validation at 2026-12-02T09:37:09 (Olivier Dahan): The separate local preview (artifacts/odmedia-banner-preview-fffb436d) passed the visible update notice test. The owner confirmed the banner and matching Help status. This preview did not replace the published pilot assets.
- Follow-up at 2026-12-02T09:46:11. The owner removed v3.1.4 from the public releases and kept v3.1.3 as latest. The prior v3.1.3 to v3.1.4 CLI run remains historical evidence. The owner requested cleanup of generated test artifacts; the paths above are historical. OD.EditMediaInfo v3.1.5 (5a9e5a1), with the update banner and the offline HTML manual in Help, is prepared locally as the next release candidate. The remaining GUI installation requires a published successor.
- Follow-up at 2026-12-02T09:49:40. The owner authorized v3.1.5 publication. Tag v3.1.5 points to 5a9e5a1 and GitHub designates it as the latest stable release. Both public asset sizes and SHA-256 digests match the reviewed binaries. A freshly downloaded public v3.1.3 CLI updated to v3.1.5. The restart marker, installed SHA-256 and previous-version backup SHA-256 were verified. The restarted command emitted its standard redirected-terminal notice. Temporary pilot files were removed. The owner GUI confirmation remains pending.

- Validated at: 2026-12-02T09:51:20
- Validated by: Olivier Dahan
- Owner evidence: Confirmed the real OD.EditMediaInfo v3.1.3 to v3.1.5 graphical update. The earlier CLI verification independently confirmed restart and backup.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms that an existing application of theirs references the package without any production transitive NuGet dependency and performed a real update between two published versions of its public repository, from detection to relaunch, with backup present.

</details>

## G-003-007 — Acceptance of the V1 deliverables

- Type: HUMAN
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: After the other gates, accept the candidate and confirm the MIT license before publication.
- License: Confirmed by Olivier Dahan in D-003. V1 acceptance remains pending.

- Validated at: 2026-12-02T09:53:27
- Validated by: Olivier Dahan
- Evidence: The owner explicitly accepted the V1 deliverables after reviewing the convergence and validating the graphical pilot. MIT was confirmed in D-003.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner accepts the deliverables of specification section 8 (library sources, tests, NuGet package, integration examples, short README) and confirms the MIT license before publication, after review of the identified results of every other gate of this lot.

</details>

## G-003-008 — User guide read and validated

- Type: HUMAN
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-002
- Condition: Read the complete guide in both delivered formats and confirm the console and WPF instructions are usable.

- Validated at: 2026-12-02T09:03:37
- Validated by: Olivier Dahan
- Evidence: The owner confirmed step 2 after reviewing the Markdown and dark HTML guides. Markdown SHA-256: 305dc565bb42f98ec6747fa3478bb84f43b7786d449820fcc8146b3eaf4f32ea. HTML SHA-256: 5a301e97da680c242335af81e8a4906730f1d969fb12d271d634090eeac456df.

### Test history

<details>
<summary>Previous definition and evidence</summary>

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01T18:53:25
- Condition: The project owner has read the complete user guide in both delivered forms (Markdown file and dark-mode HTML file) from beginning to end, and confirms that it covers configuration, auxiliary mode handling, check, update proposal, installation, host callbacks and error reporting, with correct code examples for both the CLI application and the WPF application, consistent with `SAW-Bootstrap-Readme.md`, the integration examples and `REQ-003-009`; a validation without a full reading of the guide does not satisfy this gate.

</details>
