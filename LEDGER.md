# Ledger

Durable decisions of this project and their reasons (SAW 3.2 §3). This file is not a logbook: significant operations go to [HISTORY.md](./HISTORY.md), findings to `FINDINGS-xxx.md`, lot status to [STATUS.md](./STATUS.md).

## D-001 — Test framework: xUnit.v3

- Date: 2026-12-01T18:44:59
- Decided by: Olivier Dahan
- Decision: The project test suite uses xUnit.v3 as its test framework, as a development-only dependency of the test projects. It must never appear in the production dependency graph of the `OD.GitHubUpdater` package.
- Reason: Resolves finding `F-003-002` before the test suite is written, and keeps rule `R-002` (no production NuGet dependency) mechanically verifiable by gate `G-003-002`.
- Source: F-003-002
- Related: R-002, R-009, G-003-001, G-003-002, LOT-003
- Consequences: Scope = future work and all affected results; no lot was closed, so no closed result is invalidated and no gate returns to `TO TEST`. Adds rule `R-009`. LOT-001 and LOT-002 need no action beyond using the same framework for their own tests.

## D-002 — Keep release hardening and verification simple

- Date: 2026-12-02T08:12:49
- Decided by: Project owner
- Decision: Apply the audit corrections, retain the simple V1 integration and operating model, and clarify or simplify requirements and gates when needed. Use one Windows verification command and focus human checks on visible behavior, the public pilot, and acceptance.
- Source: Owner direction during the 2026-12-02 audit follow-up.
- Scope: LOT-003 and affected detection and installation behavior. Keep the earlier lot closures and gate evidence as historical records. Recheck affected behavior on the current candidate before V1 acceptance.

## D-003 — MIT license and public pilot approved

- Date: 2026-12-02T09:03:37
- Decided by: Olivier Dahan
- Decision: Confirm the MIT license for OD.GitHubUpdater and authorize publication of the OD.EditMediaInfo pilot releases.
- Scope: LOT-003, G-003-006 and the license confirmation in G-003-007. Final V1 acceptance will be reviewed separately.
- Source: Owner feedback on the WPF examples and guide, 2026-12-02.

---

A future decision will use the following form:

```markdown
## D-nnn — Title

- Date: YYYY-MM-DDTHH:mm:ss
- Decided by: <human name>
- Decision: <what is decided>
- Reason: <why>
- Source: <optional>
- Related: <optional identifiers>
- Consequences: <scope and follow-ups, mandatory when the decision affects rules>
```

A validated decision is immutable: a substantive correction creates a new decision, marks the old one `[OBSOLETE]` and links the two; only a typographic correction without change of meaning may be made directly.
