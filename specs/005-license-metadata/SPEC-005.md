# LOT-005 — MIT license expression and 1.0.1 release

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md` and the deliverables of LOT-004.

| | |
|---|---|
| Parent | None |
| Created | 2026-12-02 |

## Objective

Publish `OD.GitHubUpdater` **1.0.1** with the license declared as the SPDX expression `MIT` instead of a bundled license file, so nuget.org and NuGet clients read the license as structured data. The published `1.0.0` is immutable; this lot is the follow-up release.

## Context

- LOT-004 closed with `OD.GitHubUpdater` `1.0.0` published on nuget.org (repository signature included).
- Current metadata: `PackageLicenseFile` = `LICENSE`, which nuget.org renders as a "License Info" link rather than an SPDX identifier.
- The owner approved the switch to the expression and the removal of the bundled license file on 2026-12-02, and chose to publish the patch release now.

## In scope

- Replace the license file metadata by `PackageLicenseExpression` = `MIT`.
- Stop packing the repository `LICENSE` file into the package.
- Bump the package and assembly version to `1.0.1`.
- Build, verify, push to nuget.org and validate the published metadata and consumption.

## Out of scope

- Any change to the library code, the public API or the behavior.
- Any other metadata change, documentation change or README content change.
- Re-publication or replacement of `1.0.0`, which is immutable.

## Requirements

### REQ-005-001 — MIT license expression

The project declares `PackageLicenseExpression` = `MIT` and no longer declares `PackageLicenseFile`. The `LICENSE` file is no longer packed into the `.nupkg`; `README.md` stays packed.

### REQ-005-002 — Version 1.0.1 and package build

The project version becomes `1.0.1`. The solution builds without warning, the automated test suite passes, and `dotnet pack` produces `OD.GitHubUpdater.1.0.1.nupkg` with zero production dependency.

### REQ-005-003 — Publication

The package is pushed to nuget.org with the owner-provided API key, used out of band and never committed.

### REQ-005-004 — Published metadata verification

nuget.org lists `OD.GitHubUpdater` `1.0.1`, the nuspec carries `<license type="expression">MIT</license>`, the package page shows the MIT license, and a fresh consumer restores the package with no production dependency.

## Gates

| Gate | Description | Pass Criterion |
|---|---|---|
| G-005-001 | Package carries the MIT expression and no LICENSE entry | `dotnet pack` succeeds; the `.nuspec` has `<license type="expression">MIT</license>`; the archive has no `LICENSE` entry and keeps `README.md`; zero production dependency |
| G-005-002 | Package 1.0.1 published | The official feed lists `OD.GitHubUpdater` `1.0.1` |
| G-005-003 | Published license metadata correct | nuget.org serves the `MIT` expression and the package page displays MIT |
| G-005-004 | Consumer restore after publication | A fresh project restores `1.0.1` from nuget.org with no production dependency |

## Known constraints

- `1.0.0` is immutable; this lot publishes `1.0.1`.
- The API key stays out of the repository and out of the package.
- No product code change, so the behavior validated in LOT-003 and LOT-004 stays the same.

## Dependencies

- LOT-004 closed, `G-004-001` to `G-004-004` PASS.
- The owner's nuget.org API key, provided out of band.
