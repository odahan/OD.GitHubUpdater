# Findings — LOT-002

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

No finding has been recorded for this lot yet. Any knowledge acquired during execution (Windows replacement behavior, locking, antivirus interaction, single-file runtime behavior) must be added below with its `Status` and `Destinations` before closure.

## F-002-001 — Reliability of `File.Replace` on a running single-file EXE

- Status: OPEN
- Found at: 2026-12-01 (reading specification 6.2 and 6.4)
- Finding: The specification requires `File.Replace` with a single backup and forbids pre-deleting the target, while also warning that an exception from `File.Replace` does not guarantee target integrity. To confirm during implementation: behavior of `File.Replace` on NTFS when the target was recently executed, exception types raised on locked files, and the resulting on-disk state to be inspected on failure.
- Evidence: `UpdateApplier.ReplaceTarget` performs `File.Replace` with a single `.od-backup`, never pre-deleting the target. The AUTO test `InstallationApplyTests.Replace_target_under_mutex_keeps_backup_and_replaces` demonstrates the normal on-disk result (target replaced, downloaded file consumed, backup present). The behavior on a recently executed EXE, the raised exception types and the failure on-disk state are the object of the human gates `G-002-007` and `G-002-008`.
- Destinations: Local; may promote to `Ledger` if an error-handling rule must be settled for all lots.

## F-002-002 — Handoff gap between host exit and auxiliary replacement

- Status: OPEN
- Found at: 2026-12-01 (reading specification 4.4 and 6.2)
- Finding: The auxiliary process must wait for the real termination of the parent identified by PID and start identity, bounded to 30 seconds, without killing anything. The exact .NET API combination (process start time plus `HasExited` polling) must be chosen and validated under real conditions, including the case where the host process id is recycled or the host hangs during shutdown.
- Evidence: `UpdateApplier.WaitForParentAsync` polls `HasExited` with a 250 ms period, enforces a 30-second default bound, compares the process start identity against the recorded start time, and never kills a process. `InstallationParentWaitTests` covers absent PID, mismatched start identity, already-exited parent and a live parent that times out without being killed. Real conditions (PID recycling under load, host hanging during shutdown) remain to be confirmed by the human gates `G-002-007` and `G-002-008`.
- Destinations: Local; real confirmation by the human gates `G-002-007` and `G-002-008`.

## F-002-003 — GitHub digest prefix rejected by the integrity check

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (first real inspection of `releases/latest` for `v3.0.2`)
- Finding: GitHub publishes `asset.digest` as `sha256:<hex>` while the downloader computes a bare lowercase hex digest. `InstallAsync` compared the two forms directly, so every real installation failed with a digest mismatch even though the bytes were correct. In addition, an empty digest skipped the check entirely, violating REQ-002-003.
- Evidence: `Sha256Digest.Normalize` reduces bare, prefixed and uppercase forms to the same value and refuses anything that is not 64 hex digits. `InstallAsync` refuses a missing or malformed digest before any download and compares normalized values after it. Tests: `Sha256DigestTests` (normalization and rejection), `InstallDigestTests.Prefixed_correct_digest_passes_the_integrity_check`, `Missing_digest_forbids_installation_before_any_download`, `Malformed_digest_forbids_installation_before_any_download`. The real chain was also exercised against `v3.0.2` (76,712,319 bytes, prefixed digest).
- Destinations: Local; no general rule needed.

## F-002-004 — Redirect hops were neither allowlisted nor validated

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (real asset request)
- Finding: GitHub answers a release asset request with `302` to `release-assets.githubusercontent.com`. That host was absent from the allowlist and the downloader relied on `HttpClient` automatically following any redirect, so the host restriction only covered the first URL. The initial implementation also had no manual redirect loop and no bound.
- Evidence: `UpdateDownloader` disables automatic redirection, follows at most five hops manually and validates scheme and host on every hop; `release-assets.githubusercontent.com` and the GitHub-owned sub-domains are allowed. Tests: `DownloadRedirectTests` (allowed CDN hop, foreign host refused before the second request, HTTP downgrade refused, redirect loop bounded). A real `v3.0.2` download through the CDN completed and matched its digest.
- Destinations: Local; the allowlist is a project policy and may be promoted to the `Ledger` if other repositories need a different CDN set.

