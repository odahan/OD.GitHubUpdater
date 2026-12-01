# Manual restore

> Before working on this lot, read the repository root `SAW-Bootstrap-Readme.md`.

The library keeps the previous EXE as a non-executable backup next to the installed
application, inside the working folder named `OD.GitHubUpdater-<hash>`. If a new version fails
to start, V1 does not roll back automatically: restore the previous version manually.

## Procedure

1. Close the application (and any auxiliary update process that may still be running).
2. If needed, keep the failing EXE for diagnosis (rename it rather than delete it).
3. Locate the backup in the working folder next to the installed EXE:
   - backup file: `<application-name>.od-backup`
   - working folder: `OD.GitHubUpdater-<hash>/`
4. Copy or rename the backup to the original EXE name, replacing the failing EXE.
5. Relaunch the application.

## Notes

- The backup is a plain copy of the previous EXE; it is not executable under its backup name,
  which prevents accidental launches.
- The library never restores application data and never touches business files.
- The last successful replacement keeps its backup; the next successful replacement overwrites
  that single backup in the same working folder.
