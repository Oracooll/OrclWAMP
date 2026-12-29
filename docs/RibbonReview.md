# OrclWAMP 1.7.000 · five review rounds

## 1. Navigation and command coverage

Traced the 1.6.002 scanner, profile, package, restore and maintenance entry points. The default WPF window now owns the compact Ribbon and work tabs. The shell also hosts interactive /dashboard, /wizard, /diagnostics, /upgrade and restore pages. System pickers and administrator approval still use Windows dialogs. The compatibility scanner and Advanced restore retain their Windows Forms windows. Headless switches and scheduled jobs keep their existing entry points.

## 2. State and task lifetime

Ran 56 checks in the WPF workspace suite. These include scanner filters, draft reuse, switching and closing tabs, nested pickers, confirming or cancelling an inline request, busy close vetoes, keyboard shortcuts, the five Ribbon sections at a narrow width, live theme changes and a hidden tool. A dry run now belongs to the restore session that requested it. Reopening it constructs a fresh preview. The updater lock rejects recursive acquisition when two tabs share one dispatcher thread.

## 3. Layout and language

Ran 17 scanner checks for each combination of English, Bulgarian, light and dark (68 total). Exercised normal and small sizes. Fixed a WPF logical parent error when rebuilding grouped filter controls after a theme or language change. Checked palette changes on nine secondary views in each of the four combinations. The screenshot script renders the WPF visual tree using sample data and bypasses operational startup handlers. The gallery covers seven views in both languages and both themes.

## 4. Regression checks

The application suite passed 40 checks, the file suite passed 10 and the backup suite passed 48. Together with the workspace and scanner suites, 222 checks passed. Palette and screenshot checks are counted separately.

## 5. Release validation

Built the portable executable with file version 1.7.0.0 and product version 1.7.000. Launched and closed /dashboard, /wizard and /diagnostics with exit code 0. Checked the local web gallery, language switching, theme switching and all 28 image paths.

## Reproduction on Windows

Run the following from the repository root with Roslyn available. Run RibbonAudit after ClassicAudit when generating gallery assets.

~~~powershell
./build.ps1
foreach ($suite in 'WorkspaceTests','AppsTests','FileTests','BackupAudit') {
    ./tools/RunTests.ps1 $suite
}
foreach ($lang in 'bg','en') {
    powershell.exe -STA -NoProfile -File tools/ClassicAudit.ps1 $lang
    foreach ($theme in 'Light','Dark') {
        powershell.exe -STA -NoProfile -File tools/DesktopAudit.ps1 bin/OrclWAMP.exe "bin/$theme" $lang $theme
    }
    powershell.exe -STA -NoProfile -File tools/RibbonAudit.ps1 $lang
}
~~~

## Limits

These tests did not install or remove real applications, perform an elevated migration, restart Windows, register a live scheduled task or restore a production machine. They do not cover every display scale, Windows build or third-party installer. Existing tool tabs retain their original labels until reopened after a language change.
