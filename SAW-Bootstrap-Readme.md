# S.A.W. project protocol

## Purpose of this file

This file is the universal entry point of the project protocol. It allows finding every applicable rule without conversation memory or unwritten local convention. It contains no product definition, no detailed technical rule, no lot status and no decision history: follow the pointers below.

## Protocol reference

- Applied method: **S.A.W. 3.2** (SDD Another Way), executable specification revision `3.2.0-2026-09-27`.
- This project follows the method described in the executable file copied to the repository root: [SAW-3.2-SPECIFICATION-EXEC.md](./SAW-3.2-SPECIFICATION-EXEC.md).
- Product specification: [docs/OD.GitHubUpdater-Specification-v0.2.md](./docs/OD.GitHubUpdater-Specification-v0.2.md) (revision 0.2, target V1.0).
- Language of documents, code and commits: US English (rule `R-003` in [RULES.md](./RULES.md)).

## Mandatory bootstrap

Read in this order before any work on a lot:

1. `SAW-Bootstrap-Readme.md`
2. `PROJECT.md`
3. `RULES.md`
4. All active decisions of `LEDGER.md`, then explicitly referenced obsolete decisions
5. `STATUS.md`
6. The `SPEC-xxx.md` of the lot
7. The `FINDINGS-xxx.md` of the lot
8. The `GATES-xxx.md` of the lot
9. The `CONVERGENCE-xxx.md` of the lot, when present

`HISTORY.md` is not part of the usual bootstrap; consult it when the chronology helps resumption, reconciliation or audit.

Locations:

- Global artifacts: repository root (`SAW-Bootstrap-Readme.md`, `PROJECT.md`, `RULES.md`, `STATUS.md`, `LEDGER.md`, `HISTORY.md`).
- Lots: `specs/<number>-<short-name>/` containing `SPEC-<lot>.md`, `FINDINGS-<lot>.md`, `GATES-<lot>.md`, and `CONVERGENCE-<lot>.md` once closure is prepared.
- Product specification and reference documents: `docs/`.
- Normative method reference: [SAW-3.2-SPECIFICATION-EXEC.md](./SAW-3.2-SPECIFICATION-EXEC.md) at the repository root.

`HISTORY.md` exists in this project and uses a simple dated table (Date, Actor, Operation, References, Summary) without `EVT` identifiers.

## Starting a lot

1. Confirm in `STATUS.md` that the slot is free: at most one lot among `In-progress`, `Blocked` and `Ready-to-close` in this project.
2. Confirm the lot is `Planned`: identifier assigned, spec sufficiently defined, gates defined (gates are defined before `Planned`).
3. The human decides the start. Record `Planned → In-progress` in `STATUS.md`, then log the transition in `HISTORY.md`.
4. For a sub-lot: set the parent `Stand-by` first, then the sub-lot as the sole `In-progress`; after the sub-lot closes, the return of the parent is manual.

## Working on a lot

- Work on one lot at a time; the active slot is unique in this project.
- Record new knowledge in `FINDINGS-xxx.md` with `Status` and `Destinations`; never turn a finding into a rule or a decision without the human decision and the `LEDGER.md` entry.
- After `In-progress`, a change of meaning in `SPEC` or `GATES` requires a `LEDGER.md` decision: keep the replaced text visible with `[OBSOLETE YYYY-MM-DD]`, `Replaced by:` / `Replaces:` and the decision identifier; never reuse a withdrawn identifier.
- Typographic corrections without change of meaning may be made directly.
- Significant operations (lot creation and transitions, requirement/rule/gate evolution, decision, finding, validation, convergence, resumption) are appended to `HISTORY.md`.
- Before any interruption or transmission, the artifacts state the available result and its location, the known remaining work, the blockages and their release conditions, and the next action; `STATUS.md` gives the current summary.

## Validating a lot

- Gates live in `GATES-xxx.md` and carry `Type` (`AUTO`, `LLM`, `HUMAN`), `Status`, `Defined at` and `Condition`.
- Verdicts are `TO TEST`, `PASS`, `FAIL`, `N/A`. Every business validation is `HUMAN`; an LLM or an automation never declares a human gate satisfied.
- `N/A` requires a human decision recorded in `LEDGER.md`, stating the reason and the conditions of non-applicability.
- Evaluate each gate on an identified result (document version, named delivery, retained copy or VCS revision). Before any reset or re-evaluation, preserve the previous verdict, its date, the evaluated result identification and the available evidence in a `### Test history` section.
- An active gate at `TO TEST` or `FAIL` prohibits closure; after any change that could affect an established result, examine the impact and return the affected gates to `TO TEST`.

## Closing a lot

Manual procedure (SAW 3.2 §7, in this logical order):

1. Bootstrap and resolution of blocking inconsistencies.
2. Identify the presented result, the active gates and any withdrawal/replacement.
3. Verify `AUTO`, `LLM` and `HUMAN` results, including `N/A` conditions; redo the necessary validations; refuse if an active gate is `FAIL` or `TO TEST`.
4. Examine each active requirement (including obsolete ones and their replacements) and each finding with its destination.
5. Prepare `CONVERGENCE-xxx.md` with `TOTAL` or `PARTIAL`.
6. Obtain the necessary human decisions and record them in `LEDGER.md`, update `RULES.md` with the scope and consequences, create or schedule the decided lots, complete the findings and re-examine the affected validations.
7. Verify no cause of refusal remains, then move to `Ready-to-close` if necessary.
8. Present to the human the identified result, the convergence and the associated decisions, and obtain acceptance.
9. Finalize the convergence and the approved cross-referencing updates, and check their consistency.
10. Set `STATUS.md` to `Closed` **last**.

Closure is refused when an active gate is `TO TEST`/`FAIL`, a human gate has no named and dated human, a gate is `N/A` without an applicable decision, a gate mutation is irregular, a result or its link to evaluated results is not identifiable, an active requirement was not examined, a deviation is neither corrected nor accepted, a finding is `OPEN` or not examined, a mandatory decision is absent, or a relevant inconsistency is unresolved.

## Mutation rules

- Identifiers (`LOT-`, `REQ-`, `F-`, `G-`, `D-`, `R-`) are unique within the project and immutable; a withdrawn, cancelled or obsolete identifier is never reused.
- Anything ceasing to be active stays in place with a title beginning with `[OBSOLETE YYYY-MM-DD]`, plus `Replaced by: <id>` on the old element (normative form) and `Replaces: <id>` on the new one. Obsolete content is retained and never rewritten, except for typographic correction without change of meaning.
- `STATUS.md` is the sole authority on current lot status; no other artifact carries status as authority.
- `LEDGER.md` holds durable decisions only; `HISTORY.md` holds significant operations only; findings stay in `FINDINGS`, validations in `GATES`, intention in `SPEC`.
- Multi-write operation order: required human decision recorded first, prior content preserved before replacement, governed artifacts and references updated, consistency verified, state change written in `STATUS.md` last among content and state, then the `HISTORY.md` entry.
- In case of interruption, compare the writes to the decision and identify what is missing; never resolve an inconsistency by erasing an old validation, decision or closure. Nothing is silently destroyed.

## Human-only decisions

Reserved to the human (automation may prepare them but must request the decision before making it effective):

- Significant modification of `PROJECT.md`.
- Evolution of `RULES.md`.
- Change of meaning of `SPEC`/`GATES` after startup.
- Verdict `HUMAN`, and `N/A`.
- Acceptance of a deviation or of a `PARTIAL` closure.
- Lot created since a finding.
- Closure, cancellation, replacement, abandonment, resumption, reactivation.
- Start of a lot (`Planned → In-progress`).
