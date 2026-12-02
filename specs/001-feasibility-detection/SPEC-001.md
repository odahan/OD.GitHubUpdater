# LOT-001 — Feasibility and detection

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

| | |
|---|---|
| Parent | None |
| Created | 2026-12-01 |

## Objective

Validate the technical feasibility of the "one repository, one release, one EXE, one update" scenario and implement detection: reading the GitHub releases API, comparing versions, checking frequency, and demonstrating the handoff by copying a single-file EXE.

This lot establishes the common foundation — the `GitHubUpdater` facade, `UpdateOptions`, result types, GitHub reading logic, frequency logic, and auxiliary mode recognition — on which the LOT-002 build relies.

## Context

- Product specification: `docs/OD.GitHubUpdater-Specification-v0.2.md` (revision 0.2), sections 4.1, 4.2, 5.1, 5.2, 6.1 and 6.2 (first half).
- Method: SAW 3.2 — `SAW-3.2-SPECIFICATION-EXEC.md`.
- Checking must never block the host application startup.
- The handoff mechanism (copy of the current EXE plus reserved argument) is critical for the whole product; the specification requires validating it on a real single-file WPF EXE before freezing the replacement implementation (LOT-002).
- Target: `net10.0`, Windows, a single NuGet package `OD.GitHubUpdater` with no production NuGet dependency.

## In scope

- Public facade `GitHubUpdater`, `UpdateOptions`, result types (`CheckResult`, `UpdateInfo`, statuses `NotDue` / `UpToDate` / `UpdateAvailable` / `Failed`) and diagnostics.
- The call to `GET https://api.github.com/repos/{owner}/{repository}/releases/latest` and the extraction of only the required metadata.
- Stable release validation, version comparison with `System.Version`, unambiguous asset identification.
- `CheckInterval` frequency, and local state of the last attempt under `%LOCALAPPDATA%/OD.GitHubUpdater/`.
- Configuration and local version validation with an explicit diagnostic.
- `TryHandleUpdateMode`: recognition of the reserved argument and the guarantee that the application does not start (full apply logic belongs to LOT-002).
- Demonstration of the handoff by copying a single-file EXE launched with the reserved argument.
- The parts of the replacement mechanics required by specification 6.2 (working folder principle, auxiliary copy) only insofar as they are needed for the demonstration.

## Out of scope

- Binary download, size/SHA-256 checks, user consent, installation, `InstallAsync`.
- EXE replacement, backup, restart, cleanup, restore procedure.
- UI proposal (the host alone is responsible for its interface and its shutdown).
- NuGet package, README, integration examples, pilot (LOT-003).
- ZIP, multi-file distributions, installers, private repositories, other platforms, prerelease channels — no generic mechanism is built for these evolutions.

## Requirements

### REQ-001-001 — GitHub API call

The library queries `GET https://api.github.com/repos/{owner}/{repository}/releases/latest` over HTTPS with standard TLS validation. It sends a `User-Agent` header, uses a GitHub API version fixed in its code, and enforces a 15-second timeout for metadata. `true` passed to `force` changes none of these constraints.

### REQ-001-002 — Stable release only

Only a stable release can yield an update. A release marked as draft or prerelease never results in a proposed installation.

### REQ-001-003 — Version comparison

Comparison uses `System.Version`, never lexicographic comparison. Stable numeric versions with three or four components are accepted; a missing fourth component counts as zero. The `v` or `V` prefix and build metadata after `+` are stripped before comparison. The remote version must be strictly greater than the current one. Prereleases, non-numeric tags and invalid formats are refused. A development application may explicitly provide its stable reference version (`CurrentVersion`).

### REQ-001-004 — Unambiguous asset identification

The expected asset is the one whose name matches `AssetName`, with an exact comparison. The asset must exist unambiguously and be available; when absent or ambiguous, no installation is proposed. The library extracts from the asset: name, download URL, size and digest (SHA-256). It never infers the right binary from the first EXE found.

### REQ-001-005 — `latest` endpoint used as-is

No search through the release history: when the release designated as latest does not qualify (prerelease, non-superior version, missing asset), no installation is proposed and no further call is made.

### REQ-001-006 — Checking frequency

A single `CheckInterval` parameter (`TimeSpan`) drives the frequency of automatic checks: `TimeSpan.Zero` checks at every launch, the default is 7 days, any positive duration is accepted and any negative duration is invalid (explicit diagnostic). The library only stores the UTC date of the last network attempt in a local file under `%LOCALAPPDATA%/OD.GitHubUpdater/`, identified by the repository, the asset and the EXE path. That date is written at the time of the attempt, success or failure. A missing, invalid or future date counts as unset; the first launch checks immediately. A check with `force: true` bypasses the interval.

