# GATES — LOT-001

> Before working on this lot, read the repository root README.md.

The gates below are defined before any `Planned` transition. Any change after `In-progress` requires a `Ledger` decision (SAW §6).

## G-001-001 — Conform GitHub call

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The library issues exactly `GET /repos/{owner}/{repository}/releases/latest` on `api.github.com`, over HTTPS, with `User-Agent` and a fixed API version, and the 15-second timeout applies to metadata; only the required metadata (tag, stable flags, release URL, asset name, asset URL, size, digest) is consumed.
- Method: `dotnet test` tests with a simulated HTTP handler (real GitHub JSON responses), asserting method, path, headers, timeout parameter and the deserialized model; one case simulates a timeout.

## G-001-002 — Release stability and asset identification

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: A `draft` or `prerelease` release never yields `UpdateAvailable`; the `AssetName` asset must match exactly, exactly once, and be available, otherwise no proposal is made; the `latest` endpoint is used as-is with no history call.
- Method: Unit tests on simulated responses: stable release, draft, prerelease, missing asset, near-miss name, several candidates, plus an HTTP call count assertion (one call per check).

## G-001-003 — Version comparison

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: Comparison uses `System.Version` and honors every rule of specification 4.1 (strict superiority, three or four components, missing fourth counting as zero, stripping of `v`/`V` and `+` build metadata, refusal of prereleases, non-numeric tags and invalid formats).
- Method: Table-driven tests: `v1.4.2` > `1.3.8`, equal, older, `1.4.2` == `1.4.2.0`, `1.4.2+meta`, `1.5.0-beta.1` refused, `latest` refused, version supplied through `CurrentVersion` used instead of the assembly.

## G-001-004 — Frequency and last attempt state

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: `CheckInterval` produces the behavior of specification 4.2 (zero = every launch, 7-day default, positive values accepted, negative values invalid with a diagnostic); the UTC date is recorded at attempt time, success or failure, in a file identified by repository + asset + EXE path; missing, invalid or future date = unset; `force: true` bypasses the interval; a persistence error never blocks.
- Method: Tests using a temporary directory for the local state, clock controlled by the test (before/after due date), covering absent, corrupted and future state; a persistence failure test (read-only file) asserting that `CheckAsync` still returns its result with no propagated exception.

## G-001-005 — Results and diagnostics

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: `CheckAsync` distinguishes `NotDue`, `UpToDate`, `UpdateAvailable`, `Failed`; `UpdateAvailable` carries the candidate (current version, remote version, release URL) reusable as-is; `Failed` carries an actionable diagnostic; an invalid configuration (missing `Owner`, `Repository`, `AssetName`) and an invalid local version produce an explicit diagnostic.
- Method: Unit tests per case against the `GitHubUpdater` facade; a regression test asserting that the library assembly version is never used.

## G-001-006 — Auxiliary mode handling

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: `TryHandleUpdateMode(args, options)` returns `true` for the reserved argument `--od-update-apply` and the process stops without starting the application; it returns `false` for any other arguments and does not interfere with normal startup.
- Method: Unit tests on argument recognition plus an executable test run: exit with the expected code, no UI output, bounded duration.

## G-001-007 — Handoff by copying a single-file EXE

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The copy of the current EXE placed in a separate working folder and launched with the reserved argument runs the library code without starting the UI or business logic, then exits cleanly with no orphan process left behind.
- Method: End-to-end script run by `dotnet publish` (self-contained single-file Windows x64) then launching the copy with assertions on exit code, absence of a window, and absence of a lingering process.

## G-001-008 — Real call to the GitHub API

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms that the demo application actually detects an update from a real public GitHub repository (stable release and expected asset) without blocking host startup.

## G-001-009 — Handoff validated on a real single-file WPF EXE

- Type: HUMAN
- Status: TO TEST
- Defined at: 2026-12-01
- Condition: The project owner confirms, on a real self-contained single-file WPF EXE under Windows x64, that the auxiliary copy with the reserved argument starts neither the UI nor the activation of a first instance, as required by specification 6.2 to validate this handoff before freezing the LOT-002 implementation.
