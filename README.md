<img src="assets/logo.png" width="64" align="left" alt="OrclWAMP logo">

# OrclWAMP 1.7.000

Move applications, selected settings and personal folders to another Windows PC. Keep applications updated and save incremental folder backups from the same portable executable.

[**Download OrclWAMP.exe**](https://github.com/Oracooll/OrclWAMP/releases/download/v1.7.000/OrclWAMP.exe) · [Website](https://oracooll.github.io/OrclWAMP/) · [Български](https://oracooll.github.io/OrclWAMP/#bg) · [Release history](CHANGELOG.md)

![Compact WPF Ribbon and scanner in dark mode](docs/Scanner-Dark-en.png)

[Light theme](docs/Scanner-Light-en.png) · [Bulgarian dark theme](docs/Scanner-Dark-bg.png) · [Five review rounds](docs/RibbonReview.md)

**New in 1.7.000** — The WPF scanner stays open while you work on a package, check updates or browse backups. Search commands with Alt+Q. Use Ctrl+F1 to collapse the Ribbon, Ctrl+Tab or Ctrl+Shift+Tab to switch tabs and Ctrl+W to close a tool. The scanner stays pinned.

Use F5 in the scanner to rescan, Ctrl+F to filter and Ctrl+S to save a profile. Open the dashboard under **Tools → Dashboard** or run /dashboard. Switching languages updates the Ribbon and scanner immediately. Reopen other tools to refresh their labels.

Windows 10 or 11 with .NET Framework 4.8. No separate OrclWAMP installer. App downloads use winget and generally require internet access. Some installers prompt for administrator rights or require a restart.

## Moving to another PC

1. **Start on the old PC.** Select apps in the scanner and choose **Home → Create package** or open the assistant with Ctrl+N. Scan installed apps, search the winget catalogue or open a JSON profile. Review uncertain matches and manual applications.
2. **Choose what travels.** Select Windows preferences, application configurations and personal folders. The wizard also supports settings-only packages. Check the estimated size, destination and log for skipped items.
3. **Carry the complete folder.** The package includes the executable, manifest, checksum index, selected data, manual app checklist and fallback scripts. Replacing a valid existing package retains the previous folder alongside it. Plan for space for both.
4. **Open the package on the destination PC.** Launch its OrclWAMP.exe or press Ctrl+O in a separate trusted copy. Review the dry run. Choose apps, personal files or settings. Pause between apps, retry failures or reopen the same manifest to review a pending queue.
5. **Verify the result.** Test applications and inspect the copied files before retiring the old PC. The default file conflict policy keeps both copies. Supported Windows and application preferences include backup and undo.

![Seven-step migration assistant](docs/Wizard-en.png)

### What moves

| Area | Coverage |
|---|---|
| Applications | winget and Microsoft Store package IDs, optional exact versions, manual-install checklist |
| Windows | Supported user preferences including touchpad, mouse, keyboard, wallpaper and Explorer options |
| App data | Selected browser bookmarks, Windows Terminal, VS Code, Notepad++, file managers and other supported configurations |
| Protected choices | Wi-Fi credentials, SSH keys and opt-in configuration files such as VLC, OBS global preferences, Everything and FileZilla filters/layout |
| Reference reports | PuTTY and WinSCP session names, Thunderbird profiles, selected Explorer and 7-Zip preferences, printer names, drive letters, environment variable names and browser extension IDs |
| Personal files | Selected known and custom folders. Check that cloud files are available locally. Links and cloud placeholders may be skipped. |

Reference reports help you reconfigure the new PC manually. Licences, Windows PINs, default apps, taskbar pins and hardware-specific settings may require separate setup.

## Protection and backups

**Use only trusted packages.** SHA-256 checksums detect changes to indexed files. They cannot establish who created a package. Legacy packages without an index remain readable.

A password in the wizard covers the selected sensitive entries. For a password-protected copy of the complete migration payload, open **Tools → Package protection** and create a separate **.owa** archive outside the package. Keep the original folder private. Extract to a trusted location before restoring. Passwords cannot be recovered.

**Backups** stores versioned folder contents in OrclWAMP-Snapshots. Only new content is copied. Compare versions and extract files to another folder. Use a separate destination per source. Set retention from 1 to 365 versions and optionally schedule daily, weekly or monthly runs. Keep the executable in place. **Folder snapshots are unencrypted.**

![Incremental backups and schedules](docs/BackupWindow-en.png)

## Everyday use

- **Applications** searches the winget catalogue, shows versions, manages favourites and supports batch install, update, reinstall and uninstall. Review the confirmation before removing anything.
- **Updates** (Ctrl+U) lists available versions. Choose weekly exclusions and runtime preferences. Scheduled tasks run while signed in under your user account.
- **Diagnostics** checks winget sources and OrclWAMP releases, shows recent activity and exports system reports. Logs may contain personal information and stay separate from the diagnostic export.
- Use **EN / BG** and the theme buttons at the top of the scanner. The dashboard also includes Preferences.

The primary interface uses WPF. The optional classic scanner, advanced restore, elevated or unattended workflows and tray integration still use Windows Forms. Choose **Advanced** for repair, administrator options and the combined migration report.

## Български

Изберете **BG** горе вдясно. Маркирайте приложенията в таблицата и изберете **Създаване на пакет за миграция**. С Ctrl+N можете да продължите с помощника. Предишното табло е в **Инструменти → Общ преглед**. Прехвърлете цялата папка и отворете OrclWAMP.exe на новия компютър. Проверете списъка и използвайте **Пробен преглед** преди инсталиране.

За криптирано копие на целия пакет използвайте **Инструменти → Защита на пакета**. Паролата в помощника защитава само чувствителните записи. Архивите на папки по график не са шифровани.

![Начален екран на български](docs/Scanner-Light-bg.png)

## Command line

~~~text
OrclWAMP.exe                         WPF scanner or adjacent migration package
OrclWAMP.exe /dashboard              Open the dashboard tab
OrclWAMP.exe /wizard                 Open the seven-step migration assistant
OrclWAMP.exe /scan                   Scan this PC in WPF
OrclWAMP.exe /classic                Open the compatibility scanner
OrclWAMP.exe /restore [file]         Open a package or profile
OrclWAMP.exe /restore /unattended    Run the unattended restore workflow
OrclWAMP.exe /package <folder>       Write a migration package without UI
OrclWAMP.exe /csv <file>             Export an application list
OrclWAMP.exe /upgrade                Review application updates
OrclWAMP.exe /upgrade /unattended    Apply eligible updates using saved rules
OrclWAMP.exe /snapshot               Run the configured folder backup
OrclWAMP.exe /verify <manifest>      Check an indexed package
OrclWAMP.exe /diagnostics [file]     Show diagnostics or write JSON, CSV, HTML or ZIP
~~~

Verification returns 0 for an indexed package that passed, 1 for an error and 3 for a legacy package without an index. CLI diagnostic exports require a new filename.

## Build and verification

Run **./build.ps1** from PowerShell on Windows with recent Visual Studio Build Tools or point ORCLWAMP_CSC at Roslyn csc.exe. The build produces **bin/OrclWAMP.exe**. In the local OrclWAMP-src layout it also copies the executable to the parent folder. GitHub Actions builds main and tagged releases.

[Verification and known test limits](docs/Review.md) · [Application checks](docs/apps-audit.md) · [Backup checks](docs/BackupAudit.md) · [MIT licence](LICENSE)
