# GATES — LOT-005

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

The gates below are defined from `SPEC-005.md` before the lot moves to `In-progress`. Any change of meaning after the start requires a `LEDGER.md` decision. Only a named and dated human can satisfy a `HUMAN` gate; this lot has none.

## G-005-001 — Package carries the MIT expression and no LICENSE entry

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Condition: `dotnet pack` succeeds; the produced `.nuspec` contains `<license type="expression">MIT</license>` and no `license file` metadata; the archive contains no `LICENSE` entry and still contains `README.md`, `lib/net10.0/OD.GitHubUpdater.dll` and `lib/net10.0/OD.GitHubUpdater.xml`; the `net10.0` dependency group is empty.

- Tested at: 2026-12-02T13:05:00
- Evaluated result: `tests/Verify-Release.ps1` completed on Windows x64 (0 warning, 0 error, 143 xUnit tests passed, local single-file update assertions passed, both samples built against the feed) and produced `OD.GitHubUpdater.1.0.1.nupkg`. The archive holds seven entries: `_rels/.rels`, the nuspec, `README.md`, `lib/net10.0/OD.GitHubUpdater.dll`, `lib/net10.0/OD.GitHubUpdater.xml`, `[Content_Types].xml` and the core-properties part, with no `LICENSE` entry. The nuspec carries `<license type="expression">MIT</license>` with `licenseUrl https://licenses.nuget.org/MIT`, `title`, `authors`, `readme README.md`, `projectUrl`, `repository`, the description and one empty `net10.0` dependency group.
- Evidence: verification run `C:\Users\odaha\AppData\Local\Temp\opencode\odu-verify-dc1bc8c9`, package SHA-256 `0D985CFA478C8DA201DD32CCD04CD5CA58AD6976C1DE6501B9734AA5F8B3F1EC`; the earlier run of the same lot stopped on the obsolete `LICENSE` assertion (`F-005-002`).

## G-005-002 — Package 1.0.1 published

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Condition: The package `OD.GitHubUpdater` `1.0.1` is pushed to nuget.org with the owner-provided key and the official flat-container index lists version `1.0.1`.

- Tested at: 2026-12-02T13:13:50
- Evaluated result: `pack/OD.GitHubUpdater.1.0.1.nupkg` accepted by nuget.org during the 13:06 minute, after a short indexing delay where the index still listed only `1.0.0`. The official flat-container index now lists `["1.0.0","1.0.1"]`.
- Evidence: `dotnet nuget push` → `201 Created` on `PUT https://www.nuget.org/api/v2/package/`; the temporary key file was deleted in the same command. `https://api.nuget.org/v3-flatcontainer/od.githubupdater/index.json` → `{"versions":["1.0.0","1.0.1"]}`. The published file is `C99F7A1F2093E406D43DC5F7311B2FDBE46BC9B9A439189B4181F51BB2EB6B9D`, which differs from the pushed `2065271C…C070` only through the nuget.org repository signature, as recorded for `1.0.0` in `F-004-007`.

## G-005-003 — Published license metadata correct

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Condition: The nuspec served by nuget.org carries `<license type="expression">MIT</license>`, and the package page displays the MIT license with the SPDX link instead of a bundled license-file link.

- Tested at: 2026-12-02T13:13:50
- Evaluated result: the nuspec served by nuget.org carries `<license type="expression">MIT</license>` and `licenseUrl https://licenses.nuget.org/MIT`; it no longer carries any `license type="file"` metadata. The page `https://www.nuget.org/packages/OD.GitHubUpdater/1.0.1` displays `MIT` and no longer offers the `License Info` file link that `1.0.0` showed.
- Evidence: `https://api.nuget.org/v3-flatcontainer/od.githubupdater/1.0.1/od.githubupdater.nuspec` (`200`, expression `MIT`), package page (`200`, contains `1.0.1` and `MIT`, does not contain `License Info`).

## G-005-004 — Consumer restore after publication

- Type: AUTO
- Status: PASS
- Defined at: 2026-12-02
- Condition: A fresh `net10.0` consumer project restores `OD.GitHubUpdater` `1.0.1` from nuget.org into an isolated package folder, and `dotnet list package --include-transitive` shows only the top-level package.

- Tested at: 2026-12-02T13:13:50
- Evaluated result: a fresh `net10.0` console project restored `OD.GitHubUpdater` `1.0.1` from nuget.org into an isolated package folder; `dotnet list package --include-transitive` lists only the top-level `OD.GitHubUpdater 1.0.1` for `net10.0`, with no transitive package and no dependency warning.
- Evidence: `C:\Users\odaha\AppData\Local\Temp\opencode\consumer-005-nuget`, `dotnet restore --source https://api.nuget.org/v3/index.json -p:RestorePackagesPath=…\packages --no-cache` (succeeded in 1.06 s), `dotnet list package --include-transitive` → `> OD.GitHubUpdater 1.0.1`; the downloaded `.nupkg` has SHA-256 `C99F7A1F…6B9D` (repository signature included).
