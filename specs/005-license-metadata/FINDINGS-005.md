# Findings — LOT-005

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

## F-005-001 — The license text leaves the package

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02 (lot start)
- Finding: Switching to `PackageLicenseExpression` removes the bundled `LICENSE` file, so the MIT text is no longer shipped inside the `.nupkg`. The text stays in the repository and nuget.org links the canonical SPDX MIT text (`https://licenses.nuget.org/MIT`). This is the owner's explicit choice (2026-12-02) and is consistent with the SPDX expression being authoritative.
- Destinations: `SPEC-005.md` `REQ-005-001`, `GATES-005.md` `G-005-001` and `G-005-003`.

## F-005-002 — The delivery script asserted the removed license file

- Status: RESOLVED LOCALLY
- Found at: 2026-12-02T13:06:00
- Finding: `tests/Verify-Release.ps1` listed `LICENSE` among the mandatory package entries, so the first verification run of `1.0.1` stopped with `Missing package entry: LICENSE`. The script also had no assertion on the license metadata, which is exactly what this lot changes.
- Local resolution: the entry list now expects `README.md`, `lib/net10.0/OD.GitHubUpdater.dll` and `lib/net10.0/OD.GitHubUpdater.xml`, and two assertions were added: the `.nuspec` must carry `<license type="expression">MIT</license>`, and the archive must not contain a `LICENSE` entry.
- Destinations: `GATES-005.md` `G-005-001`, `REQ-005-001`.
