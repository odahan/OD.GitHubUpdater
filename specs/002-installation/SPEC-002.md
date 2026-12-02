# LOT-002 — Installation

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

| | |
|---|---|
| Parent | None |
| Created | 2026-12-01 |

## Objective

Implement the full installation path: consented download, integrity checks, host shutdown coordination, auxiliary process handoff, safe replacement of the current EXE, restart of the new version, backup retention, cleanup at next startup, and handling of the main failure modes.

This lot turns the detection foundation of the LOT-001 into the end-to-end scenario "update available → user agrees → application replaced and restarted".

## Context

- Product specification: `docs/OD.GitHubUpdater-Specification-v0.2.md` (revision 0.2), sections 4.4, 5.2, 6.2, 6.3, 6.4, and 7 (installation scenarios).
- Method: SAW 3.2 — `SAW-3.2-SPECIFICATION-EXEC.md`.
- Windows prevents replacing an EXE still in use, hence a second process: a copy of the current EXE (which already contains the library code) launched with the reserved argument `--od-update-apply`.
- The specification requires validating the handoff detail on a real single-file WPF EXE in the LOT-001 (gate `G-001-009`) before freezing this implementation.
- The library never forces the host to quit: the host stays master of its shutdown and the library never calls `Environment.Exit` on its behalf.

## In scope

- `InstallAsync` and its result types (`ReadyToExit`, `Cancelled`, `Failed`), optional download progress via `IProgress<T>`, and cancellation up to the auxiliary process launch.
- Download of the new EXE into a distinct working file, with size limit, timeout, and restriction to GitHub/CDN HTTPS hosts.
- Mandatory size and SHA-256 checks against the GitHub metadata.
- Shutdown consultation of the host (`canClose`) before launching the auxiliary process.
- Preparation of the working folder next to the current EXE, auxiliary copy, and local handoff information.
- Launch of the auxiliary process, bounded wait of the parent, named mutex, revalidation, `File.Replace` with a single backup, restart of the installed EXE.
- Failure handling, local diagnostics, simple Windows message for failures after host shutdown, cleanup at next startup, manual restore procedure documentation.
- Startup of the auxiliary mode full apply logic behind `TryHandleUpdateMode` (recognition introduced in the LOT-001).

## Out of scope

- Detection logic, frequency and GitHub reading (already delivered by the LOT-001).
- Automatic rollback, startup validation of the new version, resumption of an interrupted installation, journaling, full IPC protocol.
- Restoration of application data (the library never touches business files).
- ZIP, multi-file distributions, installers, private repositories, other platforms, prerelease channels.
- Elevation of any kind (UAC, service, external script) and generic multi-instance coordination.

## Requirements

### REQ-002-001 — Consent before any download

No binary download occurs unless the host calls `InstallAsync` after the user agreed. `CheckAsync` never downloads the binary. No in-place replacement while the application is running, no forced shutdown of the software.

### REQ-002-002 — Download into a distinct working file

The new EXE is downloaded as a stream into a working file distinct from the current EXE. A maximum size of 1 GiB is enforced internally, the download timeout is bounded to 30 minutes at most, and no aggressive automatic retry is performed. Optional download progress is reported through the `IProgress<T>` provided by the host.

### REQ-002-003 — Mandatory integrity checks

Size and SHA-256 from the GitHub metadata are mandatory: they are verified after download and before replacement. A missing or incorrect digest forbids automatic installation; `InstallAsync` returns `Failed` with a diagnostic and the EXE stays untouched.

### REQ-002-004 — Restricted download URLs

The initial GitHub download URL and its redirects are restricted to authorized GitHub/CDN HTTPS hosts. Standard TLS validation is kept: no secret, no disabling of certificate checks.

### REQ-002-005 — Host shutdown consultation

After the download and before launching the auxiliary process, the library calls the `canClose` delegate supplied by the host, which handles in-progress work and data saving. A refusal yields `Cancelled`, leaves the initial EXE intact and starts no auxiliary process. Once shutdown is authorized and the auxiliary process is launched, the host must actually exit without any further confirmation prompt able to cancel it. The library never calls `Environment.Exit` on behalf of the host.

### REQ-002-006 — Working folder preparation

A unique, identifiable working folder is created next to the current EXE, therefore on the same volume. It receives the auxiliary copy (same name as the current EXE), the new binary, and the few local facts required for the handoff: parent process identity (PID and start identity), expected size and hash, hash of the initial EXE, and the original working directory.

### REQ-002-007 — Auxiliary process launch

The auxiliary copy is launched with `ProcessStartInfo` and `ArgumentList`, without a shell. If the launch fails, the host does not quit and `InstallAsync` returns `Failed` with a diagnostic.

### REQ-002-008 — Auxiliary process target validation

The auxiliary process derives its target from its own reserved working folder and its own file name. It refuses non-conforming layouts, network paths and unsupported reparse points. No replacement path comes from GitHub and no free destination path is accepted.

### REQ-002-009 — Bounded wait for the parent process

The auxiliary process waits for the end of the parent process identified by PID and start identity, with a bounded wait of 30 seconds; in case of doubt about the identity, it gives up. No process is ever killed.

### REQ-002-010 — Replacement under a named mutex

