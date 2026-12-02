# OD.GitHubUpdater

A .NET library for automatic application updates, supporting single-file EXE detection, download, and installation with integrity verification.

## Quick Links

- [Status](STATUS.md) — Current lot status and progress
- [Specification](docs/OD.GitHubUpdater-Specification-v0.2.md) — Product specification v0.2
- [LOT-001](specs/001-feasibility-detection) — Feasibility and detection (Closed)
- [LOT-002](specs/002-installation) — Installation (Closed)
- [LOT-003](specs/003-delivery) — Delivery (In-progress)
- [Rules](RULES.md) — Project rules and decisions
- [History](HISTORY.md) — Chronological log of significant acts

## Project Overview

This project implements the **S.A.W. 3.2** method (SDD Another Way) for managed .NET application updates. The work is organized into three lots:

| Lot | Title | Status |
|-----|-------|--------|
| LOT-001 | Feasibility and detection | Closed |
| LOT-002 | Installation | Closed |
| LOT-003 | Delivery | In-progress |

## Current Work

**LOT-003 (Delivery)** is the active lot, focusing on:
- Test suite covering acceptance scenarios
- NuGet package production (net10.0, zero production dependency)
- WPF and console integration examples
- Short README and complete user guide
- Pilot integration with real update from a public release

## Bootstrap

Mandatory read order before any work on a lot is defined by the S.A.W. 3.2 protocol in
[SAW-Bootstrap-Readme.md](SAW-Bootstrap-Readme.md): `SAW-Bootstrap-Readme.md`, `PROJECT.md`, `RULES.md`,
active decisions in `LEDGER.md`, `STATUS.md`, then the lot's `SPEC-xxx.md`, `FINDINGS-xxx.md`, `GATES-xxx.md`
(and `CONVERGENCE-xxx.md` when present). `HISTORY.md` is consulted when chronology helps.

## Documentation

- [Specification](docs/OD.GitHubUpdater-Specification-v0.2.md) — revision 0.2
- Manual restore: [docs/OD.GitHubUpdater-Manual-Restore.md](docs/OD.GitHubUpdater-Manual-Restore.md)
- LOT-001 convergence: [specs/001-feasibility-detection/CONVERGENCE-001.md](specs/001-feasibility-detection/CONVERGENCE-001.md)
- LOT-002 convergence: [specs/002-installation/CONVERGENCE-002.md](specs/002-installation/CONVERGENCE-002.md)

---

*This file serves as the GitHub project homepage. The detailed protocol reference is available in `SAW-Bootstrap-Readme.md` (renamed from the original README).*