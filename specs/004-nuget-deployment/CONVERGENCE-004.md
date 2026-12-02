# LOT-004 convergence — NuGet.org publication

The identified result is the package `OD.GitHubUpdater` **1.0.0**, built from revision `7d10a62` and published to nuget.org at 2026-12-02T12:44:00. Published copy: `https://www.nuget.org/packages/OD.GitHubUpdater/1.0.0` (SHA-256 `0AC55C97FC7E42DD77DC390833FF1A31D1BFF26730C3F717F862664FA9EFB065`, including the nuget.org repository signature). Pushed file: `pack/OD.GitHubUpdater.1.0.0.nupkg` (SHA-256 `71C9C43DAEED7EE7188038E58293E6F76839CFC146C14B7CDF672A1BFA99A65C`). The embedded `lib/net10.0/OD.GitHubUpdater.dll` is byte-identical on both sides (SHA-256 `6AFEB5B901CC38AF3BDA14CB620677FB4FCF668B820B2A6E5F5CF9F1646AD881`).

## Requirements

| Requirement | Verdict | Evidence |
| --- | --- | --- |
| REQ-004-001 — Package build from the LOT-003 candidate | PASS | The package was rebuilt from revision `7d10a62`, which descends from the LOT-003 closure revision `7bb0ad4` with only the version and packaging-metadata changes. Two clean rebuilds of that revision produced the same eight archive entries with zero differing entry bytes (`G-004-001`, decision `D-004`). |
| REQ-004-002 — NuGet.org publication | PASS | `dotnet nuget push` returned `201 Created` at 2026-12-02T12:44:00; the official flat-container index lists `1.0.0` under `OD.GitHubUpdater` (`G-004-002`). The API key was provided out of band in a temporary file outside the repository and deleted right after the push (`F-004-002`). |
| REQ-004-003 — Metadata verification | PASS | The nuspec served by nuget.org carries ID, version `1.0.0`, title, authors, readme, description, project URL and repository URL with `commit="7d10a62…"`, one empty `net10.0` dependency group; the package page renders title, description and repository link, and the license page renders the bundled MIT license (`G-004-003`). |
| REQ-004-004 — Consumption validation (optional) | PASS | A fresh `net10.0` console project restored `1.0.0` from nuget.org into an isolated package folder; `dotnet list package --include-transitive` lists only the top-level package, with no transitive dependency and no dependency warning (`G-004-004`). |

## Gates

| Gate | Type | Status |
| --- | --- | --- |
| G-004-001 — Package builds reproducibly from the approved revision | AUTO | PASS (2026-12-02T12:27:15, decision `D-004`) |
| G-004-002 — Package pushed to nuget.org | AUTO | PASS (2026-12-02T12:44:00) |
| G-004-003 — Metadata is complete and correct | AUTO | PASS (2026-12-02T12:49:00) |
| G-004-004 — No production dependency in the published package | AUTO | PASS (2026-12-02T12:49:30) |

## Findings

| Finding | Status | Destination |
| --- | --- | --- |
| F-004-001 — Publication version against the delivery candidate | PROMOTED TO DECISION | Decision `D-004` (gate criterion changed to content-level reproducibility). |
| F-004-002 — nuget.org credentials | RESOLVED LOCALLY | Key supplied out of band, push succeeded, temporary file deleted; `G-004-002`. |
| F-004-003 — Package identifier availability | RESOLVED LOCALLY | Identifier registered by the publication; `G-004-002` and `G-004-003`. |
| F-004-004 — Lot opened before its lot artifacts existed | RESOLVED LOCALLY | `FINDINGS-004.md` and `GATES-004.md` created before any evaluation; start logged in `HISTORY.md`. |
| F-004-005 — Content-reproducible, not byte-reproducible packages | RESOLVED LOCALLY | `D-004` and the evidence of `G-004-001`; ZIP timestamps differ only. |
| F-004-006 — Build output depends on the build directory | RESOLVED LOCALLY | Documented in `G-004-001`; optional future hardening with deterministic source paths. |
| F-004-007 — nuget.org adds a repository signature | RESOLVED LOCALLY | Published hash recorded; provenance proven by the identical assembly. |

## Conclusion

No active gate is `TO TEST` or `FAIL`, no requirement is unexamined, no finding is `OPEN`, no `N/A` verdict and no unresolved inconsistency remain. The single decision required by this lot is recorded (`D-004`), with its consequences reflected in `GATES-004.md`.

The convergence is **TOTAL**. Olivier Dahan validated this convergence at 2026-12-02T12:58:04. The lot is closed. The owner keeps the nuget.org API key for a while, because the package will be used in a real project and could require a follow-up release; any such release is a new lot, the published `1.0.0` being immutable.
