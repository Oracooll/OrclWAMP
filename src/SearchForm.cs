using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal abstract class PackagePicker : Window, Forms.IWin32Window, IDisposable
    {
        protected readonly ListView list = new ListView { FontSize = 14, Background = Paper, Foreground = Ink, SelectionMode = SelectionMode.Extended };
        protected readonly TextBlock status = LabelText("",14);
        protected readonly WrapPanel buttons = new WrapPanel();
        protected readonly StackPanel top = new StackPanel();
        readonly GridView view = new GridView();
        public IntPtr Handle => new WindowInteropHelper(this).Handle;
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            if (owner is Window w) Owner = w;
            else new WindowInteropHelper(this).Owner = owner.Handle;
            return base.ShowDialog() == true ? Forms.DialogResult.OK : Forms.DialogResult.Cancel;
        }
        public void Dispose() { if (IsVisible) Close(); }
        protected PackagePicker(string title,double width,double height)
        {
            Title = title; Width = width; Height = height; MinWidth = 640; MinHeight = 450;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = CanvasColor;
            var panel = new DockPanel { Margin = new Thickness(18) };
            Content = panel;
            DockPanel.SetDock(top,Dock.Top); panel.Children.Add(top);
            top.Children.Add(LabelText(title,23,true));
            DockPanel.SetDock(buttons,Dock.Bottom); panel.Children.Add(buttons);
            DockPanel.SetDock(status,Dock.Bottom); panel.Children.Add(status);
            panel.Children.Add(list); list.View = view;
            var cb = new FrameworkElementFactory(typeof(CheckBox));
            cb.SetBinding(CheckBox.IsCheckedProperty,new Binding("Tick") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            cb.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,new Binding("Name"));
            view.Columns.Add(new GridViewColumn { Header = "✓", Width = 42, CellTemplate = new DataTemplate { VisualTree = cb } });
            list.PreviewMouseDoubleClick += (s,e) => {
                if (e.OriginalSource is DependencyObject origin && ItemsControl.ContainerFromElement(list,origin) is ListViewItem item)
                {
                    for (DependencyObject p = origin; p != null && p != item && p is System.Windows.Media.Visual; p = System.Windows.Media.VisualTreeHelper.GetParent(p))
                        if (p is CheckBox) return;
                    e.Handled = true;
                    ActivateRow(item.Content);
                }
            };
            list.KeyDown += (s,e) => {
                if (e.Key == Key.Enter && list.SelectedItem != null) { e.Handled = true; ActivateRow(list.SelectedItem); }
            };
        }
        protected abstract void ActivateRow(object selected);
        protected void Column(string name,string property,int width) =>
            view.Columns.Add(new GridViewColumn { Header = T(name), DisplayMemberBinding = new Binding(property), Width = width });
    }

    internal sealed class SearchForm : PackagePicker
    {
        internal sealed class Item : INotifyPropertyChanged
        {
            public TableParser.Row Row;
            bool tick;
            public bool Tick
            {
                get => tick;
                set { if (tick != value) { tick = value; PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Tick))); } }
            }
            public event PropertyChangedEventHandler PropertyChanged;
            public string Name => Row.Name;
            public string Id => Row.Id;
            public string Version => Row.Version;
            public string Source => string.IsNullOrEmpty(Row.Source) ? "winget" : Row.Source;
            public AppEntry ToEntry() => new AppEntry { Name = Name, Id = Id, Version = Version, Source = Source,
                Category = Source.Equals("msstore",StringComparison.OrdinalIgnoreCase) ? AppCategory.Store : AppCategory.Winget };
        }
        readonly TextBox query = new TextBox { Width = 340, Padding = new Thickness(7), FontSize = 15, VerticalAlignment = VerticalAlignment.Center };
        readonly Button search,add;
        CancellationTokenSource active;
        public List<AppEntry> Result { get; } = new List<AppEntry>();
        public SearchForm() : base(T("Add apps from winget"),900,590)
        {
            var bar = new WrapPanel();
            top.Children.Add(bar);
            bar.Children.Add(LabelText(T("Search winget:"))); bar.Children.Add(query);
            search = ActionButton(T("Search"),Search,true);
            bar.Children.Add(search);
            Column("Name","Name",290); Column("Package ID","Id",270); Column("Version","Version",122); Column("Source","Source",100);
            status.Text = T("Type a name (e.g. \"firefox\") and press Enter.");
            add = ActionButton(T("Add ticked apps"),Accept,true);
            var cancel = ActionButton(T("Cancel"),Close); cancel.IsCancel = true;
            buttons.Children.Add(add); buttons.Children.Add(cancel);
            Loaded += (s,e) => query.Focus();
            query.KeyDown += (s,e) => { if (e.Key == Key.Enter) { e.Handled = true; Search(); } };
            Closed += (s,e) => active?.Cancel();
        }
        protected override void ActivateRow(object selected)
        {
            foreach(Item i in list.SelectedItems) i.Tick = !i.Tick;
        }
        internal static List<Item> Parse(string output,out int hidden)
        {
            var rows = TableParser.Parse(output);
            var accepted = rows.Where(r => Scanner.SafeId(r.Id) && (r.Source.Length == 0 || Scanner.SafeId(r.Source)))
                .Select(r => new Item { Row = r }).GroupBy(i => i.Source + "|" + i.Id,StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First()).ToList();
            hidden = rows.Count - accepted.Count; return accepted;
        }
        async void Search()
        {
            if (active != null) return;
            var q = query.Text.Trim();
            if (q.Length < 2) { status.Text = T("Type at least 2 characters."); return; }
            if (q.StartsWith("-") || q.Any(char.IsControl)) { status.Text = L("Invalid search text.","Невалидно търсене."); return; }
            active = new CancellationTokenSource();
            var ct = active.Token;
            query.IsEnabled = search.IsEnabled = add.IsEnabled = false;
            status.Text = T("Searching…"); list.ItemsSource = null;
            try
            {
                var r = await Winget.RunAsync("search --query " + Winget.Quote(q) + " --accept-source-agreements" + Winget.NoInteract,null,ct,TimeSpan.FromMinutes(3));
                if (ct.IsCancellationRequested) return;
                if (r.TimedOut || r.StartFailed || (r.ExitCode != 0 && unchecked((uint)r.ExitCode) != 0x8A150014))
                { status.Text = Winget.Describe(r); return; }
                var rows = Parse(r.Output,out var hidden);
                list.ItemsSource = rows;
                status.Text = (rows.Count == 0 ? T("No packages found.") : F("{0} result(s). Tick the apps to add (double-click toggles).",rows.Count))
                    + (hidden > 0 ? "  " + F("{0} result(s) hidden – search more specifically.",hidden) : "");
            }
            catch(Exception ex) { status.Text = ex.Message; }
            finally
            {
                active.Dispose(); active = null;
                query.IsEnabled = search.IsEnabled = add.IsEnabled = true;
                if (IsVisible) query.Focus();
            }
        }
        void Accept()
        {
            Result.AddRange(list.Items.Cast<Item>().Where(i => i.Tick).Select(i => i.ToEntry()));
            if (Result.Count == 0) { status.Text = T("Tick at least one app first."); return; }
            DialogResult = true;
        }
    }
}
