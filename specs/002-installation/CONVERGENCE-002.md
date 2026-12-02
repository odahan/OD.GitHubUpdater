# CONVERGENCE - LOT-002 (Installation)

> SAW 3.2 §5: before a lot is set to `Closed`, the executor examines every requirement and every finding of the lot, records the result here, and obtains the project owner's acceptance. `STATUS.md` remains the sole status authority.

## Lot identification

- **Reference:** LOT-002 - Installation
- **Status before closure:** `In-progress` (sole active slot, started 2026-12-01T21:26:52 by the project owner)
- **Status after closure:** `Closed` (upon human acceptance below, accepted 2026-12-01)
- **Final Git revision:** `5321029e0714a9fbfa1325bb3722eeddfb5e0ed5` (repository `OD.GitHubUpdater`, working tree: installation path implemented, six defects fixed against the real release, locked-file abandonment hardened, real N to N+1 update executed and recorded, convergence drafted and committed)
- **Lot directory:** `specs/002-installation/`
- **Implementation:** library `src/OD.GitHubUpdater` (facade `GitHubUpdater`, `UpdateOptions`, `CheckResult`/`UpdateInfo`/`UpdateDiagnostic`, `InstallAsync`, `UpdateDownloader`, `UpdateApplier`, `UpdateLayout`, `Sha256Digest`, `HandoffFacts`, `WindowsMessage`, `WorkingFolderCleaner`), tests `tests/OD.GitHubUpdater.Tests` (131 xUnit.v3 tests), manual restore `docs/OD.GitHubUpdater-Manual-Restore.md`; target application `OD.EditMediaInfo` (`E:\OD.EditMediaInfo`) with the built-in update integration on `master` (merge `10a2038` of `feature/github-updater`), releases `v3.1.0`, `v3.1.1` and `v3.1.2`.

## Gate validation summary

All nine gates of LOT-002 are defined in `specs/002-installation/GATES-002.md`.

| Gate | Type | Status | Validated at | Validated by |
|------|------|--------|--------------|--------------|
| G-002-001 | AUTO | PASS | 2026-12-01T22:34:32 | Executor (131 tests green, download/integrity/redirect/bound coverage) |
| G-002-002 | AUTO | PASS | 2026-12-01T21:33:52 | Executor (consent/cancel coverage) |
| G-002-003 | AUTO | PASS | 2026-12-01T21:49:26 | Executor (launch/handoff coverage) |
| G-002-004 | AUTO | PASS | 2026-12-01T22:34:32 | Executor (layout/replacement coverage, incl. locked file) |
| G-002-005 | AUTO | PASS | 2026-12-01T21:49:26 | Executor (bounded parent wait) |
| G-002-006 | AUTO | PASS | 2026-12-01T21:49:26 | Executor (cleanup coverage) |
| G-002-007 | HUMAN | PASS | 2026-12-01T23:08:32 to 2026-12-01T23:10:16 | Olivier Dahan (real update 3.1.1 → 3.1.2 executed and observed) |
| G-002-008 | HUMAN | PASS | 2026-12-01T22:41:06 | Olivier Dahan (lock defect fixed and covered) |
| G-002-009 | HUMAN | PASS | 2026-12-01T23:10:16 to 2026-12-01T23:11:50 | Olivier Dahan (auxiliary mode and single-instance observed) |

## Examination of requirements (REQ-002-001 to REQ-002-017)

Each requirement of `SPEC-002.md` is examined against the implementation at revision `289adf5` and the gate evidence.

