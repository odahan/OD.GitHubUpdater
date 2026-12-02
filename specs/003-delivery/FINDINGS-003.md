# Findings — LOT-003

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

No finding has been recorded for this lot yet. Any knowledge acquired during execution (packaging constraint, integration friction, documentation gap) must be added below with its `Status` and `Destinations` before closure.

## F-003-001 — Choice of the pilot application

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02 (confirmation during LOT-003 startup)
- Finding: The specification requires piloting the package in an existing application but does not name it. The example used throughout the specification is `OD.EditMediaInfo`; confirmed as the pilot application for the real N to N+1 update demonstration. Target application: `odahan/OD.EditMediaInfo` repository, release conventions: numeric tag (v3.x.x), asset name: `odmedia.exe`. Ability to publish two consecutive versions validated.
- Destinations: Ledger: D-002 (pending); recorded as confirmed pilot application for LOT-003

## F-003-002 — Test framework choice for the project

- Status: PROMOTED TO RULE
- Found at: 2026-12-01 (reading specification 5 and 7)
- Finding: The specification forbids production NuGet dependency but does not impose a test framework. The choice (for example xUnit or MSTest, both development-only dependencies) must be recorded in `RULES.md` through a project decision before the test suite is written, so that the "no production dependency" gate stays verifiable. Resolved on 2026-12-01 by decision `D-001`: the framework is xUnit.v3, recorded as rule `R-009`.
- Destinations: Ledger: D-001; Rule: R-009.

## F-003-003 — Audit hardening and repeatable delivery

- Status: RESOLVED LOCALLY
- Observed at: bab7566.
- Findings: GitHub's published size was not enforced, the metadata body had no deadline, preparation and cleanup could share files across active attempts, and deep paths could prevent the auxiliary from starting. The pilot used project references and the guide was absent.
- Destinations: REQ-003-001 through REQ-003-009, D-002 and the current G-003 checks. The original LOT-002 observations remain in FINDINGS-002.md.
- Local evidence: Candidate 1.0.0-rc.1 completed G-003-001 to G-003-004. The skipped junction and the human and public-pilot checks are recorded in the gate file.
