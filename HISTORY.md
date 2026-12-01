# History

Chronological log of the significant acts of this document project (SAW 3.2 §4). Simple dated table format: no `EVT` identifiers are used. Entries are added, never rewritten. This file is not an exhaustive development log and does not replace `LEDGER.md`, `STATUS.md` or the lot artifacts.

| Date | Actor | Operation | References | Summary |
|---|---|---|---|---|
| 2026-12-01T18:20:00 | AI agent (executor) | Lot drafts created | LOT-001, LOT-002, LOT-003 | `SPEC`, `FINDINGS` and `GATES` written under `specs/` from specification v0.2 §8 (three lots: feasibility and detection, installation, delivery); identifiers assigned and gates defined before any `Planned` transition |
| 2026-12-01T18:25:00 | AI agent (executor) | Documents corrected | LOT-001, LOT-002, LOT-003 | Lot drafts rewritten from French to US English following the repository instruction file `AGENTS.md`; folder names normalized (`001-feasibility-detection`, `002-installation`, `003-delivery`) |
| 2026-12-01T18:35:00 | AI agent (executor) | Version control initialized | — | `git init` on branch `master`, `.gitignore` for .NET added, initial commit `b6872f0` capturing the specification, the SAW 3.2 executable, `AGENTS.md` and the lot drafts |
| 2026-12-01T18:40:26 | AI agent (executor) | Global artifacts created and lots planned | R-001 to R-008, LOT-001, LOT-002, LOT-003 | Bootstrap artifacts `README.md`, `PROJECT.md`, `RULES.md`, `STATUS.md`, `LEDGER.md`, `HISTORY.md` created per SAW 3.2 §3 and §4; eight initial active rules recorded; the three lots registered `Planned` in `STATUS.md` (state change written last); `LEDGER.md` still empty, no human decision consumed |
| 2026-12-01T18:45:34 | AI agent (executor) | Decision recorded, rule added, finding promoted | D-001, R-009, F-003-002, LOT-003 | Human decision of Olivier Dahan: test framework is xUnit.v3 (`D-001`, decided first in `LEDGER.md`); rule `R-009` added to `RULES.md` as development-only dependency; finding `F-003-002` moved to `PROMOTED TO RULE`; `STATUS.md` remaining work updated (five OPEN findings), then this entry |
