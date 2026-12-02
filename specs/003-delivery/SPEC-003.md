# LOT-003 — Delivery

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

| | |
|---|---|
| Parent | None |
| Created | 2026-12-01 |

## Objective

Turn the working library into a consumable V1 deliverable: complete test coverage of the acceptance criteria, a `OD.GitHubUpdater` NuGet package with no production dependency, a WPF integration example, a minimal console example, a short README, and a pilot integration inside an existing application performing a real update from a public release.

## Context

- Product specification: `docs/OD.GitHubUpdater-Specification-v0.2.md` (revision 0.2), sections 5.3, 7, 8 and 10.
- Method: SAW 3.2 — `SAW-3.2-SPECIFICATION-EXEC.md`.
- The specification defines acceptance through the scenario table of section 7: deterministic scenarios are automated, real scenarios are demonstrated and validated by the human.
- Closure criterion of the whole project: integrating into a .NET standalone application requires only a short configuration, auxiliary mode handling, and a check call followed, when the user accepts, by the installation.

## In scope

- Test suite covering the acceptance scenarios of specification 7, with real testing of the handoff between two single-file versions on Windows x64.
- Creation of the `OD.GitHubUpdater` NuGet package targeting `net10.0`, declared Windows-only, with zero production NuGet dependency verified by a consuming demonstration application.
- WPF integration example showing auxiliary mode handling in the real STA entry point before the normal bootstrap.
- Minimal console example.
- Short README covering integration, publication conventions and manual restore.
- Pilot integration in an existing application of the project owner, including a real update from a public release.
- License confirmation (MIT proposed) before publication.
- A complete user guide with code examples for a CLI application and a WPF application, delivered both as a Markdown file and as a dark-mode HTML file.

## Out of scope

- New product features; any change of meaning of the existing specification or lots without a `Ledger` decision.
- Publication operations on nuget.org performed by the library itself, CI/CD infrastructure, multi-architecture claims without a real test.
- Support for ZIP, multi-file distributions, installers, private repositories, other platforms, prerelease channels.
- Any evolution anticipating future versions (specification section 10).

## Requirements

### REQ-003-001 — Acceptance test coverage

The test suite demonstrates every scenario of specification 7. Deterministic scenarios (versions equal/older/prerelease/invalid tag/invalid asset, refusal, network failure, quota, timeout, cancelled/incomplete download, wrong hash, host refusing to quit, renamed EXE, path with spaces or Unicode, unwritable folder, full disk, concurrent instance, locked EXE, restart failure, interrupted replacement, auxiliary mode of a single-instance application, NuGet consumption) are automated where possible; the remaining ones are demonstrated and documented with an identified result.

### REQ-003-002 — Real handoff between two single-file versions

The passage between two real single-file EXE versions is tested on Windows. Windows x64 is validated; another architecture may be declared supported only after a real test. A real update from a public release is performed before the V1 publication.

### REQ-003-003 — NuGet package

A single package `OD.GitHubUpdater` targeting `net10.0` is produced, with Windows reserved for replacement through an explicit platform check, with no production NuGet dependency (verified by a demonstration application restoring it), metadata complete (title, description, license, repository) and version aligned with the release policy.

### REQ-003-004 — WPF integration example

The WPF example shows auxiliary mode handling in the true STA entry point, before the UI bootstrap, single-instance mutex and business code; then the check after interface startup, the update proposal, the `canClose` callback, the shutdown and the error reporting. No GUI framework is imposed by the library; the example is a contract of intent, not a framework.

### REQ-003-005 — Console example

A minimal console example performs the check, prints the available version, asks for confirmation, runs the installation and exits with the host in control of its own shutdown.

### REQ-003-006 — README

A short README covers integration (configuration, auxiliary mode, check, install, callbacks), publication (stable release, numeric tag, asset name known to the application) and manual restore (close, keep the failing EXE if needed, copy/rename the previous backup to the original name, relaunch).

### REQ-003-007 — Pilot in an existing application

The package is integrated into an existing application of the project owner, referencing it without any production transitive NuGet dependency, and a real update between two published versions is performed.

### REQ-003-008 — License

The MIT license proposed by the specification is confirmed by the project owner before publication and included in the package and repository.

### REQ-003-009 — Complete user guide

A complete user guide is delivered as a Markdown file and as a dark-mode HTML file. It contains code examples for both a CLI application and a WPF application, covering configuration, auxiliary mode handling, check, update proposal, installation, host callbacks and error reporting, consistent with the integration examples and with the README.

### Delivery verification (D-002)

Run ./tests/Verify-Release.ps1 from PowerShell 7 on Windows x64. It builds the solution serially, runs xUnit, demonstrates a complete offline update and manual restore, and builds both examples against the produced package. This covers the repeatable checks in G-003-001 through G-003-003. The owner checks the example behavior, the real package-based pilot, the guide and the final V1 acceptance. Record each gate on the exact candidate reviewed.

## Important cases

- Consumption of the package by a fresh application: restore without any production transitive dependency, no build warning of platform mismatch beyond the intended one.
- Example applications build and run under .NET 10 on Windows x64.
- The WPF example handles the auxiliary mode before bootstrap: no UI starts during an update application of the auxiliary process.
- The console example does not terminate the host process itself (the library never calls `Environment.Exit`).
- The pilot application performs a real update from a public release, with backup present after the update.
- README reviewed against specification sections 5.3, 6.4 and 3: a new integrator succeeds without any unwritten local convention.
- Documentation review finds no contradiction with the specification of revision 0.2.

## Dependencies

- Prerequisites: LOT-001 and LOT-002 delivered and closed (detection, installation, handoff, replacement, cleanup).
- Gate `G-002-007` and `G-002-008` of the LOT-002 validated before the real update demonstration.
- Documentation prerequisite: SAW bootstrap of the repository in place before `Planned → In-progress`.
- An existing application of the project owner, a public GitHub repository with at least two releases publishing the EXE asset, and a Windows x64 environment with the .NET 10 SDK.

## Known constraints

- `net10.0`, Windows x64 validated first; no claim of another architecture without a real test.
- One single NuGet package, no dedicated UI, no test framework imposed beyond what the project rules allow.
- The package must remain free of any production NuGet dependency (specification section 5).
- Acceptance includes human validation: the automated gates cannot substitute for the project owner's acceptance of the pilot.
- The license choice (MIT) is proposed by the specification and remains subject to the project owner's confirmation.
