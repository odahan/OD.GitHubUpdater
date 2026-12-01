# Rules

Active constraints of this project. An initial rule does not require a ledger entry. After initialization, any added or modified rule must reference a decision of [LEDGER.md](./LEDGER.md), keep the previous text under `## [OBSOLETE YYYY-MM-DD] R-...` with `Status: OBSOLETE` and `Replaced by: R-...`, and state its scope (future work, current lot, designated closed results, or all affected results).

## R-001 — Target runtime and platform

Status: ACTIVE
Source: Initial project rule
Rule: The library is written in C# and targets `net10.0`. The V1 supports Windows only, with an explicit platform check on the replacement path. No compatibility commitment is made to .NET Framework or to earlier .NET versions. No architecture other than Windows x64 may be declared supported without a real test on that architecture.
Rationale: Specification v0.2 sections 6.1 and 7.
Replaces: None
Replaced by: None

## R-002 — Single package without production dependency

Status: ACTIVE
Source: Initial project rule
Rule: The product ships as exactly one NuGet package, `OD.GitHubUpdater`, with zero production NuGet dependency. Only .NET standard APIs are used in production (`HttpClient`, `System.Text.Json`, `System.Version`, `System.IO`, `System.Diagnostics`, `System.Security.Cryptography`). Development-only dependencies (tests, examples) are allowed outside the shipped package.
Rationale: Specification v0.2 section 5.
Replaces: None
Replaced by: None

## R-003 — Document and code language

Status: ACTIVE
Source: Initial project rule
Rule: All project documents, code, code comments, commit messages and release notes are written in US English. Conversations with the project owner may take place in French.
Rationale: Repository instruction file `AGENTS.md`.
Replaces: None
Replaced by: None

## R-004 — Timestamp format

Status: ACTIVE
Source: Initial project rule
Rule: Dates and times in project documents use the SAW default format `YYYY-MM-DDTHH:mm:ss` without time-zone offset. Any different choice must be recorded here before use.
Rationale: SAW 3.2 section 2 keeps the default; stating it avoids ambiguity for readers.
Replaces: None
Replaced by: None

## R-005 — Security baseline

Status: ACTIVE
Source: Initial project rule
Rule: HTTPS with standard TLS validation only; the initial download URL and its redirects are restricted to authorized GitHub/CDN hosts; the asset size and SHA-256 digest from GitHub metadata are mandatory before any replacement; no secret and no certificate-check bypass; only normal user rights (no UAC elevation, no service, no external script); business files are never manipulated by the library.
Rationale: Specification v0.2 sections 6.3 and 6.4.
Replaces: None
Replaced by: None

## R-006 — Publication conventions

Status: ACTIVE
Source: Initial project rule
Rule: Updates are published through ordinary GitHub Releases on a public repository: one stable release designated as the latest one, a numeric tag (`v1.4.2` or `1.4.2`), and an EXE asset whose name is stable across releases and explicitly configured by each build. The application version and its GitHub tag must match; the library never guesses the right binary from the first EXE found.
Rationale: Specification v0.2 section 3.
Replaces: None
Replaced by: None

## R-007 — Scope fence

Status: ACTIVE
Source: Initial project rule
Rule: A feature that does not directly serve the V1 scenario (detect, propose, download with consent, replace, restart) is not built, and no generic mechanism is prepared for out-of-scope features. Extending the scope requires a human decision and, where applicable, a new lot.
Rationale: Specification v0.2 sections 1, 2 and 10.
Replaces: None
Replaced by: None

## R-008 — Recovery stays documented and manual

Status: ACTIVE
Source: Initial project rule
Rule: Recovery after a failed update is a documented manual procedure (close the application, keep the failing EXE if needed, copy or rename the previous backup to the original EXE name, relaunch). No automatic rollback, no startup validation of the new version and no resumption of an interrupted installation are implemented in V1. The backup of the last successful replacement is always preserved, and safety files are never swept.
Rationale: Specification v0.2 section 6.4.
Replaces: None
Replaced by: None

## R-009 — Test framework

Status: ACTIVE
Source: D-001
Rule: Automated tests use xUnit.v3. It is a development-only dependency: it must never appear in the production dependency graph of the `OD.GitHubUpdater` package, and gate `G-003-002` verifies that graph.
Rationale: Decision `D-001`, taken before writing the test suite to resolve finding `F-003-002`.
Replaces: None
Replaced by: None
