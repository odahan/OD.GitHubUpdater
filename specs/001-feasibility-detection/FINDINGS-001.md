# Findings — LOT-001

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

No finding has been recorded for this lot yet. Any knowledge acquired during execution (API constraint, platform behavior, invalidated assumption) must be added below with its `Status` and `Destinations` before closure.

## F-001-001 — Availability of the SHA-256 in the asset metadata

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (reading specification 4.1 and 6.3)
- Finding: The specification makes the asset size and SHA-256 digest mandatory for installation, extracted from GitHub metadata. The `releases/latest` API exposes an asset digest in the `digest` field, but that field may be missing depending on the release age. Verify on a real repository that `digest` is actually populated and decide the behavior when it is missing (specification 6.3 then requires forbidding automatic installation).
- Destinations: Local; promotion to `Ledger` may follow if the interpretation of the specification must be settled.
- Evidence: [GitHub REST API — Release assets](https://docs.github.com/en/rest/releases/assets)
- Evidence (2026-12-01, execution): `GET https://api.github.com/repos/odahan/OD.EditMediaInfo/releases/latest` answered with release `v3.0.2`, `state: "uploaded"` on both assets, each carrying a populated digest (`odmedia-gui.exe` → `sha256:874bb7286b73268873f4130cf6396cc28d57599373fc8b0fc51e39bca61ab61c`, `odmedia.exe` → `sha256:8dbc820a0e4b02d1e8642768740481631f1796179dddb7e0c81f2867e6f7f8a3`). The field is therefore available on current releases.
- Impact (2026-12-01): the missing-digest case is now defined without any change of meaning for LOT-001: detection extracts the digest as it stands (`UpdateInfo.AssetDigest` may be `null`) and still proposes the candidate, which satisfies `REQ-001-004`; installation must refuse an absent or incorrect digest, which specification 6.3 and rule `R-005` already require and which LOT-002 implements. No deviation from an active requirement of this lot, no ledger decision necessary.

## F-001-002 — Behavior of `Environment.ProcessPath` in a .NET 10 single-file EXE

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (reading specification 5.1 and 6.2)
- Finding: Identifying the current EXE and naming the auxiliary copy rely on `Environment.ProcessPath`. To confirm on a self-contained single-file .NET 10 EXE: the exact value returned, the behavior after the user renames the EXE, and the stability of the path with spaces and Unicode characters.
- Destinations: Local; may be promoted to `New lot: LOT-002` if the handoff detail requires an adjustment in the LOT-002.
- Evidence (2026-12-01, execution): `OD.GitHubUpdater.DemoHost` published self-contained single-file Windows x64 (Release, `dotnet publish -r win-x64 --self-contained true -p:PublishSingleFile=true`) at revision `9802796`, copied into `dossier avec espaces — étude` and renamed `MonApplication Renommée v2.exe`. Launched with `--info-file`, the EXE wrote back a path strictly equal (UTF-8, case-sensitive comparison) to its actual location, including the spaces, the em dash, the accented characters and the new name. The same copy launched with `--od-update-apply` exited with code 0 in 365 ms without any output and without leaving a process behind (`tests/e2e/Invoke-HandoffDemo.ps1`, all assertions PASS).
- Impact (2026-12-01): `Environment.ProcessPath` returns the real local path of the renamed EXE under spaces and Unicode, so the identity used for the last-attempt state file and the auxiliary copy naming is sound. No adjustment is required in LOT-002; the finding stays local.
