# Restore the previous version

1. Close the app and any update process it launched.
2. Keep the failing EXE under a different name if you need it for diagnosis.
3. In the installation folder, open the updater's `.odu-<id>` directory. The regular backup is `<local-exe-name>.od-backup`. For an interrupted replacement, read the reported paths first. The attempt may contain a newer recovery copy named `previous.od-backup`.
4. Copy the appropriate recovery file to the original EXE path and name.
5. Start the restored app.

Older builds may have stored the backup in an `OD.GitHubUpdater-<hash>` directory. The updater leaves those files available for manual recovery.

A normal successful update retains a single current backup. Incomplete attempts keep recovery files in place. If the diagnostic reports that the on-disk state is uncertain, inspect the files and versions before choosing a recovery copy. The restoration procedure works only on the application EXE.
