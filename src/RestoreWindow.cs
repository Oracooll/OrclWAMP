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
    // Interactive app-only path. The full migration engine retains the existing settings,
    // manual downloads, file transfer, reporting, UAC, reboot and unattended workflows.
    internal sealed class RestoreWindow : Window
    {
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
            var root = new DockPanel { Margin = new Thickness(22) };
            Content = root;
            var header = new StackPanel();
            DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
            header.Children.Add(LabelText(L("Restore from ", "Възстановяване от ") + m.SourceComputer, 26, true));
            header.Children.Add(LabelText(m.Packages.Count + L(" apps     ·     ", " приложения     ·     ") +
                m.ManualApps.Count + L(" manual     ·     ", " ръчни     ·     ") +
                (m.Indexed ? "OrclWAMP " + m.CreatorVersion + "     ·     SHA-256 ✓" : L("No checksums", "Без контролни суми")), 15));
            var advanced = ActionButton(L("Full migration   ·   files, settings, manual apps, repair and reports",
                "Пълна миграция   ·   файлове, настройки, ръчни инсталации, поправка и отчети"), Advanced, m.Packages.Count == 0);
            header.Children.Add(advanced);
            header.Children.Add(LabelText(L("Install selected apps only", "Инсталиране само на избраните приложения"), 18, true));
            controls.Children.Add(ActionButton(L("All", "Всички"), () => Select(r => true)));
            controls.Children.Add(ActionButton(L("None", "Нито едно"), () => Select(r => false)));
            controls.Children.Add(ActionButton(L("Failed", "Неуспешни"), () => Select(r => r.Failed)));
            pin = new CheckBox { Content = L("Exact versions", "Точни версии"), IsChecked = m.PinVersions,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12), Foreground = Ink, FontSize = 15 };
            controls.Children.Add(pin);
            controls.Children.Add(ActionButton(L("Dry run", "Пробен преглед"), () => Open(this,
                new RestorePreview(manifest, Selected().Select(r => r.Package).ToList(), pin.IsChecked == true, false))));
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
                if (!installing || MessageBox.Show(this, L("Stop the active installation?", "Спиране на текущата инсталация?"), Title,
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) job?.Cancel();
            };
            void Refresh() { advanced.IsEnabled = job == null; }
            controls.IsEnabledChanged += (s, e) => Refresh();
        }

        sealed class OwnerHandle : System.Windows.Forms.IWin32Window
        {
            public IntPtr Handle { get; set; }
        }

        void Advanced()
        {
            if (job != null) return;
            using var form = new RestoreForm(manifest, file, false, false, null);
            form.ShowDialog(new OwnerHandle { Handle = new System.Windows.Interop.WindowInteropHelper(this).Handle });
            if (rows.Count > 0) Scan();
        }

        List<Row> Selected() => rows.Where(r => r.Check.IsChecked == true).ToList();
        void Select(Func<Row, bool> predicate) { foreach (var r in rows) r.Check.IsChecked = predicate(r); }

        CancellationToken Begin(bool run)
        {
            job = new CancellationTokenSource();
            installing = run;
            controls.IsEnabled = packages.IsEnabled = false;
            stop.IsEnabled = true;
            return job.Token;
        }

        void End()
        {
            job.Dispose();
            job = null;
            paused = installing = pause.IsEnabled = stop.IsEnabled = false;
            pause.Content = L("Pause", "Пауза");
            controls.IsEnabled = packages.IsEnabled = true;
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
                bool resume = pending != null && MessageBox.Show(this,
                    L("Select only the pending apps from the interrupted installation?", "Да се изберат ли само оставащите приложения от прекъснатата инсталация?"),
                    Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes;
                foreach (var r in rows)
                {
                    bool found = installed.Contains(r.Package.Id);
                    r.Check.IsChecked = !found && (!resume || pending.Contains(r.Index));
                    r.State.Text = found ? Lang.T("Already installed") : "";
                    r.Failed = false;
                }
                status.Text = !Winget.IsAvailable ? L("Repair winget in Full migration.", "Поправете winget в Пълна миграция.") :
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
            if (!Winget.IsAvailable) { status.Text = L("Repair winget in Full migration.", "Поправете winget в Пълна миграция."); return; }
            if (MessageBox.Show(this, L("Install the selected applications and accept their package and source agreements?   ",
                "Инсталирате ли избраните приложения и приемате ли условията на пакетите и източниците?   ") + queue.Count,
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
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
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Title); }
            finally
            {
                Ui.KeepAwake(false);
                status.Text = L("Completed: ", "Завършени: ") + (queue.Count - remaining.Count) + " / " + queue.Count
                    + (reboot ? L("   Restart required.", "   Нужен е рестарт.") : "")
                    + (!canSave ? L("   Resume file unavailable.", "   Няма файл за продължаване.") : "");
                End();
            }
        }
    }
}
