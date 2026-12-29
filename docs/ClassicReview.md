# OrclWAMP 1.6.001 · five review rounds

1. **Build and routing**. Resolved a name collision with FrameworkElement.Language. Checked that package detection still precedes the default scanner. Kept /wizard, /classic, /upgrade and the unattended routes. Added /dashboard.
2. **Layout**. Rendered English and Bulgarian in both light and dark themes at 1220 × 744 DIPs at 125% and 790 × 580 at 100%. Matched the scanner controls, checkbox accents and theme switcher to the reference. Kept each settings selector and its button together during wrapping.
3. **Selection and profiles**. Tested checkbox binding, filtering, bulk operations on visible rows, sorting, manual and system filters, profile reload, timeout validation and theme rebuilds. Confirmed that the assistant uses an independent copy of the selection.
4. **Regression**. Reran 40 app tests, 10 personal file tests and 48 backup/restore checks. Rendered the previous dashboard, wizard, diagnostics, app manager, package protection, snapshots, updates, weekly schedule and search in both languages.
5. **Executable and release**. Launched and closed /scan, /dashboard and /wizard from the compiled executable. All returned 0. Closing the scanner during work now requests cancellation and waits for cleanup. Repeated the scanner checks and regression suites on the release build.

Run from the repository root with Windows PowerShell for the WPF captures. The screenshot fixture uses sample app names and versions. No local inventory is published.

~~~powershell
./build.ps1
powershell.exe -STA -NoProfile -File tools/ClassicAudit.ps1 bg
powershell.exe -STA -NoProfile -File tools/ClassicAudit.ps1 en
./tools/RunTests.ps1 AppsTests
./tools/RunTests.ps1 FileTests
./tools/RunTests.ps1 BackupAudit
~~~

These checks do not simulate a complete move between physical PCs, run installers, elevate permissions, register tasks, restart Windows or test every DPI and OS combination. See also [1.6.000 verification](Review.md).