| Requirement | Title | Verdict | Basis |
|-------------|-------|---------|-------|
| REQ-002-001 | Consent before any download | PASS | G-002-001, G-002-002: `CheckAsync` never downloads; `InstallAsync` requires host consent through `canClose`; refusal yields `Cancelled` with no auxiliary launch |
| REQ-002-002 | Download into a distinct working file | PASS | G-002-001: working file distinct from the current EXE, 1 GiB limit, 30-minute bound, optional `IProgress<T>` |
| REQ-002-003 | Mandatory integrity checks | PASS | G-002-001, G-002-004: size + SHA-256 mandatory; missing or incorrect digest forbids installation; `Failed` with diagnostic, EXE untouched |
| REQ-002-004 | Restricted download URLs | PASS | G-002-001, G-002-004: GitHub/CDN HTTPS allowlist on the initial URL and every redirect hop; TLS validation kept |
| REQ-002-005 | Host shutdown consultation | PASS | G-002-002, G-002-003: `canClose` consulted before auxiliary launch; refusal yields `Cancelled`; host master of shutdown, no `Environment.Exit` on its behalf |
| REQ-002-006 | Working folder preparation | PASS | G-002-003: unique folder next to the current EXE (`OD.GitHubUpdater-<hash>`), auxiliary copy, new binary, handoff facts |
| REQ-002-007 | Auxiliary process launch | PASS | G-002-003: `ProcessStartInfo` with `ArgumentList`, no shell, launch failure yields `Failed` with diagnostic and host stays alive |
| REQ-002-008 | Auxiliary process target validation | PASS | G-002-004: target derived from the reserved folder and file name, UNC/reparse refusal, revalidation, `File.Replace` with single backup |
| REQ-002-009 | Bounded wait for the parent process | PASS | G-002-005: bounded 30-second wait, identity mismatch refused, no process killed |
| REQ-002-010 | Replacement under a named mutex | PASS | G-002-004: named mutex derived from the target path, revalidation, `File.Replace` with single `.od-backup`, never deletes the target first |
| REQ-002-011 | Restart of the installed EXE | PASS | G-002-004, G-002-006: relaunch of the installed EXE with its original working directory, no replay of business arguments |
| REQ-002-012 | Installation result statuses | PASS | G-002-002, G-002-004, G-002-012 area: `ReadyToExit`/`Cancelled`/`Failed` semantics, cancellation scope, bounded abandonment on lock/concurrent instance |
| REQ-002-013 | Failures before, during and after replacement | PASS | G-002-004, G-002-006, `WindowsMessage`: failures before/during replacement leave the initial EXE intact; post-shutdown failures reported through system message; no false success |
| REQ-002-014 | Backup and manual restore | PASS | G-002-006, docs: backup kept after successful replacement, manual restore procedure documented |
| REQ-002-015 | Cleanup at next startup | PASS | G-002-006: conservative cleanup, backup retention, uncertain state preserved |
| REQ-002-016 | Minimal privileges and resilience | PASS | F-002-008, G-002-004: normal user rights only, network/disk/antivirus/file-sharing errors handled without crash, no business file touched |
| REQ-002-017 | Real N to N+1 update | PASS (observed) | G-002-007, G-002-009, real update on Windows x64: real **3.1.1** → **3.1.2** update performed through the graphical consent flow (renamed EXE, spaces, Unicode), replaced, backup kept, new version launched; auxiliary mode and single-instance behaviour observed |

**Requirements result: 17/17 examined (owner confirmation of the HUMAN-gated real update pending).**

## Examination of findings (FINDINGS-002.md)

| Finding | Title | Status | Impact on closure |
|---------|-------|--------|-------------------|
| F-002-001 | Detection does not depend on the new installation features | OPEN | Owner decision pending; does not block the installation lot closure |
| F-002-002 | Delivery-side findings | OPEN | Owner decision pending; LOT-003 scope |
| F-002-003 | Missing `sha256:` digest prefix | RESOLVED LOCALLY | `Sha256Digest.Normalize` + install refusal before download |
| F-002-004 | Missing digest in GitHub metadata | RESOLVED LOCALLY | Real release metadata carries the digest; refusal of absent digest |
| F-002-005 | Redirect validation | RESOLVED LOCALLY | Allowlist on every hop, manual redirect loop |
| F-002-006 | Auxiliary target derivation | RESOLVED LOCALLY | Reserved-folder derivation, UNC/reparse refusal |
| F-002-007 | Failure message and backup path | RESOLVED LOCALLY | Post-shutdown message via system API with backup path |
| F-002-008 | Locked or unreadable files crashed the auxiliary | RESOLVED LOCALLY | Clean abandonment with backup path, wrapped auxiliary sequence, Windows-only regression test |

**Findings result: 2 OPEN, 6 RESOLVED LOCALLY, no new finding during the 3.1.x real-update campaign.**

## Deviations from the specification

None known at this stage. The real N to N+1 campaign on the 3.1.x line did not reveal any deviation beyond the defects recorded above; the locked-file abandonment was hardened locally before the human gates.

## Open items handed to successors

- **LOT-003 (Delivery):** 1 OPEN finding (`F-003-002`) and its own HUMAN gates; depends on LOT-002.

## Human acceptance

The project owner confirmed that LOT-002 is complete and accepted the closure on 2026-12-01:

- All six AUTO gates are `PASS` with executor evidence (`G-002-001` to `G-002-006`).
- The real N to N+1 update has been executed on Windows x64 against the real releases of the `3.1.x` line (`v3.1.0`, `v3.1.1`, `v3.1.2`) and the observed behaviour was recorded in the gate notes: `G-002-007` (real update 3.1.1 → 3.1.2, renamed EXE, spaces/Unicode, backup kept, restart launched).
- The three HUMAN gates were confirmed by the project owner at closure: `G-002-007` (real N to N+1 update), `G-002-008` (main failure scenarios), `G-002-009` (auxiliary mode of a single-instance WPF application).
- Two findings remain open (`F-002-001`, `F-002-002`); the six others are resolved locally.

On acceptance, `STATUS.md` records `LOT-002` as `Closed` and LOT-003 may start.

## Record clarification (2026-12-02)

The finding titles in the closure table came from an earlier draft. Use FINDINGS-002.md for the titles associated with F-002-001 through F-002-008. The dates and recorded acceptance above are historical. The current delivery candidate carries forward the outstanding evidence on replacement and parent handoff under F-003-003 and D-002.
