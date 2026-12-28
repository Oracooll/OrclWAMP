# OrclWAMP 1.6.000 verification

The patch reviews combine source inspection, focused tests and WPF rendering. They are not five independent end-to-end migration runs. See the [application review](apps-audit.md) for patches 001, 002, 004–006 and 010 and the [backup review](BackupAudit.md) for 007–009.

## 1.5.003 migration assistant

1. **Navigation.** Walked forward and back through all seven views in both languages and preserved choices when scanning again.
2. **Protected settings.** Required matching nonblank passwords for sensitive entries and cleared both boxes after writing.
3. **Folder selection.** Rejected nested destinations, duplicate sources and drive roots. Added reminders for inaccessible files and FAT volume limits.
4. **Cancellation.** Checked cancellation after measurement and before publishing the package. Writing now stages output separately.
5. **Preview.** Split manual and installable counts and displayed the assumed transfer rate for the estimate.

## Final integrated review

1. **Build and routing.** Built the .NET Framework 4.8 Windows executable using Roslyn. Started and closed the dashboard, wizard and diagnostics as separate processes. All returned zero.
2. **Language and layout.** Rendered nine WPF windows in English/dark and Bulgarian/light, including compact dashboard checks. Published captures replace the local computer name with WORKSTATION.
3. **Selections and application actions.** Ran the application tests for matching, schedules, protected items, manual downloads and command construction. No installers ran.
4. **Personal files.** Tested Unicode names, equal-size conflicts with identical timestamps, actual identical content, replacement, skipping, recursive targets, preservation of unrelated temporary files and spreadsheet-safe CSV output.
5. **Integrity and recovery.** Exercised changed and missing files, legacy manifests, bad archive passwords, partial archives and interrupted queues. Tested failed package publication and rollback.
6. **Snapshot lifecycle.** Tested storage reuse, comparison, extraction, corrupt data and retention. Checked scheduler XML independently of the weekly update job.
7. **Reports and distribution.** Invoked the CLI for JSON, HTML, CSV and ZIP, checked no-clobber behavior and verified the archive members. Confirmed legacy and missing-manifest exit codes. Reviewed the GitHub build and release steps.

## Reproduce

Run from the repository root on Windows with .NET Framework 4.8 and Visual Studio Build Tools or set ORCLWAMP_CSC to the path of a recent Roslyn csc.exe.

~~~powershell
./build.ps1
./tools/RunTests.ps1 AppsTests
./tools/RunTests.ps1 FileTests
./tools/RunTests.ps1 BackupAudit
powershell.exe -STA -NoProfile -File tools/DesktopAudit.ps1 bin/OrclWAMP.exe bin bg
powershell.exe -STA -NoProfile -File tools/DesktopAudit.ps1 bin/OrclWAMP.exe bin en
~~~

Use a clean test profile for screenshot generation. The desktop audit renders controls without launching a scan. The backup harness reads a small Windows preference sample and writes to temporary folders.

## Remaining live checks

A disposable Windows 10 machine, real installers, elevation, forced reboots, registered schedule execution, physical USB interruption, network shares and a complete transfer between two PCs were outside the executed tests. The checks cannot establish the absence of all bugs.
