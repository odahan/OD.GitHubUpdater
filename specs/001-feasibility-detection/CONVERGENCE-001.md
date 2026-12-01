# CONVERGENCE — LOT-001 (Feasibility and detection)

> SAW 3.2 §5: before a lot is set to `Closed`, the executor examines every requirement and every finding of the lot, records the result here, and obtains the project owner's acceptance. `STATUS.md` remains the sole status authority.

## Lot identification

- **Reference:** LOT-001 — Feasibility and detection
- **Status before closure:** `In-progress` (sole active slot)
- **Status after closure:** `Closed` (upon human acceptance below)
- **Final Git revision:** `f3568e5` (WPF foreground fix committed on `c792137`)
- **Lot directory:** `specs/001-feasibility-detection/`
- **Implementation:** `src/OD.GitHubUpdater` (library), `tests/OD.GitHubUpdater.Tests` (81 xUnit.v3 tests), demo hosts `samples/OD.GitHubUpdater.DemoHost` and `samples/OD.GitHubUpdater.WpfDemo`, e2e script `tests/e2e/Invoke-HandoffDemo.ps1`

## Gate validation summary

All nine gates of LOT-001 are `PASS` in `specs/001-feasibility-detection/GATES-001.md`:

| Gate | Type | Status | Validated at | Validated by |
|------|------|--------|--------------|--------------|
| G-001-001 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (81/81 tests) |
| G-001-002 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (81/81 tests) |
| G-001-003 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (81/81 tests) |
| G-001-004 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (81/81 tests) |
| G-001-005 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (81/81 tests) |
| G-001-006 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (81/81 tests + e2e) |
| G-001-007 | AUTO | PASS | 2026-12-01T20:04:36 | Executor (e2e 14/14) |
| G-001-008 | HUMAN | PASS | 2026-12-01T20:44:05 | Olivier Dahan (real GitHub detection) |
| G-001-009 | HUMAN | PASS | 2026-12-01T21:19:51 | Olivier Dahan (real single-file WPF handoff) |

## Examination of requirements (REQ-001-001 to REQ-001-013)

Each requirement of `SPEC-001.md` is verified against the implementation at revision `f3568e5` and the gate evidence.

| Requirement | Title | Verdict | Basis |
|-------------|-------|---------|-------|
| REQ-001-001 | GitHub API call | PASS | G-001-001: exact `GET /repos/{owner}/{repository}/releases/latest`, HTTPS, `User-Agent`, fixed `X-GitHub-Api-Version`, 15 s timeout; `force` changes nothing |
| REQ-001-002 | Stable release only | PASS | G-001-002: draft/prerelease → `UpToDate`, never `UpdateAvailable` |
| REQ-001-003 | Version comparison | PASS | G-001-003: `System.Version`, `v`/`V` stripping, `+` metadata stripping, missing 4th component = 0, strict superiority, prerelease/invalid refused, `CurrentVersion` supported |
| REQ-001-004 | Unambiguous asset identification | PASS | G-001-002: exact name match, must exist uniquely and be available; extracts name, URL, size, digest; never infers from first EXE |
| REQ-001-005 | `latest` endpoint used as-is | PASS | G-001-002: single call, no history search; non-qualifying latest → no proposal |
| REQ-001-006 | Checking frequency | PASS | G-001-004: `CheckInterval` (`TimeSpan.Zero` = every launch, 7-day default, positive accepted, negative invalid), UTC date state file under `%LOCALAPPDATA%/OD.GitHubUpdater/`, missing/invalid/future = unset, `force: true` bypasses |
| REQ-001-007 | Non-blocking persistence, no resident service | PASS | G-001-004: persistence error never blocks `CheckAsync`; no cache, timer, service or backoff in this lot |
| REQ-001-008 | Check result | PASS | G-001-005: `CheckStatus` (`NotDue`/`UpToDate`/`UpdateAvailable`/`Failed`), `UpdateInfo` carries current/remote/release URL, `Failed` carries explicit diagnostic |
| REQ-001-009 | Configuration and local version validation | PASS | G-001-005: `Owner`/`Repository`/`AssetName` required, invalid → explicit diagnostic; entry assembly version used by default, library version never used |
| REQ-001-010 | Path of the current EXE | PASS | G-001-006 / F-001-002: `Environment.ProcessPath` exact under spaces, Unicode and renaming; state file identified by repo + asset + EXE path |
| REQ-001-011 | Asynchronous, cancellable API | PASS | G-001-001 / G-001-005: `CheckAsync(CancellationToken)`, public surface per specification 5.2 |
| REQ-001-012 | Auxiliary mode handling | PASS | G-001-006: `TryHandleUpdateMode` recognizes `--od-update-apply`, returns `true`, process stops without starting UI or activating first instance; no-start guarantee verified at 365 ms, exit 0 |
| REQ-001-013 | Handoff demonstration | PASS | G-001-007 / G-001-009: copy of self-contained single-file EXE in a separate folder, launched with `--od-update-apply`, runs library code without UI/business logic, exits cleanly; verified on WPF single-file EXE (1st launch → window, 2nd launch → activation to foreground, 3rd launch auxiliary → no UI, no activation, exit 0) |

**Requirements result: 13/13 PASS.**

## Examination of findings (FINDINGS-001.md)

| Finding | Title | Status | Impact on closure |
|---------|-------|--------|-------------------|
| F-001-001 | Availability of the SHA-256 in the asset metadata | RESOLVED LOCALLY | Digest is populated on current real releases (`sha256:…` on both assets of `v3.0.2`); detection extracts `AssetDigest` as it stands (may be `null`) and still proposes the candidate; installation must refuse an absent digest — that is LOT-002's responsibility (specification 6.3, rule `R-005`). No deviation from any active requirement of LOT-001; no ledger decision necessary. |
| F-001-002 | Behavior of `Environment.ProcessPath` in a .NET 10 single-file EXE | RESOLVED LOCALLY | Returns the exact real local path under spaces, Unicode and renaming; identity used for last-attempt state and auxiliary copy naming is sound. No adjustment required in LOT-002; finding stays local. |

**Findings result: 2/2 RESOLVED LOCALLY, no open finding.**

## Deviations from the specification

None. All 13 requirements are satisfied as written; no requirement was relaxed, no gate meaning was modified, no ledger decision was consumed during LOT-001 execution.

## Open items handed to successors

- **LOT-002 (Installation):** 2 OPEN findings (`F-002-001`, `F-002-002`), depends on LOT-001 (closed here) and on G-001-009 (PASS) — unblocked, ready to start.
- **LOT-003 (Delivery):** 1 OPEN finding (`F-003-002`), depends on LOT-001 and LOT-002.

## Human acceptance

The project owner is asked to confirm that LOT-001 is complete and may be set to `Closed`:

- All nine gates are `PASS` (7 AUTO + 2 HUMAN validated by the owner).
- All 13 requirements are verified PASS.
- Both findings are `RESOLVED LOCALLY` with real evidence.
- No deviation, no open finding, no blockage.

On owner acceptance, `STATUS.md` will record `LOT-001 → Closed` and LOT-002 may start.
