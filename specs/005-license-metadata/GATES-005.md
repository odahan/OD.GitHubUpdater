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
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: The package `OD.GitHubUpdater` `1.0.1` is pushed to nuget.org with the owner-provided key and the official flat-container index lists version `1.0.1`.

## G-005-003 — Published license metadata correct

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: The nuspec served by nuget.org carries `<license type="expression">MIT</license>`, and the package page displays the MIT license with the SPDX link instead of a bundled license-file link.

## G-005-004 — Consumer restore after publication

- Type: AUTO
- Status: TO TEST
- Defined at: 2026-12-02
- Condition: A fresh `net10.0` consumer project restores `OD.GitHubUpdater` `1.0.1` from nuget.org into an isolated package folder, and `dotnet list package --include-transitive` shows only the top-level package.
