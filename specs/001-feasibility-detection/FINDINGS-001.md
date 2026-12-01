# Findings — LOT-001

> Before working on this lot, read the repository root README.md.

No finding has been recorded for this lot yet. Any knowledge acquired during execution (API constraint, platform behavior, invalidated assumption) must be added below with its `Status` and `Destinations` before closure.

## F-001-001 — Availability of the SHA-256 in the asset metadata

- Status: OPEN
- Found at: 2026-12-01 (reading specification 4.1 and 6.3)
- Finding: The specification makes the asset size and SHA-256 digest mandatory for installation, extracted from GitHub metadata. The `releases/latest` API exposes an asset digest in the `digest` field, but that field may be missing depending on the release age. Verify on a real repository that `digest` is actually populated and decide the behavior when it is missing (specification 6.3 then requires forbidding automatic installation).
- Destinations: Local; promotion to `Ledger` may follow if the interpretation of the specification must be settled.
- Evidence: [GitHub REST API — Release assets](https://docs.github.com/en/rest/releases/assets)

## F-001-002 — Behavior of `Environment.ProcessPath` in a .NET 10 single-file EXE

- Status: OPEN
- Found at: 2026-12-01 (reading specification 5.1 and 6.2)
- Finding: Identifying the current EXE and naming the auxiliary copy rely on `Environment.ProcessPath`. To confirm on a self-contained single-file .NET 10 EXE: the exact value returned, the behavior after the user renames the EXE, and the stability of the path with spaces and Unicode characters.
- Destinations: Local; may be promoted to `New lot: LOT-002` if the handoff detail requires an adjustment in the LOT-002.
