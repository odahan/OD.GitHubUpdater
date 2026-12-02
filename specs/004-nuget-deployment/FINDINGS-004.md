# Findings — LOT-004

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

Knowledge acquired during execution is recorded below with its `Status` and `Destinations`; no finding becomes a rule or a decision without a human decision recorded in `LEDGER.md`.

## F-004-001 — Publication version against the delivery candidate

- Status: PROMOTED TO DECISION
- Found at: 2026-12-02 (lot start)
- Finding: LOT-003 closed on candidate **1.0.0-rc.2**, whose package hash is recorded in `GATES-003.md` (`7ea574635a015bb5d8263143e6f493612299c5f51d2e6aad06736f074484dab6`). LOT-004 requires publishing version **1.0.0** (`SPEC-004.md`, objective and `REQ-004-002`), while `G-004-001` requires the rebuilt `.nupkg` to match the LOT-003 candidate hash. A package carrying a different version cannot match that hash, because the version is written in the `.nuspec` and in the archive. The source project currently declares `1.0.0-rc.2`, so the publication lot necessarily changes at least the package version.
- Resolution: decision `D-004` (2026-12-02T12:26:00) replaced the literal candidate-hash criterion by content-level reproducibility from the approved revision.
- Destinations: `LEDGER.md` (decision requested), `GATES-004.md` `G-004-001`, `REQ-004-001`.
- Options submitted to the owner: (a) read "LOT-003 candidate" as the source revision accepted at LOT-003 closure and repacked as `1.0.0`, with reproducibility evidenced by two independent builds of the same revision compared byte for byte; (b) reword `G-004-001` through a new ledger decision so that the criterion is the compliance of the published package with the approved revision and metadata rather than a historical hash.

## F-004-002 - nuget.org credentials are not available in the environment

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02 (lot start)
- Finding: No nuget.org API key is present in the process environment, and the user-level `NuGet.Config` declares the source `nuget.org` without any credentials. The push required by `REQ-004-002` therefore relies on an owner-provided key used out of band, never written to the repository or to a tracked configuration file.
- Attempt at 2026-12-02T12:40:00: the owner provided a key through a temporary file outside the repository; `dotnet nuget push` answered `403` - "The specified API key has expired. Please create a new API key" - and no package was published (`https://api.nuget.org/v3-flatcontainer/od.githubupdater/index.json` still answers `404` at 2026-12-02T12:40:02). The temporary key file was deleted immediately after the attempt. A fresh, non-expired key is required before retrying.
- Resolution at 2026-12-02T12:44:00: the owner created a new 30-day key and dropped it in `C:\Users\odaha\AppData\Local\Temp\opencode\nuget.key`; the push succeeded (`201 Created`) and the file was deleted in the same command. The key is still valid on nuget.org and can be revoked by the owner once the publication is confirmed.
- Destinations: `GATES-004.md` `G-004-002`.

## F-004-003 — Package identifier availability on nuget.org

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02T11:16:19
- Finding: The `OD.GitHubUpdater` identifier is not yet registered: `https://api.nuget.org/v3-flatcontainer/od.githubupdater/index.json` answered `404 BlobNotFound`. The identifier is free for the 1.0.0 publication at that time; registration state must be rechecked immediately before the push because another publisher could claim it.
- Resolution at 2026-12-02T12:48:20: after publication the same index answers `200` with `{"versions":["1.0.0"]}`, and the search service returns the package with the expected title, description and project URL.
- Destinations: `GATES-004.md` `G-004-002`, `GATES-004.md` `G-004-003`.

## F-004-004 — Lot opened before its lot artifacts existed

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02 (lot start)
- Finding: `STATUS.md` already recorded LOT-004 as `In progress` while `specs/004-nuget-deployment/` contained only `SPEC-004.md`: no `FINDINGS-004.md`, no `GATES-004.md`, and no `HISTORY.md` entry for the start. The bootstrap of this lot could not follow the mandatory read order, and no gate could be evaluated.
- Local resolution: `FINDINGS-004.md` and `GATES-004.md` were created from `SPEC-004.md` before any evaluation, and the `Planned → In-progress` transition was logged in `HISTORY.md`. No gate verdict was altered, since no gate had been evaluated.
- Destinations: `GATES-004.md`, `HISTORY.md`, `STATUS.md`.

## F-004-005 — Package is content-reproducible but not byte-reproducible

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02T12:20:00
- Finding: Two independent `dotnet pack` runs of the same revision produce packages whose SHA-256 differ (`B22A0ECA…` and `941E3CAE…`). The eight archive entries are byte-identical; only the ZIP entry timestamps differ, because NuGet stamps `_rels/.rels`, the `.nuspec`, `[Content_Types].xml` and the core-properties part with the pack time. A byte-for-byte hash equality can therefore only hold for two packs of the same revision produced at the same instant. A pack of a different revision also differs in the `.nuspec` `repository commit` attribute and in the assembly informational version that embeds that commit, so the revision must be fixed before packing the publication candidate.
- Consequence: the literal hash criterion of `G-004-001` cannot be met even without the version change; content-level reproducibility is the achievable evidence. This reinforces `F-004-001`.
- Destinations: `GATES-004.md` `G-004-001`, `F-004-001`, `D-004`.

## F-004-006 — Build output depends on the build directory

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02T12:26:00
- Finding: The library builds deterministically for a given directory — two clean rebuilds of revision `7d10a62` produced packages with the same eight archive entries and zero differing entry bytes. The assembly is not path-independent, however: the packaged `OD.GitHubUpdater.dll` embeds the absolute path of `OD.GitHubUpdater.pdb`, so a build of the same revision performed in another directory yields a different DLL and a different package hash. The frozen publication candidate `pack/OD.GitHubUpdater.1.0.0.nupkg` (built in `E:\OD.GitHubUpdater`) differs from the worktree rebuilds only by that embedded path and the PE timestamp derived from it.
- Consequence: reproducibility evidence must name the build directory; a future hardening could enable deterministic source paths (`ContinuousIntegrationBuild` with a path map or an embedded/omitted PDB) so a third party can rebuild the published package anywhere. Out of scope for this lot, since the owner only asked for the publication.
- Destinations: `GATES-004.md` `G-004-001`, future work.

## F-004-007 - nuget.org adds a repository signature to the published package

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02T12:47:00
- Finding: The package downloaded from nuget.org (`https://api.nuget.org/v3-flatcontainer/od.githubupdater/1.0.0/od.githubupdater.1.0.0.nupkg`, 51 822 bytes, SHA-256 `0AC55C97FC7E42DD77DC390833FF1A31D1BFF26730C3F717F862664FA9EFB065`) is not byte-identical to the pushed file (38 737 bytes, SHA-256 `71C9C43D…A65C`). nuget.org repository-signs every published package: the downloaded archive adds `.signature.p7s` (12 981 bytes) and a signed `OD.GitHubUpdater.nuspec` whose `repository` element carries `commit="7d10a62…"`. All other entries are byte-identical, in particular `lib/net10.0/OD.GitHubUpdater.dll` (SHA-256 `6AFEB5B901CC38AF3BDA14CB620677FB4FCF668B820B2A6E5F5CF9F1646AD881` on both sides).
- Consequence: the hash recorded for the published package is the nuget.org one; provenance is proven by the identical assembly and by the signed manifest, not by equality with the pushed file.
- Destinations: `GATES-004.md` `G-004-002` to `G-004-004`.