The auxiliary process acquires a named mutex derived from the target path before replacing, so that two replacements of the same installation never run simultaneously. Under that lock, it revalidates the downloaded file (size and hash) and refuses the replacement if the target changed since preparation (initial hash different). It uses `File.Replace` with a single backup of the old EXE in the working folder, and never proceeds by deleting the target first.

### REQ-002-011 — Restart of the installed EXE

After a successful replacement, the auxiliary process relaunches the EXE installed at its original path, with its original working directory, without replaying the business arguments of the previous run.

### REQ-002-012 — Installation result statuses

`InstallAsync` returns `ReadyToExit`, `Cancelled` or `Failed`, with a diagnostic when applicable. `ReadyToExit` does not mean the replacement already succeeded. Cancellation applies until the auxiliary process is launched; afterwards it either finishes or aborts cleanly. Only one preparation is allowed at a time within a process; a concurrent instance or a locked file leads to a bounded abandonment rather than a forced stop.

### REQ-002-013 — Failures before, during and after replacement

Before replacement, any cancellation or error leaves the initial EXE intact. When an error occurs during replacement, the state of the files is inspected and useful elements are kept; an exception thrown by `File.Replace` is never taken as a guarantee of target integrity. A failure occurring after host shutdown is reported at least through a local diagnostic and a simple Windows message (system API, no WPF dependency). No success is ever declared when the replacement or the restart failed.

### REQ-002-014 — Backup and manual restore

After a successful replacement, the old EXE is kept under a non-executable backup name. If the new version fails to launch, the backup is kept and the path enabling a manual restore is surfaced. No application-level startup validation, no automatic rollback, no automatic resumption of an interrupted installation in V1. The manual procedure is documented: close the application, keep the failing EXE if needed, copy/rename the previous backup to the original EXE name, relaunch.

### REQ-002-015 — Cleanup at next startup

At the next normal startup, only the temporary files created by the library and no longer in use are cleaned up. The auxiliary copy cannot be deleted while running. The backup of the last successful replacement is kept; earlier identified backups may be deleted after a new successful replacement. In case of uncertain state, backup files are preserved rather than deleted. No sweeping of user folders.

### REQ-002-016 — Minimal privileges and resilience

Only normal user rights: no UAC elevation, no service, no external script. When the folder is not writable, the library reports it and the host may offer a manual update from GitHub. Network errors (including GitHub quotas), disk, antivirus or file sharing errors never crash the application, and no business file is ever manipulated.

### REQ-002-017 — Real N to N+1 update

A complete update of two real single-file EXE versions (N to N+1) is demonstrated on Windows x64: current EXE closed, replaced, new version launched, backup present.

### Delivery clarification (D-002)

Use GitHub's published size and SHA-256 through download and auxiliary verification. Reject missing or unusable integrity metadata before fetching the EXE. The updater uses a short workspace alongside the installed EXE with one directory per attempt and a single normal backup. Validate the local NTFS layout before writing and again before replacement. Reject an auxiliary path that exceeds the supported launch limit before transfer.

Allow one active preparation per installation. The cancellation token is observed before the auxiliary starts. The host owns the shutdown decision and dispatches UI work in its callback when necessary. Replace only after confirming the original process has exited and the installed EXE still matches the prepared identity. Keep the previous backup when a later attempt fails. Remove files from a known completed attempt only and preserve recovery files on an uncertain outcome.

## Important cases

- User refuses the update after `CheckAsync`: no download, no modification of the EXE.
- Download cancelled, truncated, or hash mismatch: initial EXE unchanged, no replacement.
- Host refuses to quit (`canClose` returns false): no auxiliary process started.
- Auxiliary launch failure: host stays alive, `Failed` with diagnostic.
- Locked target, concurrent instance, antivirus holding the file: bounded abandonment, diagnostic, backup files preserved.
- Target changed between preparation and replacement: refusal under the mutex, previously installed version not overwritten.
- Parent exits before the auxiliary process is ready, or PID/start identity mismatch: bounded wait, then abandonment without killing anything.
- Replacement interrupted: state inspected, no false success, backup kept when it exists.
- New version fails to start: backup kept, restore path surfaced, simple Windows message shown.
- EXE renamed, path with spaces or Unicode: local name and path preserved end to end.
- Folder not writable, disk full: clean abandonment with diagnostic, host still usable.
- WPF single-instance application started in auxiliary mode: neither normal UI startup nor activation of the first instance.

## Dependencies

- Prerequisites: LOT-001 delivered (`GitHubUpdater` facade, `UpdateOptions`, check results, reserved argument recognition, frequency logic).
- Gate `G-001-009` of the LOT-001 must be validated by the human before freezing the handoff implementation.
- Documentation prerequisite: SAW bootstrap of the repository in place before `Planned → In-progress`.
- A public GitHub repository with at least two publishable releases for the real N to N+1 demonstration.
- Windows x64 environment with the .NET 10 SDK, plus a single-file test application (WPF for the single-instance case).

## Known constraints

- Windows forbids replacing an EXE in use; a second process is mandatory.
- `net10.0` and Windows only; standard .NET APIs only (`System.IO`, `System.Diagnostics`, `System.Security.Cryptography`, system API for the Windows message).
- No production NuGet dependency, no IPC protocol, no transaction journal, no resident component.
- The library is a single active instance in V1; the host mutex is short-circuited in auxiliary mode.
- No rollback guarantee after a power cut or brutal shutdown; application data is never restored by the library.
