using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using static OrclWAMP.Desktop;
using static OrclWAMP.Lang;

namespace OrclWAMP
{
    internal sealed class UpgradeWindow : ClassicDialog, Forms.IWin32Window, IDisposable
    {
        internal sealed class Item : INotifyPropertyChanged
        {
            public TableParser.Row Row;
            public string Name => Row.Name;
            public string Id => Row.Id;
            public string Installed => Row.Version;
            public string Available => Row.Available;
            public string Source => Row.Source;
            public string Weekly { get; private set; }
            public string Status { get; private set; }
            public InstallOutcome? Outcome;
            public Brush Color { get; private set; } = Ink;
            bool tick;
            public bool Selected { get => tick; set { tick = value; Notify(); } }
            public event PropertyChangedEventHandler PropertyChanged;
            void Notify() => PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(""));
            public void SetStatus(string text,Brush brush)
            {
                Status = text; Color = brush; Notify();
            }
            public void Refresh(AppUpdater.AutoRules before,AppUpdater.AutoRules after,bool initial)
            {
                Weekly = after == null ? "?" : after.Excluded.Contains(Id) ? T("No – left out") :
                    !after.Runtimes && Scanner.IsRuntime(Id) ? T("No – runtime") : T("Yes");
                if (initial) tick = after != null && after.IsAuto(Id);
                else if (before != null && after != null && !Outcome.HasValue && before.IsAuto(Id) != after.IsAuto(Id)) tick = after.IsAuto(Id);
                Notify();
            }
        }

