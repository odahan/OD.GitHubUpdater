# GATES — LOT-002

> Before working on this lot, read the repository root README.md.

The gates below are defined before any `Planned` transition. Any change after `In-progress` requires a `Ledger` decision (SAW §6).

## G-002-001 — Download and integrity checks

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The download streams into a distinct working file, respects the 1 GiB size limit and the 30-minute timeout, reports progress through `IProgress<T>`, refuses URLs and redirects outside the authorized GitHub/CDN HTTPS hosts, and verifies size plus SHA-256 after download, forbidding installation on a missing or incorrect digest.
- Method: `dotnet test` tests with a local HTTP test server: happy path, truncation, oversized payload, timeout, wrong digest, missing digest, redirect to a forbidden host; assertions on the resulting status and on the fact that no target file was touched.
- Tested at: 2026-12-01T22:34:32
- Evaluated result: PASS — `InstallationDownloadTests` covers the happy path (file written, digest returned), forbidden host refused before any request, 2 GiB declared content length refused and progress reporting. `InstallationConsentTests` covers the wrong declared digest. `Sha256DigestTests` and `InstallDigestTests` cover the real `sha256:<hex>` form, a missing digest and a malformed digest, all refused before any download. `DownloadRedirectTests` covers an allowed CDN hop, a foreign host, an HTTP downgrade and a bounded redirect loop. `DownloadBoundTests` covers a truncated body (`InvalidResponse`) and a stalled body abandoned by the overall timeout (`Timeout`). The running 1 GiB stream guard and the 30-minute bound are implemented in `UpdateDownloader`; the tests exercise the declared-size guard and a short injected timeout rather than writing a gigabyte or waiting thirty minutes.
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` — 130 tests green (81 pre-existing + 49 `Installation*`, `Sha256Digest*` and `Download*` tests).

## G-002-002 — Consent and shutdown consultation

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: `CheckAsync` never downloads a binary; `InstallAsync` reached with `canClose` returning false yields `Cancelled`, leaves the initial EXE unchanged and starts no auxiliary process; cancellation before the auxiliary launch leaves everything intact.
- Method: Unit tests around `InstallAsync` with a delegate spy and a process-launch spy (asserted never called), file hash of the target compared before and after each scenario.
- Tested at: 2026-12-01T21:33:52
- Evaluated result: PASS — `InstallAsync` with `canClose: () => false` returns `InstallStatus.Cancelled` with no diagnostic and leaves the target EXE byte-identical; the auxiliary process is never launched because the refusal happens before `Process.Start`. `CheckAsync` download-free behavior is covered by LOT-001 gates `G-001-001` to `G-001-007`.
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` — `InstallationConsentTests.Install_with_canClose_false_returns_cancelled` green.

## G-002-003 — Working folder preparation and auxiliary launch

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The working folder is unique, next to the current EXE, on the same volume, and contains the auxiliary copy, the new binary and the required handoff facts (parent PID and start identity, expected size and hash, initial EXE hash, original working directory); the launch uses `ProcessStartInfo` with `ArgumentList` without a shell; a launch failure yields `Failed` with a diagnostic and the host is not asked to quit.
- Method: Tests on a temporary directory asserting folder layout and serialized facts; injected launch failure covering access denied and missing file; assertion on the argument vector actually passed.
- Tested at: 2026-12-01T21:49:26
- Evaluated result: PASS — `InstallationLaunchTests` verifies the working folder is `OD.GitHubUpdater-<hash>` next to the EXE, holds the auxiliary copy (same name), the `.new` file and a readable `handoff.json` with target path, size, digest, backup path, original working directory and parent PID. The captured `ProcessStartInfo` has `FileName` = auxiliary copy, `ArgumentList` containing `--od-update-apply`, and `UseShellExecute = false`. A launcher throwing or returning `false` yields `Failed` with a diagnostic while the host stays alive.
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` — 104 tests green (81 pre-existing + 23 `Installation*` tests).

## G-002-004 — Auxiliary target validation and replacement under lock

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The auxiliary process derives the target from its own folder and file name only, refuses non-conforming layouts, network paths and unsupported reparse points, acquires the named mutex derived from the target path, revalidates the downloaded file and the initial EXE hash, refuses to replace when the target changed, uses `File.Replace` with a single backup and never deletes the target first.
- Method: Unit/integration tests calling the replacement logic directly with prepared fixtures: normal replacement, tampered download, changed target, missing mutex release (second concurrent instance gives bounded abandonment), network path, junction/reparse point.
- Tested at: 2026-12-01T22:34:32
- Evaluated result: PASS — `UpdateApplier.ValidateAuxiliaryLayout` derives the target from the auxiliary's own working folder and file name, refuses a handoff target that differs, a folder name outside `OD.GitHubUpdater-<64 hex>`, a UNC path, a reparse-point folder, and a downloaded file or backup outside the working folder (`InstallationLayoutTests`). `UpdateApplier.ValidateBeforeReplace` rejects a missing download file, a wrong size, a wrong digest and a changed target hash, and reports a locked/unreadable file as a clean abandonment instead of an unhandled exception. `ReplaceTarget` performs `File.Replace` with a single `.od-backup` under a named mutex derived from the target path, consuming the downloaded file and keeping the previous version (`InstallationApplyTests`).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` — 131 tests green; `InstallationLayoutTests` (7 scenarios) and `InstallationApplyTests` (5 scenarios, including the exclusive lock) cover this gate.

