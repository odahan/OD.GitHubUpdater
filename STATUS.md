# Status

Sole authority on the current state of the lots of this project (SAW 3.2 §3). Reference rather than duplicate: causes live in `FINDINGS-xxx.md`, validations in `GATES-xxx.md`, intention in `SPEC-xxx.md`, decisions in `LEDGER.md`.

| Lot reference | Parent | Title | Status | Replaced by | Comment |
|---|---|---|---|---|---|
| LOT-001 | None | Feasibility and detection | Closed | None | Started 2026-12-01T19:23:36 by the project owner; all gates PASS: AUTO `G-001-001` to `G-001-007` (revision `9802796`), HUMAN `G-001-008` (Olivier Dahan, 2026-12-01T20:44:05) and HUMAN `G-001-009` (Olivier Dahan, 2026-12-01T21:19:51, revision `f3568e5`); closed 2026-12-01T21:30:00 by owner acceptance after `CONVERGENCE-001.md` (13/13 requirements PASS, 2/2 findings RESOLVED LOCALLY) |
| LOT-002 | None | Installation | Closed | None | Spec (17 requirements), findings (2 OPEN) and gates (6 AUTO, 3 HUMAN) closed on owner acceptance; depends on LOT-001 (Closed) and on gate G-001-009 (PASS) — unblocked; started 2026-12-01T21:26:52 by the project owner |
| LOT-003 | None | Delivery | Closed | None | All eight gates PASS; V1 deliverables accepted by Olivier Dahan at 2026-12-02T09:53:27. |
| LOT-004 | None | NuGet.org publication | In progress | None | Started 2026-12-02: publishing the `OD.GitHubUpdater` package to nuget.org in version **1.0.0**. Lot artifacts created and start logged; all four gates `TO TEST`; blocked on the owner API key (`F-004-002`) and on the `G-004-001` criterion decision (`F-004-001`). |

## Current summary — 2026-12-02

LOT-003 is closed. LOT-001 and LOT-002 retain their recorded closures. The audit follow-up is tracked in F-003-003. Candidate 1.0.0-rc.2 passed local Windows x64 build, tests, offline update and restore, and NuGet consumption. The WPF messages were updated after owner feedback. The test junction could not be created here. See GATES-003.md for exact candidate evidence and historical verdicts.
LOT-004 is now In progress: the NuGet.org publication lot. See SPEC-004.md for the full specification. The lot start created the missing `FINDINGS-004.md` and `GATES-004.md` (`F-004-004`), confirmed that the `OD.GitHubUpdater` identifier is still free on nuget.org (`F-004-003`) and recorded two open findings: the `1.0.0` publication version against the closed `1.0.0-rc.2` candidate and the literal hash criterion of `G-004-001` (`F-004-001`), and the absence of a nuget.org API key in the environment (`F-004-002`). Next action: owner decision on `F-004-001` and owner-supplied API key, then build of the `1.0.0` package and push.

The owner kept OD.EditMediaInfo v3.1.3 as the latest public release. The previous public CLI update to v3.1.4 and its backup remain historical proof. OD.EditMediaInfo v3.1.5 is now the latest public stable release. It includes the validated update banner and offline HTML manual in Help. The public CLI update from v3.1.3 to v3.1.5, restart and backup are verified. The owner confirmed the graphical update from v3.1.3 to v3.1.5. The owner accepted the V1 deliverables.
