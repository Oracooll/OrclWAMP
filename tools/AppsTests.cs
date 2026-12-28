using System;
using System.Collections.Generic;
using System.Linq;
namespace OrclWAMP
{
    internal static class AppsTests
    {
        static void Check(bool ok,string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("OK " + name);
        }
        [STAThread]
        static void Main()
        {
            var e = new AppEntry { Name = "VS Code (x64)", Publisher = "Microsoft Corporation" };
            var row = new TableParser.Row { Name = "Microsoft Visual Studio Code", Id = "Microsoft.VisualStudioCode", Source = "winget" };
            var rows = new[] { row,row,new TableParser.Row { Name = "Visual Studio Code (x86)", Id = "Vendor.X86", Source = "winget" } };
            var m = Scanner.Candidates(e,rows,"winget|Microsoft.VisualStudioCode").Single();
            Check(m.Unique && m.Prior && m.PublisherHint,"alias, dedupe, architecture, preference, publisher hint");
            Check(!Scanner.Candidates(e,rows,"other|Microsoft.VisualStudioCode").Single().Prior,"stale choice");
            Check(!Scanner.SafeId("A…") && !Scanner.SafeId("--foo") && !Scanner.SafeId("A\n") && Scanner.SafeId("7zip.7zip"),"ids");
            var entries = Scanner.Build(new List<TableParser.Row> { new TableParser.Row { Name="KB123",Id="win" }, new TableParser.Row { Name="Other",Id="test" } },new Dictionary<string, PackageRef>());
            Check(entries[0].Note.StartsWith("Windows") && entries[1].Note.StartsWith("Not"),"category notes");
            using(var win = new MatchesForm(new List<Scanner.WingetMatch>{m})) Check(win.Content != null,"match window");
            var item = AppsWindow.Parse("Name      Id            Version    Source\n------------------------------------------\nTest      A.B           1.0        winget\nTest      a.b           1.0        winget\nBad       Bad…          2.0        winget").Single();
            Check(item.Id == "A.B" && item.Version == "1.0","table");
            foreach (AppsWindow.ActionKind kind in Enum.GetValues(typeof(AppsWindow.ActionKind)))
            {
                string cmd = AppsWindow.Command(kind,item);
                Check(cmd.Contains("--exact") && cmd.Contains("--source") && cmd.Contains("\"A.B\""),kind.ToString());
            }
            item.Version = "Unknown";
            try { AppsWindow.Command(AppsWindow.ActionKind.Reinstall,item); throw new Exception("unverified reinstall"); } catch(InvalidOperationException) {}
            Check(new AppsWindow().Content != null,"manager window");
            using (var search = new SearchForm())
            {
                var hits = SearchForm.Parse("Name      Id            Version    Source\n------------------------------------------\nTest      A.B           1.0        winget\nTest      a.b           1.0        winget\nBad       Bad…          2.0        winget\nStore     9STORE        3.0        msstore",out var hidden);
                Check(hidden == 2 && hits.Count == 2 && hits.All(x => !x.Tick),"filtered search table");
                Check(hits[0].ToEntry().Category == AppCategory.Winget && hits[1].ToEntry().Category == AppCategory.Store,"source mapping");
                Check(search.Result.Count == 0 && search.Content != null,"search opens without committing");
            }
            using (var manual = new ManualAppsForm(new[]{
                new ManualApp { Name = "Example B",DownloadUrl = "https://example.invalid/test.exe" },
                new ManualApp { Name = "Example A",DownloadUrl = "file:///C:/test" } },null,() => {}))
            {
                Check(manual.Rows.All(x => x.Tick) && manual.Rows[0].Name == "Example A","manual sorted selection");
                Check(!manual.Rows[0].HasLink && manual.Rows[1].CanDownload,"web addresses only");
                var panel = (System.Windows.Controls.DockPanel)manual.Content;
                panel.Measure(new System.Windows.Size(1120,630));
                panel.Arrange(new System.Windows.Rect(0,0,1120,630));
                var table = panel.Children.OfType<System.Windows.Controls.ListView>().Single();
                Check(table.ActualHeight > 120 && table.ContextMenu.Items.Count == 8,"manual actions and layout");
            }
            var defs = AppConfigs.Catalog;
            Check(defs.Select(d => d.Id).Distinct().Count() == defs.Length,"unique catalogue ids");
            Check(defs.Where(d => d.Report).Count() == 9 && defs.Where(d => d.Report).All(d => d.Sensitive &&
                d.Paths.Single().Rel == @"OrclWAMP\" + d.Id + ".txt" && d.Paths.Single().Token == "DOCUMENTS"),"protected reports at fixed locations");
            Check(new[]{"vlc","obs","filezilla","everything"}.All(id => AppConfigs.Find(id).Sensitive && AppConfigs.Find(id).RunsCode &&
                AppConfigs.Find(id).Paths.All(p => p.Token == "APPDATA" && !p.Dir)), "opt-in single files only");
            Check(AppsInventory.Read("unknown").Length == 0,"no arbitrary report");
            var pack = new AppConfigPack();
            pack.Apps.Add(new AppConfigData { Id = "vlc" });
            using (var dialog = new AppConfigsForm(pack,"",null)) Check(dialog.Content != null,"apply window");
            using (var dialog = new AppConfigsForm(null,false)) Check(dialog.Content != null,"selection window");
            Check(PasswordDialog.Validate("","",false) != "" && PasswordDialog.Validate("a","",false) == "","existing password");
            Check(PasswordDialog.Validate("short","short",true) != "" && PasswordDialog.Validate("abcdefgh","abcdEFGH",true) != "" &&
                  PasswordDialog.Validate("abcdefgh","abcdefgh",true) == "","password confirmation");
            using (var settings = new SettingsForm(new[]{"wifi"},false))
            {
                Check(!settings.Checked.Any(),"unprotected Wi-Fi excluded");
                settings.SetAll(true);
                Check(settings.Checked.Count() == WinSettings.Catalog.Count(d => !d.Sensitive),"safe bulk selection");
                settings.SetAll(false);
                Check(!settings.Checked.Any(),"clear selection");
            }
            using (var settings = new SettingsForm(new[]{"wifi"},true)) Check(settings.Checked.Contains("wifi"),"protected Wi-Fi selectable");
            using (var settings = new SettingsForm(new SettingsPack(),"")) Check(settings.Content != null,"Windows settings restore");
            using (var schedule = new ScheduleDialog())
            {
                Check(ScheduleDialog.DayAt(0) == DayOfWeek.Monday && ScheduleDialog.DayAt(6) == DayOfWeek.Sunday &&
                    Enumerable.Range(0,7).All(n => ScheduleDialog.IndexOfDay(ScheduleDialog.DayAt(n)) == n),"weekday roundtrip");
                var pane = (System.Windows.Controls.DockPanel)schedule.Content;
                var body = (System.Windows.Controls.StackPanel)pane.Children.OfType<System.Windows.Controls.ScrollViewer>().Single().Content;
                var choices = body.Children.OfType<System.Windows.Controls.WrapPanel>().Single().Children.OfType<System.Windows.Controls.ComboBox>().ToList();
                Check(choices.Select(c => c.Items.Count).SequenceEqual(new[]{7,24,60}),"weekly schedule options");
                var toggle = body.Children.OfType<System.Windows.Controls.CheckBox>().First();
                toggle.IsChecked = true;
                Check(choices.All(c => c.IsEnabled),"enable schedule controls");
                toggle.IsChecked = false;
                Check(choices.All(c => !c.IsEnabled),"disable schedule controls");
            }
            using (var win = new UpgradeWindow())
            {
                var root = (System.Windows.Controls.DockPanel)win.Content;
                var grid = root.Children.OfType<System.Windows.Controls.Grid>().Single();
                var list = grid.Children.OfType<System.Windows.Controls.ListView>().Single();
                var update = new UpgradeWindow.Item { Row = row };
                list.Items.Add(update);
                var yes = new AppUpdater.AutoRules();
                var no = new AppUpdater.AutoRules();
                no.Excluded.Add(row.Id);
                update.Refresh(null,null,true);
                Check(!update.Selected && update.Weekly == "?","missing rules");
                update.Refresh(null,yes,true);
                Check(update.Selected,"automatic tick");
                update.Selected = false; update.Refresh(yes,yes,false);
                Check(!update.Selected,"manual tick preserved");
                update.Refresh(yes,no,false); update.Refresh(no,yes,false);
                Check(update.Selected,"rule change");
                update.Outcome = InstallOutcome.Installed; update.Selected = false; update.Refresh(no,yes,false);
                Check(!update.Selected,"updated item preserved");
                root.Measure(new System.Windows.Size(1100,680));
                root.Arrange(new System.Windows.Rect(0,0,1100,680));
                Check(list.ActualWidth > 200 && list.ActualHeight > 120,"update grid layout");
            }
        }
    }
}
