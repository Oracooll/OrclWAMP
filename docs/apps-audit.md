# Application and settings review

These are focused review passes. Each pass covers a different failure mode. The checks include code inspection and a subset of repeatable STA smoke tests. Run `tools/AppsTests.ps1` from Windows PowerShell with Roslyn installed or set `ORCLWAMP_CSC` to csc.exe. It builds a separate temporary executable with an alternate entry point and leaves the release binary untouched.

## 1.5.001 · Dashboard

1. Traced startup with no arguments, explicit scanner and adjacent migration package. Confirmed separate routes.
2. Followed package, restore and saved profile shortcuts. Flagged ambiguous profile wording. Confirmed the next revision explicitly offers restoration.
3. Inspected missing-file handling. Requested a check on click, avoiding network I/O on startup. Verified the change in 002.
4. Reviewed repeat scans, window closure and rebuilding Home. Identified lost inventory text and verified preservation in 002.
5. Reviewed dark sidebar hover contrast. The custom button template in 002 keeps the foreground readable.

## 1.5.002 · Appearance and navigation

1. Checked dashboard size persistence and work-area limits. Maximized dimensions are excluded.
2. Checked scanner column defaults, malformed preference handling and range limits. Stored widths convert through the existing DPI helper.
3. Followed language and theme changes, including expert-mode visibility and keyboard shortcuts.
4. Flagged repeated window launches when holding a shortcut. Recommended ignoring repeated key events.
5. Reviewed failed preference writes. A failed geometry save may still lose customization between runs.

## 1.5.004 · Matching

1. Reviewed duplicate rows and category labels. Fixed a branch that replaced Windows component notes with manual-install guidance.
2. Tested short names, alias normalization and conflicting x86/x64 indications. Architecture comes from names only.
3. Rejected incomplete IDs and malformed tokens. Kept publisher prefix matching explicitly labelled as a hint.
4. Tested duplicate candidates and stale preferences. A prior choice must match a returned source and ID. Suggestions still require confirmation.
5. Constructed the WPF match dialog in STA. Reviewed mutually exclusive checkboxes and cancellation before saving.

## 1.5.005 · Application manager

1. Fed synthetic winget columns through the parser. Verified duplicate folding and exclusion of truncated identifiers.
2. Checked all four action command builders for exact ID and source. Reinstall rejects unknown versions.
3. Reviewed selection, operation-specific confirmation and the post-operation list reset. Favourites cannot directly uninstall.
4. Traced mutual exclusion with scheduled updates and cancellation between packages. A timed-out process or restart requirement stops the queue.
5. Created the WPF manager in STA. Checked per-user favourites, history paths and handling of unreadable settings. Actual installation depends on local winget and package capabilities.

## 1.5.006 · Application preferences

1. Verified unique catalogue IDs and fixed paths. The four added file configurations use explicit file names.
2. Checked the nine inventory reports. They contain selected names, IDs or numeric settings for manual reference in Documents. They do not configure the destination PC.
3. Verified all thirteen entries require explicit selection and a protected package. Only catalogue metadata is merged into the public index.
4. Deduplicated captured IDs and loaded path indices. Made backup directory names unique and retained Undo data after partial failure.
5. Constructed both WPF configuration windows. Corrected reporting of skipped entries and stopped applying when the protected-data prompt is cancelled.

## 1.5.010 · Updates and diagnostics

1. Checked report privacy. Export uses fixed fields, omitting raw command output and log contents.
2. Reviewed CSV quoting, HTML escaping and ZIP entry names. Identified the CLI overwrite race during probing. Verified the revised File.Move publication step.
3. Reviewed the timeout, cancellation and source-detection paths. CDN detection remains a text hint about configured sources, not a connectivity test.
4. Tested update row state under missing rules, automatic inclusion, manual overrides, changed exclusions and completed operations. Checked grid layout with a synthetic row.
5. Reviewed close-while-busy, progress, retry, weekly scheduling and update history. The queue retains the shared updater mutex and reports unattempted rows in the skipped count.

## 1.6.000 · Final review

1. Rechecked integration from the native dashboard, command line and classic scanner. Both interactive update entry points use UpgradeWindow. Unattended updates retain the tray application.
2. Rechecked WPF owner interoperability with existing WinForms callers. Dialog adapters preserve the original result and disposal contracts.
3. Verified weekday conversions for all seven days, 24 hours and 60 minute choices. Toggling the schedule controls enables and disables the time fields.
4. Reviewed task read failures, session-user checks and save errors. Updated local task state after a successful scheduler operation even if the separate runtime preference fails to save.
5. Tested Wi-Fi exclusion for unprotected packages, bulk selection, clearing, explicit protected selection and creation of the settings restore view. Cleared the temporary secrets reference after apply.
6. Tested empty and legacy passwords, minimum length, case-sensitive confirmation and successful entry. Masked input uses PasswordBox. The temporary revealed field disables undo and both fields clear on exit.
7. Rebuilt the complete source tree with the test entry point. All 34 initial checks passed.
8. Migrated catalogue search. Checked incomplete and duplicate rows, winget and Store source mapping, and opening without adding anything. Replaced list refreshes with per-row change notifications to preserve selection.
9. Migrated manual downloads and link editing. Checked display order, default ticks, rejection of a file URI, recognition of a synthetic HTTPS URL, context actions and offscreen table layout. Editing a link invalidates stale downloaded-file associations. Cancellation is checked between browser pages.
10. The full harness reports 40 checks. It covers constructors and offscreen layout. It does not exercise live installers or downloads, modify scheduler tasks, apply real profiles, restart Explorer, or verify every Windows build and DPI configuration.
