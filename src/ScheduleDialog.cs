using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class ScheduleDialog : ClassicDialog, Forms.IWin32Window, IDisposable
    {
        readonly CheckBox _on = new CheckBox { Content = T("Update apps automatically once a week"), Foreground = Ink, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6,14,6,6) };
        readonly CheckBox _runtimes = new CheckBox { Content = T("Also update runtimes (Visual C++, .NET, Windows App Runtime…)"), Foreground = Ink, FontSize = 12, Margin = new Thickness(6,8,6,12) };
        readonly ComboBox _day = new ComboBox { Width = 152, Padding = new Thickness(6), FontSize = 12 };
        readonly ComboBox _hour = new ComboBox { Width = 68, Padding = new Thickness(6), FontSize = 12 };
        readonly ComboBox _minute = new ComboBox { Width = 68, Padding = new Thickness(6), FontSize = 12 };
        readonly TextBlock _state = LabelText("");
        readonly TextBlock _error = new TextBlock{Foreground=Colors.Error,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
        readonly Button _save, _runNow;
        UpdateSchedule _current;
        bool _readFailed, _blocked, _busy, _stateOk = true, _runtimesKnown, _runtimesLoaded;
        public IntPtr Handle => new WindowInteropHelper(this).Handle;
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            if (owner is Window w) Owner = w;
            else new WindowInteropHelper(this).Owner = owner.Handle;
            return base.ShowDialog() == true ? Forms.DialogResult.OK : Forms.DialogResult.Cancel;
        }
        public void Dispose() { if (IsVisible) Close(); }
        public ScheduleDialog()
        {
            Title = Program.AppName + "   /   " + T("Weekly app updates");
            Width = 710; Height = 465; MinWidth = 510; MinHeight = 390;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
            Background = CanvasColor;
            var rules = AppUpdater.LoadRules();
            _runtimesKnown = rules != null;
            _runtimes.IsChecked = _runtimesLoaded = rules?.Runtimes ?? false;
            var culture = UpdateSchedule.Culture();
            for (int i = 0; i < 7; i++) _day.Items.Add(culture.DateTimeFormat.GetDayName(DayAt(i)));
            for (int i = 0; i < 24; i++) _hour.Items.Add(i.ToString("00"));
            for (int i = 0; i < 60; i++) _minute.Items.Add(i.ToString("00"));
            var root = new DockPanel { Margin = new Thickness(10) };
            Content = root;
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(buttons,Dock.Bottom); root.Children.Add(buttons);
            var body = new StackPanel();
            root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            body.Children.Add(Heading(T("Weekly app updates")));
            body.Children.Add(_state); body.Children.Add(_on);
            var when = new WrapPanel { Margin = new Thickness(18,6,0,6) };
            when.Children.Add(LabelText(T("Day:"))); when.Children.Add(_day);
            when.Children.Add(LabelText(T("Time:"))); when.Children.Add(_hour);
            when.Children.Add(LabelText(":")); when.Children.Add(_minute);
            System.Windows.Automation.AutomationProperties.SetName(_day,T("Day:"));
            System.Windows.Automation.AutomationProperties.SetName(_hour,L("Hour","Час"));
            System.Windows.Automation.AutomationProperties.SetName(_minute,L("Minute","Минута"));
            body.Children.Add(when); body.Children.Add(_runtimes);
            body.Children.Add(LabelText(T("OrclWAMP then updates every app that is ticked by default in the App updates window – right-click an app there to leave it out. It runs in the background with a tray icon while you are signed in, with your normal rights – apps that need administrator rights to update may ask for them. If the PC is off or asleep at that time, it runs at the next chance. Each run writes a log."),14));
            body.Children.Add(LabelText(T("Last automatic run:") + " " + AppUpdater.LastRunText(),14,true));
            var folder = ActionButton(T("Open the log folder"),() => { Directory.CreateDirectory(AppUpdater.LogDir); Ui.Open(AppUpdater.LogDir); });
            folder.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(folder); body.Children.Add(_error);
            _save = ActionButton(T("Save"),Save,true); _save.IsDefault = true;
            _runNow = ActionButton(T("Run now"),RunNow);
            var cancel = ActionButton(T("Cancel"),Close);
            buttons.Children.Add(_runNow); buttons.Children.Add(_save); buttons.Children.Add(cancel);
            _on.Checked += (s,e) => SyncEnabled(); _on.Unchecked += (s,e) => SyncEnabled();
            Loaded += (s,e) => LoadCurrent();
            KeyDown += (s,e) => { if (e.Key == Key.Escape && !_busy) Close(); };
            Closing += (s,e) => { if (_busy) e.Cancel = true; };
        }
        internal static DayOfWeek DayAt(int index) => (DayOfWeek)((index + 1) % 7);
        internal static int IndexOfDay(DayOfWeek day) => ((int)day + 6) % 7;

        void LoadCurrent()
        {
            _readFailed = false;
            try { _current = UpdateSchedule.Query(); }
            catch (Exception ex)
            {
                // Don't pretend it's off: saving "off" would then leave the task in place.
                _readFailed = true;
                _error.Text = T("Task Scheduler could not be read:") + " " + ex.Message;
            }
            var s = _current ?? new UpdateSchedule();
            _on.IsChecked = _current != null;
            _day.SelectedIndex = IndexOfDay(s.Day);
            _hour.SelectedIndex = s.Hour; _minute.SelectedIndex = s.Minute;

            if (_readFailed) _state.Text = "";
            else if (_current == null) _state.Text = T("Automatic updates are off.");
            else
            {
                _state.Text = T("Automatic updates:") + " " + _current.Describe();
                bool ok = _current.Enabled;
                if (!_current.Enabled) _state.Text += "\r\n" + T("The task is disabled in Task Scheduler – click Save to turn it on again.");
                var intended = UpdateSchedule.IntendedExe();
                if (_current.ExePath == null || !File.Exists(_current.ExePath))
                {
                    ok = false;
                    _state.Text += "\r\n" + F("It points to a copy of OrclWAMP that no longer exists: {0}. Click Save to fix it.", _current.ExePath ?? "?");
                }
                else if (_current.Elevated)
                    _state.Text += "\r\n" + T("It is set to run as administrator. Click Save to run it with your normal rights.");
                else if (!SamePath(_current.ExePath, intended))
                    _state.Text += "\r\n" + F("It runs another copy of OrclWAMP: {0}. Save to use this copy instead.", _current.ExePath);
                else if (!SamePath(_current.ExePath, Forms.Application.ExecutablePath))
                {
                    var theirs = UpdateSchedule.FileVersionOf(_current.ExePath);
                    var mine = UpdateSchedule.FileVersionOf(Forms.Application.ExecutablePath);
                    if (theirs != null && mine != null && theirs < mine)
                        _state.Text += "\r\n" + F("The scheduled copy of OrclWAMP is older ({0}). Click Save to update it.", theirs.ToString(3));
                }
                _stateOk = ok;
            }
            _state.Foreground = _stateOk ? Ink : _error.Foreground;
            if (!Ui.RunsAsSessionUser())
            {
                _error.Text = T("OrclWAMP is running as a different user than the one signed in. Start it normally (not with another account) to set up your weekly updates.");
                _blocked = true;
            }
            SyncEnabled();
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        void SyncEnabled()
        {
            _day.IsEnabled = _hour.IsEnabled = _minute.IsEnabled = !_blocked && !_readFailed && (_on.IsChecked == true) && !_busy;
            _on.IsEnabled = !_readFailed && !_blocked && !_busy;
            _runtimes.IsEnabled = _runtimesKnown && !_blocked && !_busy;
            _save.IsEnabled = !_readFailed && !_blocked && !_busy;
            _runNow.IsEnabled = _current != null && !_blocked && !_busy;
        }

        async void Save()
        {
            if (_busy || _readFailed || _blocked) return;
            _error.Text = "";
            bool turnOn = (_on.IsChecked == true);
            var s = new UpdateSchedule
            {
                Day = DayAt(_day.SelectedIndex),
                Hour = _hour.SelectedIndex,
                Minute = _minute.SelectedIndex
            };
            if (turnOn && (_day.SelectedIndex < 0 || s.Hour < 0 || s.Minute < 0)) { _error.Text = L("Choose a day and time.","Изберете ден и час."); return; }
            if (turnOn && UpdateSchedule.ExeOnRemovableDrive() &&
                !Ui.Ask(this, F("OrclWAMP is running from a removable or network drive, which may not be connected when the update runs.\r\n\r\nCopy OrclWAMP to {0} and schedule that copy?", UpdateSchedule.LocalCopyPath)))
                return;
            bool wasOn = _current != null;
            string err;
            SetBusy(true);
            try { err = await System.Threading.Tasks.Task.Run(() => turnOn ? s.Save() : wasOn ? UpdateSchedule.Remove() : null); }
            catch (Exception ex) { err = ex.Message; }
            finally { SetBusy(false); }
            if (!IsVisible) return;
            if (!string.IsNullOrEmpty(err)) { _error.Text = err; return; }
            _current = turnOn ? s : null;
            SyncEnabled();
            if (_runtimesKnown && _runtimesLoaded != (_runtimes.IsChecked == true) && !AppSettings.Set("UpdateRuntimes", (_runtimes.IsChecked == true) ? "1" : "0"))
            {
                _error.Text = T("The runtimes setting could not be saved (settings.ini is in use). Try again.");
                return;
            }
            DialogResult = true;
        }

        async void RunNow()
        {
            if (_busy || _current == null || _blocked || _readFailed) return;
            if (HasUnsavedChanges()) { _error.Text = T("Save your changes first – Run now uses the saved schedule."); return; }
            if (!Ui.Ask(this, T("Start the automatic update now? It runs in the background – watch for the OrclWAMP tray icon."))) return;
            string err;
            SetBusy(true);
            try { err = await System.Threading.Tasks.Task.Run(() => UpdateSchedule.RunNow()); } catch (Exception ex) { err = ex.Message; }
            finally { SetBusy(false); }
            if (!IsVisible) return;
            if (!string.IsNullOrEmpty(err)) _error.Text = err;
            else DialogResult = true;
        }

        bool HasUnsavedChanges()
        {
            if (_current == null) return (_on.IsChecked == true);
            return !(_on.IsChecked == true) || _current.Day != DayAt(_day.SelectedIndex) || _current.Hour != _hour.SelectedIndex ||
                   _current.Minute != _minute.SelectedIndex || (_runtimesKnown && (_runtimes.IsChecked == true) != _runtimesLoaded);
        }

        void SetBusy(bool on)
        {
            _busy = on;
            Cursor = on ? Cursors.Wait : null;
            SyncEnabled();
        }
    }
}
