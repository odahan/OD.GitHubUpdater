# Status

Sole authority on the current state of the lots of this project (SAW 3.2 §3). Reference rather than duplicate: causes live in `FINDINGS-xxx.md`, validations in `GATES-xxx.md`, intention in `SPEC-xxx.md`, decisions in `LEDGER.md`.

| Lot reference | Parent | Title | Status | Replaced by | Comment |
|---|---|---|---|---|---|
| LOT-001 | None | Feasibility and detection | Closed | None | Started 2026-12-01T19:23:36 by the project owner; all gates PASS: AUTO `G-001-001` to `G-001-007` (revision `9802796`), HUMAN `G-001-008` (Olivier Dahan, 2026-12-01T20:44:05) and HUMAN `G-001-009` (Olivier Dahan, 2026-12-01T21:19:51, revision `f3568e5`); closed 2026-12-01T21:30:00 by owner acceptance after `CONVERGENCE-001.md` (13/13 requirements PASS, 2/2 findings RESOLVED LOCALLY) |
| LOT-002 | None | Installation | Closed | None | Spec (17 requirements), findings (2 OPEN) and gates (6 AUTO, 3 HUMAN) closed on owner acceptance; depends on LOT-001 (Closed) and on gate G-001-009 (PASS) — unblocked; started 2026-12-01T21:26:52 by the project owner |
| LOT-003 | None | Delivery | Closed | None | All eight gates PASS; V1 deliverables accepted by Olivier Dahan at 2026-12-02T09:53:27. |
| LOT-004 | None | NuGet.org publication | Closed | None | `OD.GitHubUpdater` **1.0.0** published on nuget.org at 2026-12-02T12:44:00; all four gates PASS (`G-004-001` on `D-004` content reproducibility, `G-004-002` push and index listing, `G-004-003` metadata, `G-004-004` consumer restore); `CONVERGENCE-004.md` TOTAL (4/4 requirements, 7/7 findings) accepted by Olivier Dahan at 2026-12-02T12:58:04. |
| LOT-005 | None | MIT license expression and 1.0.1 release | In progress | None | Started 2026-12-02 on owner decision: declare the license as the SPDX expression `MIT`, stop packing the `LICENSE` file, publish `1.0.1`. |

## Current summary — 2026-12-02

LOT-003 is closed. LOT-001 and LOT-002 retain their recorded closures. The audit follow-up is tracked in F-003-003. Candidate 1.0.0-rc.2 passed local Windows x64 build, tests, offline update and restore, and NuGet consumption. The WPF messages were updated after owner feedback. The test junction could not be created here. See GATES-003.md for exact candidate evidence and historical verdicts.
LOT-004 is Closed. `OD.GitHubUpdater` **1.0.0** was pushed to nuget.org on 2026-12-02T12:44:00 and is listed by the official feed. All four gates are PASS: reproducibility (`G-004-001`, under `D-004`), publication (`G-004-002`), metadata including the MIT license page (`G-004-003`) and a fresh consumer restore with no production dependency (`G-004-004`). `CONVERGENCE-004.md` records the four requirements PASS, the seven findings closed (`F-004-001` promoted to `D-004`; the others resolved locally, including the nuget.org repository signature `F-004-007`) and a TOTAL convergence accepted by Olivier Dahan at 2026-12-02T12:58:04. The owner keeps the nuget.org API key for a while because the package will be exercised in a real project; any follow-up release opens a new lot, the published `1.0.0` being immutable.
LOT-005 is In progress: the owner decided to declare the license as the SPDX expression `MIT`, stop packing the `LICENSE` file, and publish `1.0.1` now. See `SPEC-005.md`.

The owner kept OD.EditMediaInfo v3.1.3 as the latest public release. The previous public CLI update to v3.1.4 and its backup remain historical proof. OD.EditMediaInfo v3.1.5 is now the latest public stable release. It includes the validated update banner and offline HTML manual in Help. The public CLI update from v3.1.3 to v3.1.5, restart and backup are verified. The owner confirmed the graphical update from v3.1.3 to v3.1.5. The owner accepted the V1 deliverables.
