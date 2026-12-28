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
    internal sealed class SettingsForm : Window, Forms.IWin32Window, IDisposable
    {
        readonly SettingsPack _pack;
        readonly string _dir;
        readonly PackageSecrets _secrets;
        readonly StackPanel rows = new StackPanel();
        readonly List<CheckBox> choices = new List<CheckBox>();
        readonly Dictionary<string,TextBlock> counts = new Dictionary<string,TextBlock>();
        readonly TextBox _log = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        readonly TextBlock _status = LabelText("");
        readonly DockPanel split = new DockPanel();
        Button _applyBtn, _undoBtn;
        bool _busy;
        public ApplyResult LastResult { get; private set; }
        public List<string> AppliedIds { get; } = new List<string>();
        public List<string> SelectedIds { get; } = new List<string>();
        public IntPtr Handle => new WindowInteropHelper(this).Handle;
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            if (owner is Window w) Owner = w;
            else new WindowInteropHelper(this).Owner = owner.Handle;
            return base.ShowDialog() == true ? Forms.DialogResult.OK : Forms.DialogResult.Cancel;
        }
        public void Dispose() { if (IsVisible) Close(); }
        internal IEnumerable<string> Checked => choices.Where(c => c.IsChecked == true && c.IsEnabled).Select(c => ((SettingDef)c.Tag).Id);

        public SettingsForm(IEnumerable<string> preselected, bool protectedPackage = false)
        {
            var pre = new HashSet<string>(preselected ?? new string[0]);
            var bottom = Build(T("Windows settings to take along"),T("These personal Windows settings are copied into the migration package and can be applied on the new PC (OrclWAMP makes a backup there first, so they can be undone). Only per-user settings from this list are ever written."));
            foreach(var d in WinSettings.Catalog)
                Add(d,pre.Contains(d.Id),d.Sensitive && !protectedPackage,T("checking…"));
            bottom.Children.Add(ActionButton(T("Use these settings"),() => { SelectedIds.AddRange(Checked); DialogResult = true; },true));
            bottom.Children.Add(ActionButton(T("All (except Wi-Fi)"),() => SetAll(true)));
            bottom.Children.Add(ActionButton(T("None"),() => SetAll(false)));
            bottom.Children.Add(ActionButton(T("Cancel"),Close));
            Loaded += (s,e) => Run(CountAsync);
        }

        public SettingsForm(SettingsPack pack, string dir, PackageSecrets secrets = null)
        {
            _pack = pack; _dir = dir; _secrets = secrets;
            var text = F("Settings from \"{0}\" – {1}, saved {2}.  This PC: {3}.", pack.SourceComputer, pack.SourceOs, PackageWriter.FormatDate(pack.CreatedUtc), WinSettings.OsName());
            bool srcEleven = pack.SourceBuild >= 22000, dstEleven = WinSettings.OsBuild() >= 22000;
            if (pack.SourceBuild > 0 && srcEleven != dstEleven)
                text += "\r\n⚠ " + F("The settings come from {0} – a few taskbar/Start options may not exist on this Windows version (they are simply ignored).", srcEleven ? "Windows 11" : "Windows 10");
            text += "\r\n" + T("A backup of your current settings is made before anything is changed – \"Undo last apply\" puts them back.");
            var bottom = Build(T("Apply Windows settings"),text);
            foreach(var group in pack.Groups)
            {
                var d = WinSettings.Find(group.Id);
                if (d == null || counts.ContainsKey(d.Id)) continue;
                var note = d.ApplyNote.Length > 0 ? T(d.ApplyNote) : d.RestartsExplorer ? T("Restarts File Explorer") : "";
                Add(d,true,false,T("Items") + "   " + group.Count + "    " + note);
            }
            _applyBtn = ActionButton(T("Apply ticked settings"),() => Run(ApplyAsync),true);
            _undoBtn = ActionButton(T("Undo last apply"),() => Run(UndoAsync));
            _undoBtn.IsEnabled = WinSettings.LatestBackup() != null;
            bottom.Children.Add(_applyBtn); bottom.Children.Add(_undoBtn);
            bottom.Children.Add(ActionButton(L("Move log","Премести дневника"),() => DockLog(DockPanel.GetDock(_log) == Dock.Bottom)));
            bottom.Children.Add(ActionButton(T("Close"),Close));
            Closing += (s,e) => { if (_busy) e.Cancel = true; };
        }
        void DockLog(bool right)
        {
            DockPanel.SetDock(_log,right ? Dock.Right : Dock.Bottom);
            _log.Width = right ? 290 : double.NaN;
            _log.Height = right ? double.NaN : 135;
        }
        async void Run(Func<Task> work)
        {
            try { await work(); }
            catch(Exception ex) { _status.Text = ex.Message; }
        }
        WrapPanel Build(string title,string hint)
        {
            Title = title; Width = 990; Height = 720; MinWidth = 640; MinHeight = 530;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = CanvasColor;
            var root = new DockPanel { Margin = new Thickness(18) };
            Content = root;
            var header = LabelText(title,23,true); DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
            var info = LabelText(hint); DockPanel.SetDock(info,Dock.Top); root.Children.Add(info);
            var bottom = new WrapPanel(); DockPanel.SetDock(bottom,Dock.Bottom); root.Children.Add(bottom);
            DockPanel.SetDock(_status,Dock.Bottom); root.Children.Add(_status);
            root.Children.Add(split);
            if (_pack != null) { DockLog(false); split.Children.Add(_log); }
            split.Children.Add(new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return bottom;
        }
        void Add(SettingDef d,bool selected,bool blocked,string count)
        {
            var panel = new StackPanel();
            var cb = new CheckBox { Content = T(d.Name) + (blocked ? "   ·   " + T("Needs a password-protected package") : ""),
                Tag = d, IsChecked = selected && !blocked, IsEnabled = !blocked, Foreground = Ink, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6) };
            choices.Add(cb); panel.Children.Add(cb);
            panel.Children.Add(LabelText(T(d.Description),14));
            counts[d.Id] = LabelText(count,13,true,Theme.IsDark ? "8DBAFF" : "1654A0");
            panel.Children.Add(counts[d.Id]);
            rows.Children.Add(new Border { Background = Paper, Margin = new Thickness(0,3,7,3), Padding = new Thickness(9), Child = panel });
        }
        internal void SetAll(bool on)
        {
            foreach(var cb in choices) cb.IsChecked = on && !((SettingDef)cb.Tag).Sensitive;
        }
        async Task CountAsync()
        {
            _status.Text = T("Reading settings on this PC…");
            var ids = WinSettings.Catalog.Select(d => d.Id).ToList();
            var preview = await Task.Run(() => WinSettings.Capture(ids, null, null));
            if (!IsVisible) return;
            foreach (var d in WinSettings.Catalog)
            {
                var g = preview?.Groups.FirstOrDefault(x => x.Id == d.Id);
                counts[d.Id].Text = g == null ? T("nothing found") :
                    d.Id == "keyboard" ? F("{0} values + languages", g.Values.Count) :
                    d.Id == "power" ? T("power plan values") :
                    d.Id == "wallpaper" ? (g.Extra.Any() ? T("picture + fit") : F("{0} values", g.Count)) :
                    d.Id == "fonts" ? F("{0} font(s)", g.Extra.Count) :
                    d.Id == "wifi" ? T("saved networks") :
                    F("{0} values", g.Count);
            }
            _status.Text = "";
        }

        async Task ApplyAsync()
        {
            if (_busy) return;
            var ids = Checked.ToList();
            if (ids.Count == 0) { Ui.Info(this, T("No settings are ticked.")); return; }
            if (ids.Contains("wifi") && WinSettings.WifiNeedsPassword(_pack, _dir))
            {
                if (_secrets != null && _secrets.UnlockInteractive(this)) WinSettings.SecretsRoot = _secrets.Root;
                else { ids.Remove("wifi"); Log(T("Wi-Fi networks skipped – the package password was not entered.")); }
            }
            if (ids.Count == 0) return;
            SetBusy(true, T("Applying settings…"));
            Log("=== " + F("Applying {0} setting group(s) – {1}", ids.Count, DateTime.Now.ToString("yyyy-MM-dd HH:mm")) + " ===");
            ApplyResult r = null;
            try { r = await Task.Run(() => WinSettings.Apply(_pack, _dir, ids, Log)); }
            catch (Exception ex) { Log(F("Failed: {0}", ex.Message)); }
            finally { WinSettings.SecretsRoot = null; SetBusy(false, ""); }
            if (r == null) return;
            LastResult = r;
            foreach (var id in ids) if (!AppliedIds.Contains(id)) AppliedIds.Add(id);
            Log("=== " + F("{0} applied, {1} skipped.", r.Applied, r.Skipped) + (r.BackupFile != null ? " " + F("Backup: {0}", r.BackupFile) : "") + " ===");
            _status.Text = F("{0} settings applied, {1} skipped.", r.Applied, r.Skipped);
            _undoBtn.IsEnabled = r.BackupFile != null;
            await FollowUpAsync(r);
        }

        async Task UndoAsync()
        {
            var file = WinSettings.LatestBackup();
            if (_busy || file == null) return;
            if (!Ui.Ask(this, T("Put back the settings as they were before the last \"Apply\"?\r\n\r\n(Fonts and Wi-Fi networks that were added stay installed.)"))) return;
            SetBusy(true, T("Restoring previous settings…"));
            ApplyResult r = null;
            try { r = await Task.Run(() => WinSettings.Undo(file, Log)); }
            catch (Exception ex) { Log(F("Undo failed: {0}", ex.Message)); }
            finally { SetBusy(false, ""); }
            if (r == null) return;
            if (r.Skipped == 0) try { File.Move(file, file + ".undone"); } catch { }
            _undoBtn.IsEnabled = WinSettings.LatestBackup() != null;
            Log("=== " + F("Undo: {0} values restored.", r.Applied) + " ===");
            _status.Text = r.Skipped == 0 ? T("Previous settings restored.") : F("{0} settings applied, {1} skipped.",r.Applied,r.Skipped);
            await FollowUpAsync(r);
        }

        async Task FollowUpAsync(ApplyResult r)
        {
            if (r.RestartExplorer && Ui.Ask(this, T("Restart File Explorer now so the taskbar, Start and colour settings show up?\r\n\r\n(Open Explorer windows will close.)")))
            {
                SetBusy(true, T("Restarting File Explorer…"));
                try { await Task.Run(() => WinSettings.RestartExplorer()); }
                finally { SetBusy(false, ""); }
                Log(T("File Explorer restarted."));
            }
            if (r.SignOut)
                Ui.Info(this, T("Some settings (touchpad, keyboard, languages) take full effect after you sign out and back in – or restart the PC when you're done."));
        }

        IDisposable _busyToken;
        void SetBusy(bool busy, string status)
        {
            if (busy && _busyToken == null) _busyToken = Ui.Busy();
            else if (!busy) { _busyToken?.Dispose(); _busyToken = null; }
            _busy = busy;
            _applyBtn.IsEnabled = !busy;
            _undoBtn.IsEnabled = !busy && WinSettings.LatestBackup() != null;
            rows.IsEnabled = !busy;
            _status.Text = status;
        }

        void Log(string line)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => Log(line))); return; }
            _log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + line + Environment.NewLine);
            _log.ScrollToEnd();
        }
    }
}
