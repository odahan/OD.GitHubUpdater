# Findings — LOT-002

> Before working on this lot, read the repository root README.md.

No finding has been recorded for this lot yet. Any knowledge acquired during execution (Windows replacement behavior, locking, antivirus interaction, single-file runtime behavior) must be added below with its `Status` and `Destinations` before closure.

## F-002-001 — Reliability of `File.Replace` on a running single-file EXE

- Status: OPEN
- Found at: 2026-12-01 (reading specification 6.2 and 6.4)
- Finding: The specification requires `File.Replace` with a single backup and forbids pre-deleting the target, while also warning that an exception from `File.Replace` does not guarantee target integrity. To confirm during implementation: behavior of `File.Replace` on NTFS when the target was recently executed, exception types raised on locked files, and the resulting on-disk state to be inspected on failure.
- Destinations: Local; may promote to `Ledger` if an error-handling rule must be settled for all lots.

## F-002-002 — Handoff gap between host exit and auxiliary replacement

- Status: OPEN
- Found at: 2026-12-01 (reading specification 4.4 and 6.2)
- Finding: The auxiliary process must wait for the real termination of the parent identified by PID and start identity, bounded to 30 seconds, without killing anything. The exact .NET API combination (process start time plus `HasExited` polling) must be chosen and validated under real conditions, including the case where the host process id is recycled or the host hangs during shutdown.
- Destinations: Local; blocked by `G-001-009` until the handoff is validated on a real single-file WPF EXE.
