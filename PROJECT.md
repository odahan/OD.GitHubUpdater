# Project

## Purpose

OD.GitHubUpdater is a small .NET library that lets a standalone open-source Windows application detect and install a new version published in the public GitHub releases of its own repository.

> One repository, one release, one EXE, one update.

The library centralizes the code needed for self-update without imposing a framework, a publication infrastructure or an architecture on the host application. It is simple to integrate, to maintain and to use.

## Problem

Small standalone .NET applications distributed as a single EXE each reinvent update detection, download verification and safe binary replacement. The result is duplicated, error-prone code and an inconsistent user experience. The library provides one simple, maintainable and reusable path for that scenario only.

## Users and actors

- **Integrator** — developer of the host application; adds a short configuration, the auxiliary mode handling, and a check call followed, when the user agrees, by the installation.
- **End user** — sees the update proposal in the host interface and answers *Update* or *Later*.
- **Project owner** — approves scope, rules, decisions, gates and closures, and performs the real-world validations on GitHub and Windows.
- **Host application** — remains master of its own lifecycle, data and shutdown; the library never forces it to quit.
- **GitHub Releases** — the only publication channel: public repository, no authentication, no token, no companion file.

## Scope

The V1 covers:

- Public GitHub.com repositories, without authentication.
- Windows .NET 10 applications actually distributed as a single self-contained single-file EXE, installed in a writable local NTFS folder.
- Searching the latest stable release, consented download, replacement of the EXE and its restart.
- Graphical or console applications, independently of their UI framework.

## Out of scope

- ZIP archives, multi-file distributions, installers, private repositories, other platforms and prerelease channels — and any generic mechanism prepared for them.
- Application lifecycle, application data, and compatibility of the binaries the application publishes.
- Signing infrastructure, key management and Authenticode validation; the V1 trusts the GitHub publishing channel combined with the mandatory SHA-256 integrity check.
- Automatic rollback, startup validation of the new version, resumption of an interrupted installation, resident services and daemons.

## Stable functional characteristics

- Checks are manual or bounded by a single `CheckInterval` parameter (7-day default); the first launch checks immediately; a failed check never blocks the host.
- Only a stable release strictly newer than the current version, with the exact configured asset present, qualifies; comparison uses `System.Version`.
- No binary download without explicit user consent; no in-place replacement while running; no forced shutdown.
- Replacement goes through an auxiliary copy of the current EXE, bounded waits, a named mutex, and a single backup of the old EXE kept for manual restore.
- Only normal user rights: no elevation, no service, no external script; business files are never touched.
- Network, disk, antivirus and concurrency errors never crash the host and never produce a false success report.

## Glossary

- **Host application** — the application integrating the library.
- **Auxiliary process** — temporary copy of the current EXE, launched with the reserved argument `--od-update-apply`, which performs the replacement after the host has exited and restarts the installed EXE.
- **Working folder** — unique folder created next to the current EXE, on the same volume, holding the auxiliary copy, the new binary and the handoff facts.
- **Asset** — the EXE file attached to the GitHub release, whose name is configured by the application (`AssetName`) and stable across releases.
- **Release** — a GitHub release designated as the latest one; only stable releases qualify.
- **Check** — a `CheckAsync` call producing `NotDue`, `UpToDate`, `UpdateAvailable` or `Failed`.
- **Update candidate** — the `UpdateInfo` produced by the library and reused as-is by `InstallAsync`.
- **Handoff** — the passage from the running host to the auxiliary process and back to the new version.