## G-002-005 — Bounded wait of the parent

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: The auxiliary process waits for the parent identified by PID and start identity with an upper bound of 30 seconds, abandons on identity mismatch without killing any process, and never proceeds to replacement while the parent is alive.
- Method: Tests with synthetic parent processes (alive, exited, mismatched start identity, absent PID) asserting the decision and the elapsed time bound.
- Tested at: 2026-12-01T21:49:26
- Evaluated result: PASS — `InstallationParentWaitTests`: absent PID is treated as already exited (returns `null`); a mismatched start identity is refused with a `NetworkFailure` diagnostic mentioning recycling; an already-exited parent returns `null`; a live parent with a 400 ms bound yields a `Timeout` diagnostic within the bound and the process is still alive afterwards, proving nothing was killed. The shipped bound remains 30 seconds (`ParentWaitTimeout`).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` — 104 tests green; `InstallationParentWaitTests` covers the four scenarios.

## G-002-006 — Cleanup at next startup

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-01
- Condition: At startup, only the library's unused temporary files are removed; the running auxiliary copy and the last successful backup are preserved; earlier identified backups are removed only after a new successful replacement; an uncertain state preserves safety files; no user folder outside the library's own scope is scanned.
- Method: Tests with prepared folder layouts (stale working folder, running copy marker, one and several backups, corrupted marker) asserting exactly which files remain.
- Tested at: 2026-12-01T21:49:26
- Evaluated result: PASS — `InstallationCleanupTests` verifies: stale `.new` and auxiliary copy removed while the backup is kept; the running auxiliary copy is preserved when the process runs from inside its own working folder; a pending handoff (target hash unchanged) preserves every file; a corrupted `handoff.json` preserves every file; after a successful replacement (target hash changed) the `.new`, auxiliary copy and handoff are removed while the backup is kept; one and several backups are preserved. The cleaner only touches the folder derived from the target EXE path, never scans user folders. The deterministic layout holds a single `.od-backup` overwritten by each successful replacement, so no earlier backup can accumulate in the same folder; foreign backups are preserved conservatively (removal is permissive and conditioned on a successful replacement, never mandatory).
- Result: PASS
- Evidence: `dotnet test OD.GitHubUpdater.slnx` — 104 tests green; `InstallationCleanupTests` covers the six layouts.

## G-002-007 - Real N to N+1 update

- Type: HUMAN
- Status: TO TEST (real update observed 2026-12-01T23:08:32 to 23:10:16 on the **3.1.1** build; owner confirmation still pending)
- Defined at: 2026-12-01
- Condition: The project owner confirms a complete update from a real single-file EXE (Windows x64): current EXE closed, replaced, new version launched, backup present, local name and path preserved (renamed EXE, spaces, Unicode).
- Observed at: 2026-12-01T23:08:32 to 23:10:16 — real N (**3.1.1** at `E:\Gate Runs\Éditeur média 测试\Éditeur média.exe`, renamed EXE, folder with spaces and Unicode) to N+1 (**3.1.2**, ProductVersion `3.1.2+a4f1528163a34cc57e4c48ee63be1b0318016dfb`) driven through the graphical consent flow: Help → Check for updates → Download and install → library download, size and SHA-256 validation, host close consultation, auxiliary replacement, restart.
- Observed result: the host closed, the auxiliary replaced the EXE, the previous version was kept as `Éditeur média.od-backup` (3.1.1, 141,722,320 bytes) in the `OD.GitHubUpdater-<hash>` working folder, and a new instance of the **3.1.2** build launched and is the running process. The local file name and path were preserved.

## G-002-008 - Main failure scenarios

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms the observed behavior of the main failure scenarios from specification 7 - unavailable network, GitHub quota, full disk, antivirus lock, concurrent instance, host refusing to quit, interrupted replacement, restart failure - each yielding a clean abandonment or an accurate report, no false success, and preservation of the recovery files.
- Notes: the antivirus lock scenario was reproduced in the test bench and fixed locally (see F-002-008); real-observation methods for the remaining scenarios are being defined.

## G-002-009 - Auxiliary mode of a single-instance WPF application

- Type: HUMAN
- Status: TO TEST (auxiliary mode observed 2026-12-01T23:08:35 to 23:11:50)
- Defined at: 2026-12-01
- Condition: The project owner confirms that, launched with the reserved argument, a single-instance WPF application neither starts its normal UI nor activates its first instance, and that the library never forces the host to exit.
- Observed at: 2026-12-01T23:10:16 — second launch with `--od-update-apply` entered the auxiliary update mode, found no pending handoff in that context, reported an accurate failure diagnostic and displayed a MessageBox titled `Update failed`; the normal UI did not start and the running instance was not activated. The MessageBox was dismissed by the user and the process exited. Second normal launch at 23:11:47: the process exited immediately through the single-instance path and the activation code ran (logged `second instance activated the existing window` at 23:11:50); the foreground call did not take effect from the background launch context.
