# LOT-005 convergence — MIT license expression and 1.0.1 release

The identified result is the package `OD.GitHubUpdater` **1.0.1**, built from revision `776867c` and published to nuget.org during the 2026-12-02T13:06 minute. Published copy: `https://www.nuget.org/packages/OD.GitHubUpdater/1.0.1` (SHA-256 `C99F7A1F2093E406D43DC5F7311B2FDBE46BC9B9A439189B4181F51BB2EB6B9D`, nuget.org repository signature included). Pushed file: `pack/OD.GitHubUpdater.1.0.1.nupkg` (SHA-256 `2065271C39C8B2AB74C40E28D6811800CC55066E9F41EBCBCDEF840EBD32C070`).

## Requirements

| Requirement | Verdict | Evidence |
| --- | --- | --- |
| REQ-005-001 — MIT license expression | PASS | The project declares `PackageLicenseExpression` = `MIT`, no longer `PackageLicenseFile`; the archive has no `LICENSE` entry and keeps `README.md` (`G-005-001`). |
| REQ-005-002 — Version 1.0.1 and package build | PASS | Version `1.0.1`; `tests/Verify-Release.ps1` completed with 0 warning and 0 error, 143 xUnit tests passed, the local single-file update scenario passed, both samples built against the feed, and `OD.GitHubUpdater.1.0.1.nupkg` declares zero production dependency (`G-005-001`). |
| REQ-005-003 — Publication | PASS | `dotnet nuget push` returned `201 Created`; the temporary key file was deleted right after the push (`G-005-002`). |
| REQ-005-004 — Published metadata verification | PASS | nuget.org lists `1.0.1`, the served nuspec carries `<license type="expression">MIT</license>`, the page displays MIT without a license-file link, and a fresh consumer restored `1.0.1` with no production dependency (`G-005-003`, `G-005-004`). |

## Gates

| Gate | Type | Status |
| --- | --- | --- |
| G-005-001 — Package carries the MIT expression and no LICENSE entry | AUTO | PASS (2026-12-02T13:05:00) |
| G-005-002 — Package 1.0.1 published | AUTO | PASS (2026-12-02T13:13:50) |
| G-005-003 — Published license metadata correct | AUTO | PASS (2026-12-02T13:13:50) |
| G-005-004 — Consumer restore after publication | AUTO | PASS (2026-12-02T13:13:50) |

## Findings

| Finding | Status | Destination |
| --- | --- | --- |
| F-005-001 — The license text leaves the package | RESOLVED LOCALLY | Owner choice; the text stays in the repository and nuget.org links the canonical SPDX MIT text. |
| F-005-002 — The delivery script asserted the removed license file | RESOLVED LOCALLY | `tests/Verify-Release.ps1` updated: new entry set, MIT expression assertion, absence of `LICENSE` assertion. |

## Conclusion

No active gate is `TO TEST` or `FAIL`, no requirement is unexamined, no finding is `OPEN`, no `N/A` verdict and no unresolved inconsistency remain. This lot required no decision beyond the owner's choice to publish the patch release; the behavior validated in LOT-003 and LOT-004 is unchanged, since no product code was touched.

The convergence is **TOTAL**. Olivier Dahan accepted this convergence at 2026-12-02T13:17:20. The lot is closed. `OD.GitHubUpdater` `1.0.1` is the current public stable release and replaces `1.0.0` as the recommended version; `1.0.0` stays available and immutable.
