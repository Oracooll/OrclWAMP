using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using static OrclWAMP.Lang;

[assembly: AssemblyTitle("OrclWAMP")]
[assembly: AssemblyDescription("Oracooll Winget App Migration Program")]
[assembly: AssemblyCompany("Oracooll")]
[assembly: AssemblyProduct("OrclWAMP - Oracooll Winget App Migration Program")]
[assembly: AssemblyCopyright("Copyright © Oracooll 2026 - MIT License")]
[assembly: AssemblyVersion("1.7.0.0")]
[assembly: AssemblyFileVersion("1.7.0.0")]
[assembly: AssemblyInformationalVersion("1.7.000")]
[assembly: ComVisible(false)]
// Opts into .NET 4.8 behaviour (e.g. long path support when copying personal files).
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace OrclWAMP
{
    internal sealed class Options
    {
        public bool Restore, Scan, Unattended, Elevated, Help, Upgrade;
        public string ManifestPath, CsvPath, PackageDir, LauncherSid;
        public string Error;

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                var a = args[i];
                string key = a.TrimStart('/', '-').ToLowerInvariant();
                bool isSwitch = a.StartsWith("/") || a.StartsWith("-");
                string Next() => i + 1 < args.Length && !args[i + 1].StartsWith("/") && !args[i + 1].StartsWith("-") ? args[++i] : null;

                if (!isSwitch) { o.ManifestPath = a; o.Restore = true; continue; }
                switch (key)
                {
                    case "restore": o.Restore = true; o.ManifestPath = Next() ?? o.ManifestPath; break;
                    case "scan": o.Scan = true; break;
                    case "upgrade": case "updates": o.Upgrade = true; break;
                    case "unattended": case "auto": case "quiet": o.Unattended = true; break;
                    case "elevated": o.Elevated = true; break;
                    case "launcher": o.LauncherSid = Next(); break;
                    case "csv": o.CsvPath = Next(); if (o.CsvPath == null) o.Error = T("/csv needs a file name."); break;
                    case "package": o.PackageDir = Next(); if (o.PackageDir == null) o.Error = T("/package needs a folder."); break;
                    case "?": case "h": case "help": o.Help = true; break;
                    default: o.Error = F("Unknown option: {0}", a); break;
                }
            }
            return o;
        }

        public static string HelpText =>
            "OrclWAMP - Oracooll Winget App Migration Program\r\n\r\n" +
            "OrclWAMP.exe                       " + Desktop.L("Scan this PC or restore an adjacent package","Сканиране или пакет до програмата") + "\r\n" +
            "OrclWAMP.exe /dashboard            " + Desktop.L("Open the overview","Отвори общия преглед") + "\r\n" +
            "OrclWAMP.exe /wizard               " + Desktop.L("Open migration assistant","Отвори помощника за миграция") + "\r\n" +
            "OrclWAMP.exe /diagnostics [file]   " + Desktop.L("View or save a system report","Преглед или запис на системен отчет") + "\r\n" +
            "OrclWAMP.exe /verify <manifest>    " + Desktop.L("Check package integrity","Провери целостта на пакета") + "\r\n" +
            "OrclWAMP.exe /snapshot             " + Desktop.L("Run configured folder snapshot","Изпълни настроеното архивиране") + "\r\n" +
            "OrclWAMP.exe /scan                 " + T("Always open the scanner") + "\r\n" +
            "OrclWAMP.exe /restore [file]       " + T("Install apps from a migration package") + "\r\n" +
            "OrclWAMP.exe /restore /unattended  " + T("Install everything without asking") + "\r\n" +
            "OrclWAMP.exe /package <folder>     " + T("Scan and write a migration package without UI") + "\r\n" +
            "OrclWAMP.exe /csv <file>           " + T("Scan and save the app list as CSV without UI") + "\r\n" +
            "OrclWAMP.exe /upgrade              " + T("Show app updates for this PC") + "\r\n" +
            "OrclWAMP.exe /upgrade /unattended  " + T("Update apps without asking (tray icon, log in %LOCALAPPDATA%\\OrclWAMP\\logs)") + "\r\n";
    }

    internal static class Program
    {
        public const string AppName = "OrclWAMP";
        public const string ManifestFileName = "OrclWAMP-packages.json";
        public const string RepoUrl = "https://github.com/Oracooll/OrclWAMP";

        public static string AppDir => Path.GetDirectoryName(Application.ExecutablePath);
        public const string VersionText = "1.7.000";

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        static void StartPage(Func<ClassicDialog> page)
        {
            var app=new System.Windows.Application();
            var shell=new ClassicWindow(false);
            shell.Loaded+=(s,e)=>shell.ShowPage(page());
            app.Run(shell);
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ShowError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);

            CleanTemp();
            if(args.Length==1 && args[0].Equals("/dashboard",StringComparison.OrdinalIgnoreCase)){
                StartPage(()=>new Dashboard());return 0;
            }
            if(args.Length==1 && args[0].Equals("/classic",StringComparison.OrdinalIgnoreCase)){
                Application.Run(new MainForm());return 0;
            }
            if(args.Length>0 && args[0].Equals("/diagnostics",StringComparison.OrdinalIgnoreCase)){
                if(args.Length==2)return Diagnostics.Report(args[1]);
                if(args.Length!=1)return 2;
                StartPage(()=>new Diagnostics());return 0;
            }
            if(args.Length==2 && args[0].Equals("/verify",StringComparison.OrdinalIgnoreCase)){
                try{Integrity.Verify(args[1]);return Manifest.Load(args[1]).Indexed?0:3;}catch{return 1;}
            }
            if(args.Length==1 && args[0].Equals("/wizard",StringComparison.OrdinalIgnoreCase)){
                StartPage(()=>new Wizard());return 0;
            }
            if(args.Length==1 && string.Equals(args[0],"/snapshot",StringComparison.OrdinalIgnoreCase)) return BackupStore.RunScheduled();
            var o = Options.Parse(args);
            if (o.Error != null) { MessageBox.Show(o.Error + "\r\n\r\n" + Options.HelpText, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); return 2; }
            if (o.Help) { MessageBox.Show(Options.HelpText, AppName, MessageBoxButtons.OK, MessageBoxIcon.Information); return 0; }

            if (o.CsvPath != null || o.PackageDir != null) return Headless(o);
            if (o.Upgrade && o.Unattended) { _quiet = true; return AppUpdater.RunUnattended(); }
            if (o.Upgrade) { StartPage(()=>new UpgradeWindow()); return 0; }

            string manifest = o.ManifestPath;
            if (manifest == null && !o.Scan)
            {
                var candidate = Path.Combine(AppDir, ManifestFileName);
                if (File.Exists(candidate)) manifest = candidate;
            }
            if (manifest == null && o.Restore)
            {
                using (var dlg = new OpenFileDialog { Title = T("Open migration package"), Filter = T("OrclWAMP package (*.json)|*.json|All files|*.*") })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return 0;
                    manifest = dlg.FileName;
                }
            }

            if (manifest != null)
            {
                Manifest m;
                try { Integrity.Verify(manifest); m = Manifest.Load(manifest); }
                catch (Exception ex)
                {
                    MessageBox.Show(T("Could not read the package file:") + "\r\n" + manifest + "\r\n\r\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                if(!o.Unattended && !o.Elevated){StartPage(()=>new RestoreWindow(m,Path.GetFullPath(manifest)));return 0;}
                var form = new RestoreForm(m, Path.GetFullPath(manifest), o.Unattended, o.Elevated, o.LauncherSid);
                Application.Run(form);
                return form.ExitCode;
            }
            else
            {
                new System.Windows.Application().Run(new ClassicWindow(true));

            }
            return 0;
        }

        /// <summary>/csv and /package: scan without showing a window (for scripts / IT use).</summary>
        static int Headless(Options o)
        {
            try
            {
                if (!Winget.IsAvailable) return 3;
                var entries = Scanner.ScanAsync(null, CancellationToken.None).GetAwaiter().GetResult();
                if (o.CsvPath != null) PackageWriter.WriteCsv(Path.GetFullPath(o.CsvPath), entries);
                if (o.PackageDir != null)
                {
                    var m = MainForm.BuildManifest(entries, false, false, false, Manifest.DefaultTimeout);
                    PackageWriter.Write(Path.Combine(Path.GetFullPath(o.PackageDir), PackageWriter.FolderName), m, Application.ExecutablePath,
                        new PackageWriter.Options { SettingsIds = WinSettings.DefaultIds.ToList(), AppConfigIds = AppConfigs.Detect().Where(d => !d.Sensitive).Select(d => d.Id).ToList() });
                }
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "OrclWAMP-error.log"), ex.ToString()); } catch { }
                return 1;
            }
        }

        /// <summary>Removes decrypted leftovers (e.g. after a crash) older than a day from %LOCALAPPDATA%\OrclWAMP\tmp.</summary>
        static void CleanTemp()
        {
            try
            {
                var tmp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrclWAMP", "tmp");
                if (!Directory.Exists(tmp)) return;
                foreach (var d in Directory.GetDirectories(tmp))
                    if ((DateTime.Now - Directory.GetCreationTime(d)).TotalHours > 24)
                        try { Directory.Delete(d, true); } catch { }
            }
            catch { }
        }

        static int _showingError;
        static bool _quiet; // unattended updates: nobody is waiting for a message box
        static void ShowError(Exception ex)
        {
            if (ex == null) return;
            if (_quiet)
            {
                try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "OrclWAMP-error.log"), DateTime.Now + "  " + ex + "\r\n"); } catch { }
                return;
            }
            if (Interlocked.Exchange(ref _showingError, 1) == 1) return;
            try { MessageBox.Show(T("Unexpected error:") + "\r\n\r\n" + ex.Message + "\r\n\r\n" + ex.GetType().Name, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { _showingError = 0; }
        }
    }
}
