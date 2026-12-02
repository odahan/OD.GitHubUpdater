# GATES — LOT-004

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

The gates below come from `SPEC-004.md`. They are recorded here at lot start, before any evaluation. Any change of meaning after `In-progress` requires a `LEDGER.md` decision (SAW §6). Verdicts are `TO TEST`, `PASS`, `FAIL` or `N/A`; only a named and dated human can satisfy a `HUMAN` gate.

## G-004-001 — Package builds reproducibly from the approved revision

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Decision: D-004
- Condition: Build the package from the approved source revision `7d10a62`. Two independent packs of that revision must produce the same archive entry set with identical entry bytes, the only tolerated differences being the ZIP entry timestamps, and the manifest must carry the approved metadata: package ID `OD.GitHubUpdater`, version `1.0.0`, title, authors, MIT license, readme, project and repository URLs, description, and one empty `net10.0` dependency group.

- Tested at: 2026-12-02T12:27:15
- Evaluated result: revision `7d10a62` checked out in a clean detached worktree, built twice from scratch (`bin` and `obj` removed between the packs). Both packages contain the same eight archive entries with zero differing entry bytes. The manifest reads `id` `OD.GitHubUpdater`, `version` `1.0.0`, `title` `OD.GitHubUpdater`, `authors` `Olivier Dahan`, `license type="file" LICENSE`, `readme README.md`, `projectUrl` and `repository` on `https://github.com/odahan/OD.GitHubUpdater` with `commit="7d10a62…"`, a description, and a single empty `net10.0` dependency group.
- Evidence: `C:\Users\odaha\AppData\Local\Temp\opencode\lot004-repro` (the two `.nupkg` files), SHA-256 `14A642E5E28BFCA856C3BA5E0C82E85B11C7D96C44E95FC5B6C0EA8CE83BB377` and `C0715FE7C716AC65C75971FF43387D7611A0B2341ACA62D62CE315F1B5BCCBA6`, different only through the ZIP timestamps. The frozen candidate `pack/OD.GitHubUpdater.1.0.0.nupkg` (SHA-256 `71C9C43DAEED7EE7188038E58293E6F76839CFC146C14B7CDF672A1BFA99A65C`) comes from the same revision in the project directory; it differs from the worktree builds only by the embedded absolute PDB path and its derived PE timestamp (`F-004-006`).
- Preparation at 2026-12-02T12:18:26: `tests/Verify-Release.ps1` built the solution (`0` warnings, `0` errors), ran the xUnit suite (143 passed, 0 failed, 0 skipped), ran the local single-file update scenario (all assertions passed), packed `OD.GitHubUpdater.1.0.0.nupkg` and compiled both samples against it from the local feed. Package SHA-256: `B22A0ECA74BF883160386C21269ACB5C1455BAB2614D22F18FBA3EE682E0AD68`. Evidence: `C:\Users\odaha\AppData\Local\Temp\opencode\odu-verify-3cbc134c`.
- Preparation at 2026-12-02T12:20:01: the package was repacked from the committed revision `7d10a62` (`pack/OD.GitHubUpdater.1.0.0.nupkg`, SHA-256 `71C9C43DAEED7EE7188038E58293E6F76839CFC146C14B7CDF672A1BFA99A65C`). It carries the same manifest, with `repository commit="7d10a62…"`, and the DLL embeds that revision in its informational version. This is the package intended for the push.

### Test history

<details>
<summary>Previous definition (withdrawn by D-004)</summary>

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: Build the package from the LOT-003 candidate. The build succeeds and the output `.nupkg` matches the LOT-003 candidate hash.
- Blocking note: `F-004-001` recorded that the required publication version `1.0.0` could not match the hash of the closed `1.0.0-rc.2` candidate; `F-004-005` then recorded that two packs of the same revision differ by ZIP timestamps.
- Replaces: None — Replaced by: G-004-001 (D-004).

</details>

## G-004-002 — Package pushed to nuget.org

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: Push the rebuilt package to nuget.org with an authenticated `dotnet nuget push` or equivalent. The package appears on nuget.org under `OD.GitHubUpdater` at version **1.0.0**.
- Note: The credentials are owner-provided out of band (`F-004-002`); the key is never written to the repository or to a tracked file.
- Attempt at 2026-12-02T12:40:00: push of `pack/OD.GitHubUpdater.1.0.0.nupkg` to `https://api.nuget.org/v3/index.json` refused with `403` (expired API key). Nothing was published; the temporary key file was deleted; verdict unchanged.

## G-004-003 — Metadata is complete and correct

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: Inspect the nuget.org package page after publication and confirm package ID `OD.GitHubUpdater`, version `1.0.0`, title, description and license (MIT) rendered correctly, repository URL pointing to the project repository, and no listed production dependency.
- Preparation at 2026-12-02T12:18:26: the local package manifest already carries the metadata to confirm after the push — `id`, `version 1.0.0`, `title`, `authors`, `license type="file" LICENSE`, `readme README.md`, `projectUrl`, `description`, `repository type="git"` and one empty `net10.0` dependency group.

## G-004-004 — No production dependency in the published package

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: A fresh consumer project restores `OD.GitHubUpdater` `1.0.0` from nuget.org, and `dotnet list package --include-transitive` shows the package with no production dependency of its own and no transitive warning.
- Preparation at 2026-12-02T12:18:26: both samples compiled from the local feed against the package, and the package manifest declares one empty `net10.0` dependency group. The nuget.org restore stays pending until the push.
- Local consumer proof at 2026-12-02T12:20:06: a fresh `net10.0` console project in `C:\Users\odaha\AppData\Local\Temp\opencode\consumer-004` restored `OD.GitHubUpdater` `1.0.0` from `pack/` with `--no-cache`, and `dotnet list package --include-transitive` listed only `OD.GitHubUpdater 1.0.0`, no transitive package.
