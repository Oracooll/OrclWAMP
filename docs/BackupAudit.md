# Backup and restore review

Run `tools\BackupAudit.ps1` from PowerShell with Roslyn installed or a local compiler in `bin\compiler\tasks\net472`. It compiles an isolated test executable and uses a unique temporary directory for synthetic files and a read-only capture of the current user's mouse preferences. It removes the temporary files afterwards. The harness must be run against the integrated source containing all three patches and the WPF restore window.

## 1.5.007

1. **Compatibility.** Read an older unindexed manifest. Confirm that sealing a package writes a copy with creator metadata without changing the saved profile object. Reject unsupported format versions.
2. **Publication.** Cancel during hashing and check that no finished manifest is left behind. The package writer publishes its manifest last.
3. **Payload validation.** Change and then remove a personal file. Both checks fail. Missing checksum lists also fail for indexed packages. Keep link edits session-only for indexed packages.
4. **Extraction boundaries.** Reject parent components, drive paths, streams, device names, slash-separated paths and trailing periods. Extract into a fresh subfolder with exclusive file creation.
5. **Archive round trip.** Encrypt, authenticate and extract a 400,000-byte Unicode-named file. Check matching SHA-256 values, wrong-password rejection and rejection of a truncated archive.

Plain checksums detect damage. They cannot establish provenance. Use only a trusted executable and trusted migration packages. Password protection creates a separate encrypted copy and leaves the original intact. The optional password for Wi-Fi and SSH material remains independent.

## 1.5.008

1. **Queue scope.** The interactive queue is keyed by manifest SHA-256 in the current user's local application data. Unattended restores do not consume interactive queue state.
2. **Interruption.** Write two pending items, reload and validate both. Reject out-of-range values. Confirm that queue rewrites and final cleanup work.
3. **Controls.** Review pause, cancellation, close and empty selection paths. Disable pause for the last application and guard the preview against concurrent operations.
4. **Dry run.** Instantiate the WPF preview without running installers. Review that arguments come from the same winget builder.
5. **Outcome handling.** Review transient retries, user stop, reboot required and failure handling. Successful, already installed and reboot-required outcomes remove items. Remaining items stay pending. Resume prompts when the same package is opened again.

The queue tracks applications only. It does not roll back third-party installers or resume a partial personal-file transfer. Pinning, restart and timeout preferences are not stored in the queue.

## 1.5.009

1. **Source boundaries.** Reject a destination within the source and reject link traversal. Require a separate store per source and refuse empty backups.
2. **Content reuse.** Verify that identical files share one object. Corrected the snapshot digest extraction after the first runtime test found a timestamp offset error.
3. **Version history.** Compare two inventories, create a third with a retention limit of two and recover both changed and shared content. Prune after publication, leaving unrelated files alone.
4. **Recovery.** Corrupt a shared object and verify extraction fails. Restore only to a new subfolder. Validate snapshot and object digests.
5. **Scheduling.** Generate daily, weekly and monthly XML, checking for the expected trigger, least privilege and `/snapshot`. Instantiate both WPF backup dialogs.

Snapshots are unencrypted. They capture file content and last-write timestamps, omitting empty directories, NTFS permissions and alternate streams. Use a private, accessible destination. Reparse points including some cloud placeholders are unsupported. The store rereads source files and verifies existing objects, even when it copies no new data. An interrupted write can leave an unused object. The last scheduled result appears in the backup window.

## Integration checks

The integrated harness passed, including construction and measurement of the interactive WPF restore window. Static review covered the shared winget arguments, currently installed IDs, explicit agreement confirmation, interruptible retries and delegation to the full migration form. Real installations, elevation, reboot, registration of live tasks, NAS failures, cloud-only files and full-screen interaction were outside this isolated test.

## 1.6.000 final review

1. **Package boundaries.** Reviewed the wizard, scanner and command-line writers. Added central checks that reject source overlap in both directions. Tested both cases and an existing non-package folder with a private file. The file stayed untouched.
2. **Publication and recovery.** Replaced in-place deletion with sibling staging. An existing recognized package is retained in a sibling folder named with a previous suffix and a random identifier. Tested a missing executable during preparation, forced a missing staging directory after relocating an original, and verified the original manifest path and digest after rollback. Successful replacement also preserved the prior digest. Do not remove older copies until the new package has been checked. Abrupt power loss between directory renames may require manually renaming the retained folder.
3. **Application-only restore.** Wrote and verified a one-application fixture, measured the WPF window and reviewed app selection, cancellation, retry and checkpoint flow. No installer ran.
4. **Settings-only restore.** Created and verified a package with mouse preferences and no apps. Measured the empty-app WPF layout. Hid unused install controls, skipped winget checks and repair when there are no winget entries and recorded completed interactive settings or file operations in restore history. No settings were applied.
5. **Compatibility and elevation.** Reviewed the WPF owner and full migration dialog. A modal WinForms dialog now stays alive while awaiting an elevated child, with the original dialog minimized and disabled. This route was reviewed in code only.
6. **Snapshot boundaries.** Required fully qualified paths, normalized trailing separators and allowed shared access to an existing lock for read-only extraction. Reran the relative path, recursive folder, history, corruption and schedule tests. The UI shows the last saved schedule at opening.
7. **Final integration.** Confirmed the verification, snapshot and interactive restore entry points in Program.cs, optimized extraction path traversal and reran the integrated test harness. It exited successfully. Manual verification on a disposable Windows machine remains advisable for UAC, actual installers, scheduled triggers and physical power loss.

## Direct WPF restore routes

The interactive window now offers personal files, Windows settings, application preferences and manual installations as separate actions when the package contains those sections. Advanced opens the compatibility workflow for elevation, repair, combined reports and restart options. An application-only profile does not automatically pick up adjacent settings or files through the new actions. For indexed manifests, changes to manual URLs remain in memory. Each preferences dialog owns a short-lived secret scope. Closing the dialog disposes that scope and clears any temporary Windows settings reference.

The final harness verified the WPF action count for settings-only data, all four sections plus Advanced, and a standalone profile beside unrelated package directories. It also checked that the weekly app updater still generates the upgrade command and round-trips the scheduled day independently from all three snapshot trigger XML variants. No scheduled tasks were registered and no restore changes were applied. These routing checks measure the window and examine the logical controls without opening a desktop dialog or downloading files.