## F-002-005 — Auxiliary target taken from the handoff instead of derived

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (review against REQ-002-008)
- Finding: `UpdateApplier` replaced `facts.TargetPath` directly. Nothing checked that this path was the parent of the reserved working folder plus the auxiliary file name, that the folder name followed `OD.GitHubUpdater-<64 hex>`, or that the downloaded file and the backup stayed inside the working folder. Network paths and reparse points were not refused, so a tampered handoff could have replaced an arbitrary writable EXE.
- Evidence: `UpdateApplier.ValidateAuxiliaryLayout` derives the target from the auxiliary's own folder and name, rejects non-conforming folder names, UNC paths and reparse points, and confines the downloaded file and backup to the working folder. Tests: `InstallationLayoutTests` (conforming layout, foreign target, non-conforming folder, UNC path, download outside the folder, backup outside the folder, junction).
- Destinations: Local; no general rule needed.

## F-002-006 — Failure after host shutdown left no visible report

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (review against REQ-002-013 and REQ-002-014)
- Finding: Once the host had exited, an auxiliary failure only returned a diagnostic to a process that had no console or window. The user saw nothing, and the replacement and restart diagnostics did not always surface the backup path required for a manual restore.
- Evidence: `WindowsMessage.ShowError` reports the failure through the system `MessageBoxW` API (no WPF or Windows Forms dependency, no-op off Windows, never throws). `ApplyUpdateModeAsync` shows it for every auxiliary diagnostic; the replacement and restart failures include `facts.BackupPath` and the uncertain on-disk state (`InspectReplacementState`).
- Destinations: Local; the manual restore procedure is documented in `docs/OD.GitHubUpdater-Manual-Restore.md`.

## F-002-007 — The 30-minute timeout did not cover the response body

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (review against REQ-002-002)
- Finding: with `HttpCompletionOption.ResponseHeadersRead`, `HttpClient.Timeout` only bounds the request until the response headers are read. A server that stalled while streaming the body could have kept the installation running far beyond the announced 30-minute limit.
- Evidence: `UpdateDownloader.DownloadAsync` links the caller token with a `CancellationTokenSource(_downloadTimeout)` that covers the whole transfer and maps a timeout to an `UpdateErrorCode.Timeout` diagnostic. Tests: `DownloadBoundTests.Stalled_body_is_abandoned_when_the_overall_timeout_elapses` and `Truncated_body_is_refused_as_an_invalid_response`.
- Destinations: Local; no general rule needed.

## F-002-008 — Locked or unreadable files crashed the auxiliary instead of a clean abandonment

- Status: RESOLVED LOCALLY
- Found at: 2026-12-01 (review of the failure scenarios of `G-002-008`, antivirus lock)
- Finding: `ValidateBeforeReplace` read the downloaded file and the installed EXE without a guard. When a scanner or another process held either file without sharing, `File.OpenRead` raised an `IOException` that escaped `ValidateBeforeReplace`, `ReplaceTarget` and `ApplyAsync`. The auxiliary process then died with an unhandled exception instead of reporting an abandonment and preserving the recovery files.
- Evidence: `ValidateBeforeReplace` now turns any read failure into an explicit `NetworkFailure` diagnostic that names the backup path; `ApplyAsync` wraps the whole auxiliary sequence so no file sharing, access or disk error escapes. Test: `InstallationApplyTests.Validate_before_replace_reports_a_locked_target_without_throwing` (Windows-only exclusive lock). The human gate `G-002-008` exercises the same path on the real EXE.
- Destinations: Local; no general rule needed.
