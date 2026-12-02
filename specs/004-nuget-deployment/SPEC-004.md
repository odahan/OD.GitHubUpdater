# LOT-004 — NuGet.org publication

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md` and the deliverables of LOT-003.

| | |
|---|---|
| Parent | None |
| Created | 2026-12-02 |

## Objective

Publish the `OD.GitHubUpdater` NuGet package to nuget.org in version **1.0.0**, completing the V1 deliverable pipeline from package production to public consumption. This lot finalizes the project by making the package produced in LOT-003 available to the wider .NET community.

## Context

- Product specification: `docs/OD.GitHubUpdater-Specification-v0.2.md` (revision 0.2), sections 5.3, 7, 8 and 10.
- Method: SAW 3.2 — `SAW-3.2-SPECIFICATION-EXEC.md`.
- Precondition: LOT-003 is closed with the `OD.GitHubUpdater` NuGet package produced and validated (no production NuGet dependency, metadata complete, version aligned with release policy).
- The specification defines acceptance through the scenario table of section 7: deterministic scenarios are automated, real scenarios are demonstrated and validated by the human.

## In scope

- Build the `OD.GitHubUpdater` NuGet package from the LOT-003 candidate.
- Push the package to nuget.org using `dotnet nuget push` or equivalent authenticated workflow.
- Verify that the package is visible and installable on nuget.org.
- Confirm package metadata: title, description, license (MIT), repository URL, project URL, and version.
- Ensure the package has zero production NuGet dependencies (re-verification after publication).
- Record the publication gate with evidence (package URL, version, metadata snapshot).
- Document any required API key or token handling for nuget.org credentials (kept out of the package itself).

## Out of scope

- Creation of the NuGet package itself (covered by LOT-003 REQ-003-003).
- CI/CD infrastructure configuration beyond the one-off publication step.
- Multi-architecture packaging or universal without a real test.
- New product features or specification changes.
- Ongoing package maintenance, yanking, or version policy beyond the initial publish.

## Requirements

### REQ-004-001 — Package build from LOT-003 candidate

The package producer from LOT-003 (`.nuspec`/ProjectReference-based) is rebuilt from the same source and binaries used in the delivery lot, ensuring reproducibility.

### REQ-004-002 — NuGet.org publication

The rebuilt package is published to nuget.org. Publication is performed with an authenticated `dotnet nuget push` (or equivalent) using credentials stored securely outside the package source. The published package appears on nuget.org with the expected ID `OD.GitHubUpdater`, version **1.0.0**, and all metadata complete.

### REQ-004-003 — Metadata verification

After publication, the package page on nuget.org is inspected to confirm:
- Package ID: `OD.GitHubUpdater`
- Version matches the V1 release version
- Title, description, and license are correctly rendered
- Repository URL points to the project repository
- No production NuGet dependencies are listed

### REQ-004-004 — Consumption validation (optional but recommended)

A fresh consuming application restores the package from nuget.org without any production transitive dependency warnings, confirming the `no production NuGet dependency` rule persists after publication.

## Gates

| Gate | Description | Pass Criterion |
|---|---|---|
| G-004-001 | Package builds reproducibly from LOT-003 candidate | Build succeeds, output `.nupkg` matches the LOT-003 candidate hash |
| G-004-002 | Package pushed to nuget.org | Package appears on nuget.org under `OD.GitHubUpdater` at version **1.0.0** |
| G-004-003 | Metadata is complete and correct | nuget.org page displays title, description, license, repository as specified |
| G-004-004 | No production dependencies in published package | `dotnet list package` on a consumer project shows no production dependency on the package itself |

## Known constraints

- nuget.org API key/credential must not be committed to the repository; use environment variables or secure store.
- Package version must follow the project's release policy (aligned with LOT-003 output).
- The package must remain free of any production NuGet dependency (this rule is verified both before and after publication).
- Publication is a one-time step after LOT-003 closure; no automated CI/CD is required for this lot.

## Dependencies

- Prerequisites: LOT-003 closed with `OD.GitHubUpdater` NuGet package produced and all gates G-003-001 through G-003-003 PASS.
- An API key for nuget.org authentication (out of band, not checked into source).
- Access to nuget.org with permissions to publish the `OD.GitHubUpdater` package.