# GATES — LOT-002

> Before working on this lot, read the repository root README.md.

The gates below are defined before any `Planned` transition. Any change after `In-progress` requires a `Ledger` decision (SAW §6).

## G-002-001 — Download and integrity checks

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The download streams into a distinct working file, respects the 1 GiB size limit and the 30-minute timeout, reports progress through `IProgress<T>`, refuses URLs and redirects outside the authorized GitHub/CDN HTTPS hosts, and verifies size plus SHA-256 after download, forbidding installation on a missing or incorrect digest.
- Method: `dotnet test` tests with a local HTTP test server: happy path, truncation, oversized payload, timeout, wrong digest, missing digest, redirect to a forbidden host; assertions on the resulting status and on the fact that no target file was touched.

## G-002-002 — Consent and shutdown consultation

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: `CheckAsync` never downloads a binary; `InstallAsync` reached with `canClose` returning false yields `Cancelled`, leaves the initial EXE unchanged and starts no auxiliary process; cancellation before the auxiliary launch leaves everything intact.
- Method: Unit tests around `InstallAsync` with a delegate spy and a process-launch spy (asserted never called), file hash of the target compared before and after each scenario.

## G-002-003 — Working folder preparation and auxiliary launch

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The working folder is unique, next to the current EXE, on the same volume, and contains the auxiliary copy, the new binary and the required handoff facts (parent PID and start identity, expected size and hash, initial EXE hash, original working directory); the launch uses `ProcessStartInfo` with `ArgumentList` without a shell; a launch failure yields `Failed` with a diagnostic and the host is not asked to quit.
- Method: Tests on a temporary directory asserting folder layout and serialized facts; injected launch failure covering access denied and missing file; assertion on the argument vector actually passed.

## G-002-004 — Auxiliary target validation and replacement under lock

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The auxiliary process derives the target from its own folder and file name only, refuses non-conforming layouts, network paths and unsupported reparse points, acquires the named mutex derived from the target path, revalidates the downloaded file and the initial EXE hash, refuses to replace when the target changed, uses `File.Replace` with a single backup and never deletes the target first.
- Method: Unit/integration tests calling the replacement logic directly with prepared fixtures: normal replacement, tampered download, changed target, missing mutex release (second concurrent instance gives bounded abandonment), network path, junction/reparse point.

## G-002-005 — Bounded wait of the parent

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The auxiliary process waits for the parent identified by PID and start identity with an upper bound of 30 seconds, abandons on identity mismatch without killing any process, and never proceeds to replacement while the parent is alive.
- Method: Tests with synthetic parent processes (alive, exited, mismatched start identity, absent PID) asserting the decision and the elapsed time bound.

## G-002-006 — Cleanup at next startup

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: At startup, only the library's unused temporary files are removed; the running auxiliary copy and the last successful backup are preserved; earlier identified backups are removed only after a new successful replacement; an uncertain state preserves safety files; no user folder outside the library's own scope is scanned.
- Method: Tests with prepared folder layouts (stale working folder, running copy marker, one and several backups, corrupted marker) asserting exactly which files remain.

## G-002-007 — Real N to N+1 update

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms a complete update from a real single-file EXE (Windows x64): current EXE closed, replaced, new version launched, backup present, local name and path preserved (renamed EXE, spaces, Unicode).

## G-002-008 — Main failure scenarios

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms the observed behavior of the main failure scenarios from specification 7 — unavailable network, GitHub quota, full disk, antivirus lock, concurrent instance, host refusing to quit, interrupted replacement, restart failure — each yielding a clean abandonment or an accurate report, no false success, and preservation of the recovery files.

## G-002-009 — Auxiliary mode of a single-instance WPF application

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms that, launched with the reserved argument, a single-instance WPF application neither starts its normal UI nor activates its first instance, and that the library never forces the host to exit.