### REQ-001-007 — Non-blocking persistence and no resident service

A persistence error on the attempt date must never block the host application. The lot provides no release cache, timer, resident service, exponential backoff or preference manager. To disable automatic checking, the host simply does not call `CheckAsync`.

### REQ-001-008 — Check result

`CheckAsync` returns a simple result distinguishing `NotDue`, `UpToDate`, `UpdateAvailable` and `Failed`, carrying the update candidate when it exists or a diagnostic on failure. The candidate (`UpdateInfo`) is produced by the library — current version, remote version, release URL — and reused as-is afterwards. An automatic check failure stays quiet (the host may consume the diagnostic); a manual check distinguishes failure, no update and update available.

### REQ-001-009 — Configuration and local version validation

`Owner`, `Repository` and `AssetName` are required; `CurrentVersion` and `CheckInterval` are optional. An invalid configuration or an invalid local version produces an explicit diagnostic, never a silent failure. The entry assembly version is used by default; the library assembly version is never used.

### REQ-001-010 — Path of the current EXE

The path of the current EXE comes from `Environment.ProcessPath`, with no destination parameter supplied by the integrator. An EXE renamed by the user is still identified under its local name.

### REQ-001-011 — Asynchronous, cancellable API

Network operations are asynchronous and accept a `CancellationToken`. The public surface stays limited to the operations defined by specification 5.2.

### REQ-001-012 — Auxiliary mode handling

`TryHandleUpdateMode(args, options)` is callable at the entry point, before any normal initialization (UI, DI, single-instance mutex, business code). It recognizes the reserved argument `--od-update-apply` and, in auxiliary mode, returns `true`: the process must stop without starting the application nor activating any existing first instance. In this lot, only this recognition and this no-start guarantee are required; the full apply logic belongs to the LOT-002.

### REQ-001-013 — Handoff demonstration

It must be demonstrated on Windows that a copy of the current EXE (self-contained single-file) placed in a separate working folder and launched with the reserved argument runs the library code without starting the host interface or business logic, then exits cleanly.

### Delivery clarification (D-002)

The 15-second deadline covers the headers and body. Limit the JSON body to 2 MiB. A malformed asset list yields a diagnostic, and a valid success response remains valid when it consumes the last quota unit. Record automatic attempts atomically and suppress concurrent automatic requests for the same installation. State-store failures may fall back to a normal check. The host can cancel a check.

## Important cases

- Network unavailable, GitHub quota, timeout: `Failed` with diagnostic, host application usable, attempt date recorded.
- A `draft` or `prerelease` release designated as latest: no proposal.
- Non-numeric tag (`latest`, `beta`), prerelease (`v1.5.0-beta.1`), invalid format: refused.
- Remote version equal to or older than current: `UpToDate`.
- Version `1.4.2` vs `1.4.2.0`: equivalent, no proposal.
- Build metadata (`v1.4.2+abc`): compared without the metadata.
- Missing asset, close but different name, several assets with the same name: no proposal.
- First launch (no state), corrupted state, future date: immediate check.
- Negative `CheckInterval`: invalid configuration, explicit diagnostic.
- EXE path containing spaces or Unicode characters; EXE renamed by the user.
- Development application whose assembly version is not the stable version: `CurrentVersion` explicitly used.

## Dependencies

- No predecessor: first lot of the project.
- Documentation prerequisite: the SAW bootstrap of the repository (`SAW-Bootstrap-Readme.md`, `PROJECT.md`, `RULES.md`, `STATUS.md`, `LEDGER.md`, `HISTORY.md`) in place before `Planned → In-progress`.
- Access to a real public GitHub repository with at least one stable release and an EXE asset, for the human gates.
- Windows x64 build environment with the .NET 10 SDK.

## Known constraints

- Target `net10.0`, replacement reserved to Windows with an explicit platform check.
- No production NuGet dependency: `HttpClient`, `System.Text.Json`, `System.Version`, `System.IO`, `System.Diagnostics`, `System.Security.Cryptography` only.
- Only one active slot per project (SAW §9).
- Pure logic tests use simulated GitHub responses; human gates require a real call.
- The default frequency (7 days) and the refusal of prereleases are settled trade-offs of revision 0.2, subject to the project owner's approval.
