using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class AppConfigsForm : Window, Forms.IWin32Window, IDisposable
    {
        readonly AppConfigPack _pack;
        readonly string _dir;
        readonly PackageSecrets _secrets;
        readonly StackPanel rows = new StackPanel();
        readonly List<CheckBox> choices = new List<CheckBox>();
        readonly TextBox _log = new TextBox { IsReadOnly = true, Height = 146, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        readonly TextBlock _status = LabelText("");
        Button _applyBtn, _undoBtn;
        bool _busy;
        public List<string> SelectedIds { get; } = new List<string>();
        public ApplyResult Result { get; private set; }
        public List<string> AppliedIds { get; } = new List<string>();
        public IntPtr Handle => new WindowInteropHelper(this).Handle;
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            new WindowInteropHelper(this).Owner = owner.Handle;
            return base.ShowDialog() == true ? Forms.DialogResult.OK : Forms.DialogResult.Cancel;
        }
        public void Dispose() { if (IsVisible) Close(); }
        IEnumerable<string> Checked => choices.Where(c => c.IsChecked == true).Select(c => (string)c.Tag);
        public AppConfigsForm(IEnumerable<string> preselected, bool protectedPackage)
        {
            var found = AppConfigs.Detect();
            var bottom = Build(T("App settings & bookmarks to take along"), found.Count == 0 ? T("None of the supported apps were found on this PC.") :
                L("Protected items require a password. Review file paths before choosing settings.",
                  "За защитените елементи е нужна парола. Прегледайте пътищата, преди да изберете настройките."));
            foreach(var d in found)
            {
                bool blocked = d.Sensitive && !protectedPackage;
                Add(d,!blocked && (preselected == null ? !d.Sensitive : preselected.Contains(d.Id)),blocked);
            }
            bottom.Children.Add(ActionButton(T("Use these apps"),() => { SelectedIds.AddRange(Checked); DialogResult = true; },true));
            bottom.Children.Add(ActionButton(T("Cancel"),Close));
        }
        public AppConfigsForm(AppConfigPack pack, string dir, PackageSecrets secrets)
        {
            _pack = pack; _dir = dir; _secrets = secrets;
            var bottom = Build(T("Apply app settings & bookmarks"),F("App settings and bookmarks from \"{0}\". Install the apps first, then apply. Files that get replaced are backed up – \"Undo last apply\" puts them back.",pack.SourceComputer));
            foreach (var a in pack.Apps) Add(AppConfigs.Find(a.Id),true,false,a);
            _applyBtn = ActionButton(T("Apply ticked"),() => Run(ApplyAsync),true);
            _undoBtn = ActionButton(T("Undo last apply"),() => Run(UndoAsync));
            _undoBtn.IsEnabled = AppConfigs.LatestBackup() != null;
            bottom.Children.Add(_applyBtn); bottom.Children.Add(_undoBtn);
            bottom.Children.Add(ActionButton(T("Close"),Close));
            Closing += (s,e) => { if (_busy) e.Cancel = true; };
        }
        async void Run(Func<Task> work)
        {
            try { await work(); }
            catch(Exception ex) { Log(ex.Message); }
        }
        WrapPanel Build(string title,string hint)
        {
            Title = title; Width = 940; Height = 680; MinWidth = 540; MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = CanvasColor;
            var root = new DockPanel { Margin = new Thickness(18) };
            Content = root;
            var header = LabelText(title,23,true); DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
            var info = LabelText(hint); DockPanel.SetDock(info,Dock.Top); root.Children.Add(info);
            var bottom = new WrapPanel(); DockPanel.SetDock(bottom,Dock.Bottom); root.Children.Add(bottom);
            if (_pack != null)
            {
                DockPanel.SetDock(_status,Dock.Bottom); root.Children.Add(_status);
                DockPanel.SetDock(_log,Dock.Bottom); root.Children.Add(_log);
            }
            root.Children.Add(new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return bottom;
        }
        void Add(AppConfigDef d,bool selected,bool blocked,AppConfigData data = null)
        {
            var panel = new StackPanel();
            var cb = new CheckBox { Content = T(d.Name) + (d.Sensitive ? "   ·   " + T("Needs a password-protected package") : ""),
                Tag = d.Id, IsChecked = selected, IsEnabled = !blocked, Foreground = Ink, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6) };
            choices.Add(cb); panel.Children.Add(cb);
            panel.Children.Add(LabelText(T(d.Description) + (string.IsNullOrEmpty(d.Note) ? "" : "   ·   " + T(d.Note)),14));
            var paths = d.Paths.Where((p,i) => data == null || data.Entries.Any(e => e.Index == i)).Select(p => "%" + p.Token + "%\\" + p.Rel);
            if (paths.Any()) panel.Children.Add(LabelText(string.Join("   ·   ",paths),12));
            rows.Children.Add(new Border { Background = Paper, Margin = new Thickness(0,3,7,3), Padding = new Thickness(9), Child = panel });
        }

        async Task ApplyAsync()
        {
            if (_busy) return;
            var ids = Checked.ToList();
            if (ids.Count == 0) { Ui.Info(this, T("Nothing is ticked.")); return; }
            var running = AppConfigs.Running(ids);
            if (running.Count > 0 && !Ui.Ask(this, F("Please close these apps first, otherwise they may overwrite the settings when they exit:\r\n\r\n{0}\r\n\r\nContinue anyway?", string.Join("\r\n", running))))
                return;
            // Some configs contain commands that run on this PC (PowerShell profiles, Git hooks/commands, VS Code extensions).
            var code = ids.Where(id => AppConfigs.Find(id).RunsCode).Select(id => T(AppConfigs.Find(id).Name)).ToList();
            if (code.Count > 0 && !Ui.Ask(this, F("These items can run commands on this PC:\r\n\r\n{0}\r\n\r\nOnly apply them if the package was made by you. Continue?", string.Join("\r\n", code))))
                return;
            string secretsRoot = null;
            if (ids.Any(id => AppConfigs.Find(id).Sensitive))
            {
                if (_secrets == null || !_secrets.Present) { Ui.Info(this,L("Protected data unavailable.","Защитените данни не са налични.")); return; }
                if (!_secrets.UnlockInteractive(this)) return;
                secretsRoot = _secrets.Root;
            }
            SetBusy(true);
            Log("=== " + F("Applying {0} app(s)", ids.Count) + " ===");
            try
            {
                var applied = new List<string>();
                Result = null;
                Result = await Task.Run(() => AppConfigs.Apply(_pack, _dir, ids, secretsRoot, Log, applied));
                AppliedIds.Clear();
                AppliedIds.AddRange(applied);
            }
            catch (Exception ex) { Log(ex.Message); }
            finally { SetBusy(false); }
            if (Result != null)
            {
                _status.Text = F("{0} applied, {1} skipped.", Result.Applied, Result.Skipped);
                Log("=== " + _status.Text + " ===");
            }
        }

        async Task UndoAsync()
        {
            var file = AppConfigs.LatestBackup();
            if (_busy || file == null || !Ui.Ask(this, T("Put back the app settings as they were before the last \"Apply\"?"))) return;
            SetBusy(true);
            try
            {
                var r = await Task.Run(() => AppConfigs.Undo(file, Log));
                if (r.Skipped == 0) try { File.Move(file, file + ".undone"); } catch { }
                _status.Text = F("{0} restored.", r.Applied);
                Log("=== " + _status.Text + " ===");
            }
            catch (Exception ex) { Log(ex.Message); }
            finally { SetBusy(false); }
        }

        IDisposable _busyToken;
        void SetBusy(bool busy)
        {
            if (busy && _busyToken == null) _busyToken = Ui.Busy();
            else if (!busy) { _busyToken?.Dispose(); _busyToken = null; }
            _busy = busy;
            _applyBtn.IsEnabled = !busy;
            _undoBtn.IsEnabled = !busy && AppConfigs.LatestBackup() != null;
            rows.IsEnabled = !busy;
        }

        void Log(string line)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => Log(line))); return; }
            _log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + line + Environment.NewLine);
            _log.ScrollToEnd();
        }
    }
}
