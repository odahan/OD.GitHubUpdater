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
