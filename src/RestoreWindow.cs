using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    // Interactive migration. The classic engine remains available for elevation, repair,
    // combined reports, restart and unattended workflows.
    internal sealed class RestoreWindow : ClassicDialog, System.Windows.Forms.IWin32Window
    {
        IntPtr System.Windows.Forms.IWin32Window.Handle => HostHandle;
        sealed class Row
        {
            public PackageRef Package;
            public int Index;
            public CheckBox Check;
            public TextBlock State;
            public bool Failed;
        }

        readonly Manifest manifest;
        readonly string file;
        readonly List<Row> rows = new List<Row>();
        readonly StackPanel packages = new StackPanel();
        readonly WrapPanel controls = new WrapPanel();
        readonly WrapPanel restoreActions = new WrapPanel { Name = "RestoreActions" };
        readonly TextBlock status = LabelText("");
        readonly Button pause, stop;
        readonly CheckBox pin;
        CancellationTokenSource job;
        bool paused, installing;
        string checkpoint;

        public RestoreWindow(Manifest m, string fullPath)
        {
            manifest = m;
            file = fullPath;
            Title = L("Restore • OrclWAMP", "Възстановяване • OrclWAMP");
            Width = 990; Height = 735; MinWidth = 680; MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = CanvasColor;
            var root = new DockPanel { Margin = new Thickness(10) };
            Content = root;
            var header = new StackPanel();
            DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
            header.Children.Add(Heading(L("Restore from ", "Възстановяване от ") + m.SourceComputer));
            header.Children.Add(LabelText(m.Packages.Count + L(" apps     ·     ", " приложения     ·     ") +
                m.ManualApps.Count + L(" manual     ·     ", " ръчни     ·     ") +
                (m.Indexed ? "OrclWAMP " + m.CreatorVersion + "     ·     SHA-256 ✓" : L("No checksums", "Без контролни суми")), 15));
            AddRestoreActions(header);
            if(m.RequestAdmin || m.RestartWhenDone)
                header.Children.Add(LabelText(L("Use Advanced to apply the administrator and restart options from this package.","Използвайте Разширени за администраторските права и рестартирането, зададени в пакета."),13));
            if (m.Packages.Count > 0) header.Children.Add(LabelText(L("Install selected apps only", "Инсталиране само на избраните приложения"), 18, true));
            else header.Children.Add(LabelText(L("This package has no winget apps. Choose an available item above to review its contents before applying changes.",
                "Този пакет няма приложения за winget. Изберете наличен елемент по-горе, за да го прегледате преди прилагане.")));
            controls.Children.Add(ActionButton(L("All", "Всички"), () => Select(r => true)));
            controls.Children.Add(ActionButton(L("None", "Нито едно"), () => Select(r => false)));
            controls.Children.Add(ActionButton(L("Failed", "Неуспешни"), () => Select(r => r.Failed)));
            pin = new CheckBox { Content = L("Exact versions", "Точни версии"), IsChecked = m.PinVersions,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12), Foreground = Ink, FontSize = 12 };
            controls.Children.Add(pin);
            controls.Children.Add(ActionButton(L("Dry run", "Пробен преглед"), Preview));
            controls.Children.Add(ActionButton(L("Install…", "Инсталиране…"), Install, true));
            header.Children.Add(controls);
            var bottom = new DockPanel();
            DockPanel.SetDock(bottom, Dock.Bottom); root.Children.Add(bottom);
            pause = ActionButton(L("Pause", "Пауза"), () =>
            {
                paused = !paused;
                pause.Content = paused ? L("Resume", "Продължи") : L("Pause", "Пауза");
                if (paused) status.Text = L("Pausing before the next app…", "Пауза преди следващото приложение…");
            });
            stop = ActionButton(L("Stop", "Спри"), () => job?.Cancel());
            foreach (var b in new[] { stop, pause }) { b.IsEnabled = false; DockPanel.SetDock(b, Dock.Right); bottom.Children.Add(b); }
            bottom.Children.Add(status);
            if (m.Packages.Count == 0) controls.Visibility = bottom.Visibility = Visibility.Collapsed;
            root.Children.Add(new ScrollViewer { Content = packages, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            foreach (var p in manifest.Packages)
            {
                var row = new DockPanel { Background = Paper, Margin = new Thickness(5, 2, 5, 2) };
                var state = LabelText("", 14);
                state.Width = 230;
                DockPanel.SetDock(state, Dock.Right); row.Children.Add(state);
                var check = new CheckBox { Content = LabelText(p.Name + "\n" + p.Id + "    ·    " + p.Source + "   " + p.Version, 14),
                    IsChecked = true, Margin = new Thickness(12, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
                row.Children.Add(check); packages.Children.Add(row);
                rows.Add(new Row { Package = p, Index = rows.Count, Check = check, State = state });
            }
            Loaded += (s, e) => { if (rows.Count > 0) Scan(); };
            Closing += (s, e) =>
            {
                if (job == null) return;
                e.Cancel = true;
                if (!installing || Notice.Show(this, L("Stop the active installation?", "Спиране на текущата инсталация?"), Title,
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) job?.Cancel();
            };
        }

        internal async void Preview()
        {
            if(job!=null)return;
            try{
                var view=new RestorePreview(manifest,Selected().Select(r=>r.Package).ToList(),pin.IsChecked==true,false);
                await view.PickAsync(this);
            }catch(Exception ex){status.Text=ex.Message;}
        }

        void AddRestoreActions(StackPanel header)
        {
            string root = Path.GetDirectoryName(file);
            string settings = Path.Combine(root, WinSettings.FolderName);
            string configs = Path.Combine(root, AppConfigs.FolderName);
            string personal = Path.Combine(root, PersonalFiles.FolderName);

            void Add(string label, Func<Task> show)
            {
                restoreActions.Children.Add(ActionButton(label, async () =>
                {
                    try{if(job==null)await show();}catch(Exception ex){Notice.Show(this,ex.Message,Title);}
                }, true));
            }

            // A standalone app profile may share a directory with unrelated data.
            if (Path.GetFileName(file).Equals(Program.ManifestFileName, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(Path.Combine(personal, PersonalFiles.FileName)))
                    Add(L("Personal files", "Лични файлове"), async () =>
                    {
                        var data = PersonalFiles.Load(personal);
                        if (data == null || data.Folders.Count == 0) throw MissingData();
                        using var dialog = new FilesForm(data, personal);
                        await dialog.PickAsync(this);
                        if (dialog.Result != null) AppSettings.Set("LastRestore", file);
                    });
                if (File.Exists(Path.Combine(settings, WinSettings.FileName)))
                    Add(L("Windows settings", "Настройки на Windows"), async () =>
                    {
                        var data = WinSettings.Load(settings);
                        if (data == null || !data.Groups.Any(g => WinSettings.Find(g.Id) != null)) throw MissingData();
                        using var secrets = new PackageSecrets(root);
                        using var dialog = new SettingsForm(data, settings, secrets);
                        try { await dialog.PickAsync(this); }
                        finally { WinSettings.SecretsRoot = null; }
                        if (dialog.LastResult != null) AppSettings.Set("LastRestore", file);
                    });
                if (File.Exists(Path.Combine(configs, AppConfigs.FileName)))
                    Add(L("App preferences", "Настройки на приложенията"), async () =>
                    {
                        var data = AppConfigs.Load(configs);
                        if (data == null || data.Apps.Count == 0) throw MissingData();
                        using var secrets = new PackageSecrets(root);
                        using var dialog = new AppConfigsForm(data, configs, secrets);
                        await dialog.PickAsync(this);
                        if (dialog.Result != null) AppSettings.Set("LastRestore", file);
                    });
            }
            if (manifest.ManualApps.Count > 0) Add(L("Manual apps", "Ръчни инсталации"), Manual);
            restoreActions.Children.Add(ActionButton(L("Advanced   ·   repair, administrator, reports",
                "Разширени   ·   поправка, администратор, отчети"), Advanced));
            header.Children.Add(restoreActions);
        }

        static InvalidDataException MissingData() => new InvalidDataException(L("No supported items found. Check the original package.",
            "Няма поддържани елементи. Проверете оригиналния пакет."));

        async Task Manual()
        {
            void Changed()
            {
                if (manifest.Indexed)
                {
                    Notice.Show(this, L("Edited links apply to this session only. Package checksums are preserved.",
                        "Адресите се променят само за тази сесия. Контролните суми на пакета се запазват."), Title);
                    return;
                }
                try { manifest.Save(file); }
                catch (Exception ex) { Notice.Show(this, ex.Message, Title); }
            }
            void Checklist()
            {
                try
                {
                    var report = Path.Combine(Path.GetTempPath(), "OrclWAMP-" + Guid.NewGuid().ToString("N") + ".html");
                    File.WriteAllText(report, PackageWriter.Report(manifest), new System.Text.UTF8Encoding(false));
                    Ui.Open(report);
                }
                catch (Exception ex) { Notice.Show(this, ex.Message, Title); }
            }
            using var dialog = new ManualAppsForm(manifest.ManualApps, Changed, Checklist);
            await dialog.PickAsync(this);
        }

        void Advanced()
        {
            if (job != null) return;
            var gate=AppUpdater.TryLock();
            if(gate==null){status.Text=L("Another installation is running.","Изпълнява се друга инсталация.");return;}
            try{
                using var form = new RestoreForm(manifest, file, false, false, null);
                form.ShowDialog(this);
            }finally{AppUpdater.Unlock(gate);}
            if (rows.Count > 0) Scan();
        }

        List<Row> Selected() => rows.Where(r => r.Check.IsChecked == true).ToList();
        void Select(Func<Row, bool> predicate) { foreach (var r in rows) r.Check.IsChecked = predicate(r); }

        CancellationToken Begin(bool run)
        {
            job = new CancellationTokenSource();
            installing = run;
            restoreActions.IsEnabled = controls.IsEnabled = packages.IsEnabled = false;
            stop.Content = run ? L("Stop", "Спри") : L("Skip check", "Пропусни проверката");
            stop.IsEnabled = true;
            return job.Token;
        }

        void End()
        {
            job.Dispose();
            job = null;
            paused = installing = pause.IsEnabled = stop.IsEnabled = false;
            pause.Content = L("Pause", "Пауза");
            restoreActions.IsEnabled = controls.IsEnabled = packages.IsEnabled = true;
        }

        async void Scan()
        {
            if (job != null) return;
            var token = Begin(false);
            status.Text = L("Checking installed apps…", "Проверка на инсталираните приложения…");
            try
            {
                checkpoint = BackupResume.PathFor(file);
                var pending = BackupResume.Read(checkpoint, rows.Count);
                var installed = await Task.Run(() => Scanner.InstalledIdsAsync(token));
                token.ThrowIfCancellationRequested();
                bool resume = pending != null && Notice.Show(this,
                    L("Select only the pending apps from the interrupted installation?", "Да се изберат ли само оставащите приложения от прекъснатата инсталация?"),
                    Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes;
                foreach (var r in rows)
                {
                    bool found = installed.Contains(r.Package.Id);
                    r.Check.IsChecked = !found && (!resume || pending.Contains(r.Index));
                    r.State.Text = found ? Lang.T("Already installed") : "";
                    r.Failed = false;
                }
                status.Text = !Winget.IsAvailable ? L("Repair winget in Advanced.", "Поправете winget в Разширени.") :
                    installed.Count == 0 ? L("No installed apps detected. Review the selection.", "Не са открити инсталирани приложения. Проверете избора.") :
                    L("Review the selection before installing.", "Проверете избора преди инсталиране.");
            }
            catch (OperationCanceledException) { status.Text = Lang.T("Already-installed check skipped."); }
            catch (Exception ex) { status.Text = ex.Message; }
            finally { End(); }
        }

        async void Install()
        {
            if (job != null) return;
            var queue = Selected();
            if (queue.Count == 0) { status.Text = Lang.T("No apps are ticked."); return; }
            if (!Winget.IsAvailable) { status.Text = L("Repair winget in Advanced.", "Поправете winget в Разширени."); return; }
            if (Notice.Show(this, L("Install the selected applications and accept their package and source agreements?   ",
                "Инсталирате ли избраните приложения и приемате ли условията на пакетите и източниците?   ") + queue.Count,
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var gate=AppUpdater.TryLock();
            if(gate==null){status.Text=L("Another installation is running.","Изпълнява се друга инсталация.");return;}
            var token = Begin(true);
            using var busy = Ui.Busy();
            Ui.KeepAwake(true);
            var remaining = new HashSet<int>(queue.Select(r => r.Index));
            bool reboot = false;
            int n = 0;
            bool canSave = checkpoint != null;
            void Save()
            {
                if (!canSave) return;
                try { BackupResume.Write(checkpoint, remaining); }
                catch { canSave = false; }
            }
            try
            {
                AppSettings.Set("LastRestore", file);
                Save();
                foreach (var r in queue)
                {
                    while (paused) await Task.Delay(150, token);
                    token.ThrowIfCancellationRequested();
                    var p = r.Package;
                    pause.IsEnabled = ++n < queue.Count;
                    status.Text = n + " / " + queue.Count + "     " + p.Name;
                    r.Check.BringIntoView();
                    string version = pin.IsChecked == true && Winget.IsPinnableVersion(p.Version) ? p.Version : null;
                    string args = Winget.InstallArgs(p.Id, p.Source, version);
                    ProcResult result = null;
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        r.State.Text = Lang.T("Installing…");
                        result = await Winget.RunAsync(args, null, token, TimeSpan.FromMinutes(Math.Max(5, Math.Min(240, manifest.TimeoutMinutes))));
                        if (!Winget.IsTransient(result) || attempt == 2) break;
                        r.State.Text = Lang.T("Waiting to retry…");
                        await Task.Delay(TimeSpan.FromMinutes(1), token);
                    }
                    var outcome = Winget.Classify(result);
                    r.State.Text = Winget.Describe(result);
                    reboot |= outcome == InstallOutcome.RebootRequired;
                    r.Failed = outcome != InstallOutcome.Installed && outcome != InstallOutcome.AlreadyInstalled && outcome != InstallOutcome.RebootRequired;
                    if (!r.Failed)
                    {
                        remaining.Remove(r.Index);
                        r.Check.IsChecked = false;
                        Save();
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Notice.Show(this, ex.Message, Title); }
            finally
            {
                AppUpdater.Unlock(gate);
                Ui.KeepAwake(false);
                Diagnostics.Record(L("Restore","Възстановяване")+"   "+(queue.Count-remaining.Count)+" / "+queue.Count);
                status.Text = L("Completed: ", "Завършени: ") + (queue.Count - remaining.Count) + " / " + queue.Count
                    + (reboot ? L("   Restart required.", "   Нужен е рестарт.") : "")
                    + (!canSave ? L("   Resume file unavailable.", "   Няма файл за продължаване.") : "");
                End();
            }
        }
    }
}
