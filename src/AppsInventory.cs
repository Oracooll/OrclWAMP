using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OrclWAMP
{
    // Only selected names and numeric preferences. Do not copy connection profiles, host keys, passwords,
    // shell commands, network locations, extension code, cookies, mail stores or environment values.
    internal static class AppsInventory
    {
        public static AppConfigDef FileConfig(string id,string name,string en,string bg,string process,params string[] files)
        {
            var d = new AppConfigDef { Id = id, Name = name, Description = Lang.IsBg ? bg : en,
                Sensitive = true, RunsCode = true, Processes = new[] {process} };
            foreach (var f in files) d.Paths.Add(("APPDATA",f,false));
            return d;
        }

        public static AppConfigDef Report(string id,string name,string en,string bg)
        {
            return new AppConfigDef { Id = id, Name = name, Description = (Lang.IsBg ? "Справка в Документи · " + bg : "Report in Documents · " + en),
                Report = true, Sensitive = true, Paths = { ("DOCUMENTS", @"OrclWAMP\" + id + ".txt",false) } };
        }
        public static string[] Read(string id)
        {
            var lines = new List<string>();
            void Add(string name)
            {
                if (!string.IsNullOrWhiteSpace(name) && !name.Any(char.IsControl) && name.Length <= 500 && lines.Count < 5000)
                    lines.Add(name);
            }
            void Keys(string path,bool values = false)
            {
                using(var k = Registry.CurrentUser.OpenSubKey(path))
                    if (k != null) foreach (var n in values ? k.GetValueNames() : k.GetSubKeyNames()) Add(n);
            }
            void Numbers(string path,params string[] keys)
            {
                using(var k = Registry.CurrentUser.OpenSubKey(path))
                    if (k != null) foreach (var n in keys)
                        if (k.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is int v) Add(n + " = " + v);
            }
            try
            {
                switch (id)
                {
                    case "putty": Keys(@"Software\SimonTatham\PuTTY\Sessions"); break;
                    case "winscp": Keys(@"Software\Martin Prikryl\WinSCP 2\Sessions"); break;
                    case "drives": Keys("Network"); break;
                    case "printers": Keys(@"Software\Microsoft\Windows NT\CurrentVersion\Devices",true); break;
                    case "environment": Keys("Environment",true); break;
                    case "7zip":
                        Numbers(@"Software\7-Zip\FM","ShowDots","ShowRealFileIcons","ShowSystemMenu","SingleClick","FullRow","ShowGrid","ShowSelection","ShowInfoPanel","ShowToolbar","ShowStatusBar","ShowHidden");
                        Numbers(@"Software\7-Zip\Options","CascadedMenu","ContextMenu","MenuIcons"); break;
                    case "explorer":
                        Numbers(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Hidden","HideFileExt","ShowSuperHidden","LaunchTo","SeparateProcess","ShowSyncProviderNotifications","ShowStatusBar"); break;
                    case "thunderbird":
                        var profiles = Path.Combine(AppConfigs.Resolve("APPDATA"),@"Thunderbird\Profiles");
                        if (Directory.Exists(profiles))
                            foreach (var p in Directory.EnumerateDirectories(profiles)) Add(Path.GetFileName(p));
                        break;
                    case "extensions":
                        foreach (var browser in new[] { @"Google\Chrome", @"Microsoft\Edge", @"BraveSoftware\Brave-Browser" })
                        {
                            var folder = Path.Combine(AppConfigs.Resolve("LOCALAPPDATA"),browser,@"User Data\Default\Extensions");
                            if (Directory.Exists(folder))
                                foreach(var path in Directory.EnumerateDirectories(folder))
                                    if (Regex.IsMatch(Path.GetFileName(path),@"\A[a-p]{32}\z")) Add(Path.GetFileName(browser)+"   "+Path.GetFileName(path));
                        }
                        break;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
            return lines.OrderBy(n => n,StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}