        readonly ListView list = new ListView { Background = Paper, Foreground = Ink, FontSize = 12, SelectionMode = SelectionMode.Extended };
        readonly TextBox log = new TextBox { Background = Paper, Foreground = Ink, IsReadOnly = true, Padding = new Thickness(7),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas") };
        readonly Grid body = new Grid();
        readonly GridSplitter splitter = new GridSplitter { Background = CanvasColor, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        readonly TextBlock status = LabelText("");
        readonly TextBlock schedule = LabelText("",14);
        readonly ProgressBar bar = new ProgressBar { Height = 6, Margin = new Thickness(0,7,0,7) };
        readonly Button stop;
        readonly List<Button> mutable = new List<Button>();
        AppUpdater.AutoRules rules;
        CancellationTokenSource active;
        bool updating, closing, side;
        public IntPtr Handle => HostHandle;
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            new WindowInteropHelper(this).Owner = owner.Handle;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            base.ShowDialog();
            return Forms.DialogResult.OK;
        }
        public void Dispose() { if (IsVisible) Close(); }
        public UpgradeWindow()
        {
            Title = Program.AppName + "   /   " + T("App updates");
            Width = 1140; Height = 740; MinWidth = 720; MinHeight = 510;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = CanvasColor;
            var root = new DockPanel { Margin = new Thickness(10) };
            Content = root;
            void DockIt(UIElement element,Dock direction) { DockPanel.SetDock(element,direction); root.Children.Add(element); }
            DockIt(Heading(T("App updates")),Dock.Top);
            DockIt(LabelText(T("Apps on this PC that have a newer version in winget. Tick the ones to update – installers run silently, one after another."),14),Dock.Top);
            var actions = new WrapPanel();
            void Add(Panel p,string name,Action action,bool primary = false)
            {
                var b = ActionButton(name,action,primary);
                mutable.Add(b); p.Children.Add(b);
            }
            Add(actions,T("Update ticked apps"),() => Execute(true),true);
            stop = ActionButton(T("Stop"),() => { active?.Cancel(); stop.IsEnabled = false; });
            stop.IsEnabled = false; actions.Children.Add(stop);
            Add(actions,T("Check again"),() => Execute(false));
            Add(actions,T("All"),() => SelectAll(true));
            Add(actions,T("None"),() => SelectAll(false));
            actions.Children.Add(ActionButton(L("Move log","Премести дневника"),() => Layout(!side)));
            DockIt(actions,Dock.Bottom);
            DockIt(status,Dock.Bottom);
            DockIt(bar,Dock.Bottom);
            var settings = new WrapPanel();
            Add(settings,T("Weekly schedule…"),Schedule); settings.Children.Add(schedule);
            DockIt(settings,Dock.Top);
            var view = new GridView();
            list.View = view;
            var cb = new FrameworkElementFactory(typeof(CheckBox));
            cb.SetBinding(CheckBox.IsCheckedProperty,new Binding("Selected") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            cb.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,new Binding("Name"));
            view.Columns.Add(new GridViewColumn { Header = "✓", Width = 40, CellTemplate = new DataTemplate { VisualTree = cb } });
            void Column(string title,string prop,int width) => view.Columns.Add(new GridViewColumn { Header = T(title), Width = width, DisplayMemberBinding = new Binding(prop) });
            Column("Name","Name",195); Column("Package ID","Id",215); Column("Installed","Installed",95);
            Column("Available","Available",95); Column("Source","Source",85); Column("Weekly update","Weekly",135); Column("Status","Status",210);
            var style = new Style(typeof(ListViewItem),(Style)FindResource("ClassicRow"));
            style.Setters.Add(new Setter(Control.ForegroundProperty,new Binding("Color")));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(3,2,3,2)));
            style.Setters.Add(new Setter(Control.ToolTipProperty,new Binding("Status")));
            list.ItemContainerStyle = style;
            var menu = new ContextMenu();
            var leave = new MenuItem { Header = T("Leave out of weekly updates") };
            var include = new MenuItem { Header = T("Include in weekly updates") };
            leave.Click += (s,e) => Exclude(true); include.Click += (s,e) => Exclude(false);
            menu.Items.Add(leave); menu.Items.Add(include);
            list.ContextMenu = menu;
            list.ContextMenuOpening += (s,e) => {
                var selected = list.SelectedItems.Cast<Item>().ToList();
                if (active != null || selected.Count == 0) { e.Handled = true; return; }
                leave.IsEnabled = rules == null || selected.Any(i => !rules.Excluded.Contains(i.Id));
                include.IsEnabled = rules == null || selected.Any(i => rules.Excluded.Contains(i.Id));
            };
            body.Children.Add(list); body.Children.Add(splitter); body.Children.Add(log); Layout(false);
            root.Children.Add(body);
            Loaded += (s,e) => { ShowSchedule(); Execute(false); };
            Closing += (s,e) => {
                if (active == null) return;
                e.Cancel = true;
                if (updating && !closing && !Ui.Ask(this,T("Updates are still running. Stop and close?"))) return;
                if (active == null) { e.Cancel = false; return; }
                closing = true; active.Cancel();
            };
        }
        void Layout(bool right)
        {
            side = right; body.ColumnDefinitions.Clear(); body.RowDefinitions.Clear();
            splitter.ResizeDirection = side ? GridResizeDirection.Columns : GridResizeDirection.Rows;
            splitter.ResizeBehavior = GridResizeBehavior.PreviousAndNext;
            foreach (var size in new[]{new GridLength(2,GridUnitType.Star),new GridLength(8),new GridLength(1,GridUnitType.Star)})
                if (side) body.ColumnDefinitions.Add(new ColumnDefinition { Width = size });
                else body.RowDefinitions.Add(new RowDefinition { Height = size });
            Grid.SetRow(log,side ? 0 : 2); Grid.SetColumn(log,side ? 2 : 0);
            Grid.SetRow(splitter,side ? 0 : 1); Grid.SetColumn(splitter,side ? 1 : 0);
        }
        void Log(string line)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => Log(line))); return; }
            if (log.Text.Length > 250000) log.Text = log.Text.Substring(100000);
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + line + Environment.NewLine);
            log.ScrollToEnd();
        }
        void ShowSchedule()
        {
            try
            {
                var q = UpdateSchedule.Query();
                schedule.Text = q == null ? T("Automatic updates are off.") : T("Automatic updates:") + " " + q.Describe() + (q.Enabled ? "" : " (" + T("disabled") + ")");
            }
            catch(Exception e) { schedule.Text = T("Task Scheduler could not be read:") + " " + e.Message; }
        }
        void Schedule()
        {
            if(Shell!=null){Shell.ShowPage(new ScheduleDialog());return;}
            using(var d = new ScheduleDialog()) d.ShowDialog(this);
            ScheduleChanged();
        }
        internal void ScheduleChanged(){ShowSchedule();if(active==null)Refresh();}
        void Exclude(bool exclude)
        {
            if (active != null || list.SelectedItems.Count == 0) return;
            if (!AppUpdater.SetExcluded(list.SelectedItems.Cast<Item>().Select(i => i.Id),exclude))
                Ui.Warn(this,T("The setting could not be saved (settings.ini is in use). Try again."));
            Refresh();
        }
        void Refresh()
        {
            var next = AppUpdater.LoadRules();
            foreach(Item i in list.Items) i.Refresh(rules,next,false);
            rules = next;
        }
        void SelectAll(bool tick)
        {
            if (active == null) foreach(Item i in list.Items) i.Selected = tick;
        }
        async void Execute(bool update)
        {
            if (active != null) return;
            active = new CancellationTokenSource(); updating = update;
            list.IsEnabled = false; stop.IsEnabled = true;
            foreach(var button in mutable) button.IsEnabled = false;
            bar.IsIndeterminate = !update; bar.Value = 0;
            try
            {
                if (update) await Update(active.Token); else await Scan(active.Token);
            }
            catch(OperationCanceledException) { status.Text = T("Cancelled"); }
            catch(Exception ex) { status.Text = ex.Message; Log(ex.Message); }
            finally
            {
                active.Dispose(); active = null; updating = false;
                bar.IsIndeterminate = false;
                list.IsEnabled = true; stop.IsEnabled = false;
                foreach(var button in mutable) button.IsEnabled = true;
                if (closing) Close();
            }
        }
        async Task Scan(CancellationToken token)
        {
            list.Items.Clear();
            status.Text = T("Looking for updates…");
            if (!Winget.IsAvailable) { status.Text = T("winget was not found on this PC."); return; }
            rules = AppUpdater.LoadRules();
            var cut = new List<TableParser.Row>();
            var result = await AppUpdater.ListAsync(token,cut);
            token.ThrowIfCancellationRequested();
            foreach(var row in result)
            {
                var item = new Item { Row = row };
                item.Refresh(null,rules,true); list.Items.Add(item);
            }
            status.Text = result.Count == 0 && cut.Count == 0 ? T("Everything is up to date.") : F("{0} update(s) available.",result.Count);
            if (cut.Count > 0) status.Text += L(" Incomplete package IDs skipped: "," Пропуснати непълни идентификатори: ") + cut.Count;
            Log(status.Text);
            if (rules == null) Log(T("Your OrclWAMP settings could not be read – nothing is ticked. Click \"Check again\" in a moment."));
        }
        async Task Update(CancellationToken token)
        {
            var queue = list.Items.Cast<Item>().Where(i => i.Selected).ToArray();
            if (queue.Length == 0) { status.Text = T("No apps are ticked."); return; }
            var gate = AppUpdater.TryLock();
            if (gate == null) { status.Text = T("Automatic app updates are running in the background right now. Try again when they have finished."); return; }
            try
            {
                using var busy = Ui.Busy();
                Ui.KeepAwake(true); bar.Maximum = queue.Length;
                int ok = 0;
                foreach(var i in queue)
                {
                    if (token.IsCancellationRequested) { i.SetStatus(T("Skipped (stopped)"),Ink); continue; }
                    i.SetStatus(T("Updating…"),Colors.Busy); list.ScrollIntoView(i);
                    status.Text = F("Updating {0} of {1}: {2}",bar.Value + 1,queue.Length,i.Name);
                    Log(i.Name + " (" + i.Id + ") " + i.Installed + " → " + i.Available);
                    var r = await AppUpdater.UpgradeAsync(i.Row,Log,token);
                    i.Outcome = Winget.Classify(r);
                    var text = i.Outcome == InstallOutcome.AlreadyInstalled ? T("Up to date") : Winget.Describe(r);
                    var good = AppUpdater.IsGood(i.Outcome.Value);
                    if (good) { ok++; i.Selected = false; }
                    i.SetStatus(text,good ? Colors.Good : Colors.Error);
                    Log(text); bar.Value++;
                    try
                    {
                        Directory.CreateDirectory(AppUpdater.LogDir);
                        File.AppendAllText(Path.Combine(AppUpdater.LogDir,"manager.log"),DateTime.Now.ToString("s") + "   " + T("App updates") + "   " + i.Id + "   " + text + Environment.NewLine);
                    }
                    catch(Exception ex) { Log(ex.Message); }
                }
                status.Text = F("{0} updated, {1} failed or skipped.",ok,queue.Length - ok);
                Log(status.Text);
            }
            finally { AppUpdater.Unlock(gate); Ui.KeepAwake(false); }
        }
    }
}
