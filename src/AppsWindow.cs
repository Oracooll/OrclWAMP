using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace OrclWAMP
{
    internal sealed class AppsWindow : Window
    {
        internal enum ActionKind { Install, Remove, Reinstall, Update }
        internal sealed class Item
        {
            public string Name { get; set; }
            public string Id { get; set; }
            public string Version { get; set; }
            public string Available { get; set; }
        }
        static string L(string en,string bg) => Lang.IsBg ? bg : en;
        static string HistoryFile => Path.Combine(AppUpdater.LogDir,"manager.log");
        readonly DockPanel root = new DockPanel { Margin = new Thickness(22) };
        readonly TextBox query = new TextBox { Width = 235, Padding = new Thickness(6), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0,4,8,4) };
        readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,7,0,0) };
        readonly DataGrid grid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
            RowHeight = 32, ColumnHeaderHeight = 34, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HeadersVisibility = DataGridHeadersVisibility.Column, SelectionMode = DataGridSelectionMode.Extended };
        readonly List<Button> actions = new List<Button>();
        readonly Button stop;
        readonly Button remove, reinstall, upgrade, install;
        bool installed, busy, mutating, stopAfter;
        CancellationTokenSource cancel;

        static Brush Paint(System.Drawing.Color c) => new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));
        public AppsWindow()
        {
            Title = L("Application manager","Управление на приложения") + "  ·  OrclWAMP";
            Width = 1070; Height = 680; MinWidth = 610; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI"); FontSize = 14;
            Background = Paint(Theme.Back); Foreground = Paint(Theme.Text); Content = root;
            var header = new TextBlock { Text = L("Applications","Приложения") + "    /    winget", FontSize = 24, FontWeight = FontWeights.SemiBold };
            DockPanel.SetDock(header,Dock.Top); root.Children.Add(header);
            var top = Bar(Dock.Top); top.Children.Add(query);
            query.ToolTip = L("Search by name or package ID","Търсене по име или идентификатор");
            query.KeyDown += (s,e) => { if (e.Key == Key.Enter && !busy) Run(() => LoadList(false)); };
            Add(top,L("Search catalogue","Търси в каталога"),() => LoadList(false));
            Add(top,L("Installed","Инсталирани"),() => LoadList(true));
            Add(top,L("★ Favourites","★ Любими"),() => {
                SetRows(Favourites().OrderBy(x => x).Select(id => new Item { Id=id, Name=id }),false);
                return Task.CompletedTask;
            });
            Add(top,L("History","История"),() => {
                var history = File.Exists(HistoryFile) ? string.Join("\n",File.ReadLines(HistoryFile).Reverse().Take(250)) : L("No actions yet.","Все още няма действия.");
                ShowText(L("Latest actions","Последни действия"),history);
                return Task.CompletedTask;
            });
            stop = Add(top,Lang.T("Cancel"),() => Task.CompletedTask,true);
            stop.IsEnabled = false;
            DockPanel.SetDock(status,Dock.Bottom); root.Children.Add(status);
            var bottom = Bar(Dock.Bottom);
            install = Add(bottom,L("Install","Инсталирай"),() => Change(ActionKind.Install));
            upgrade = Add(bottom,L("Update","Обнови"),() => Change(ActionKind.Update));
            reinstall = Add(bottom,L("Reinstall","Преинсталирай"),() => Change(ActionKind.Reinstall));
            remove = Add(bottom,L("Uninstall","Деинсталирай"),() => Change(ActionKind.Remove));
            Add(bottom,L("Details & versions","Детайли и версии"),Details);
            Add(bottom,L("★ Toggle","★ Промени"),() => {
                var set = Favourites();
                foreach(var id in Selected().Select(x => x.Id)) if (!set.Remove(id)) set.Add(id);
                SaveResult(AppSettings.Set("ManagerFavourites",string.Join("|",set)));
                return Task.CompletedTask;
            });
            Add(bottom,L("Skip weekly","Пропусни седмично"),() => Rule(true));
            Add(bottom,L("Allow weekly","Разреши седмично"),() => Rule(false));
            grid.Background = Paint(Theme.Surface); grid.Foreground = Paint(Theme.Text);
            grid.RowBackground = Paint(Theme.Surface); grid.AlternatingRowBackground = Paint(Theme.HeaderBack);
            grid.HorizontalGridLinesBrush = Paint(Theme.Border);
            grid.ColumnHeaderStyle = new Style(typeof(System.Windows.Controls.Primitives.DataGridColumnHeader))
            {
                Setters = { new Setter(Control.BackgroundProperty, Paint(Theme.HeaderBack)), new Setter(Control.ForegroundProperty, Paint(Theme.Text)),
                    new Setter(Control.PaddingProperty,new Thickness(5)) }
            };
            Column("Name", L("Application","Приложение"),3);
            Column("Id", L("Package ID","Идентификатор"),3);
            Column("Version",Lang.T("Version"),1.4);
            Column("Available",L("Available","Налична"),1.4);
            root.Children.Add(grid);
            Closing += (s,e) => { if (busy) { e.Cancel = true; Stop(); } };
            SetRows(Enumerable.Empty<Item>(),false);
            status.Text = L("Enter a search term or load installed winget packages. Use Ctrl or Shift to select several rows.",
                "Въведете име или заредете инсталираните winget пакети. Използвайте Ctrl или Shift за групов избор.");
            Loaded += (s,e) => query.Focus();
        }
        void Column(string prop,string label,double weight) => grid.Columns.Add(new DataGridTextColumn {
            Header = label, Binding = new Binding(prop), Width = new DataGridLength(weight,DataGridLengthUnitType.Star), MinWidth = 96 });
        WrapPanel Bar(Dock dock)
        {
            var bar = new WrapPanel { Margin = new Thickness(0,8,0,8) };
            DockPanel.SetDock(bar,dock); root.Children.Add(bar); return bar;
        }
        Button Add(Panel bar,string label,Func<Task> work,bool isStop = false)
        {
            var b = new Button { Content = label, Padding = new Thickness(10,6,10,6), Margin = new Thickness(0,4,7,4) };
            b.Click += (s,e) => { if (isStop) Stop(); else Run(work); };
            bar.Children.Add(b);
            if (!isStop) actions.Add(b);
            return b;
        }
        void Stop()
        {
            if (mutating) { stopAfter = true; status.Text = L("Stopping after this app…","Спиране след това приложение…"); }
            else cancel?.Cancel();
        }
        void Enable()
        {
            foreach(var b in actions) b.IsEnabled = !busy;
            query.IsEnabled = grid.IsEnabled = !busy;
            stop.IsEnabled = busy;
            remove.IsEnabled = reinstall.IsEnabled = upgrade.IsEnabled = installed && !busy;
            install.IsEnabled = !installed && !busy;
        }
        async void Run(Func<Task> work)
        {
            if (busy) return;
            busy = true; stopAfter = false; cancel = new CancellationTokenSource();
            Enable();
            try { await work(); }
            catch(Exception ex) { status.Text = ex.Message; }
            finally { cancel.Dispose(); cancel = null; busy = false; mutating = false; Enable(); }
        }
        static HashSet<string> Favourites() => new HashSet<string>(((AppSettings.Snapshot() ??
            throw new IOException(L("Cannot read settings.","Неуспешно четене на настройки."))).TryGetValue("ManagerFavourites",out var saved)
            ? saved : "").Split('|').Where(Scanner.SafeId),StringComparer.OrdinalIgnoreCase);
        void SaveResult(bool saved) => status.Text = saved ? L("Preferences saved.","Настройките са запазени.") : L("Could not save preferences.","Грешка при запис.");
        Task Rule(bool skip) { SaveResult(AppUpdater.SetExcluded(Selected().Select(x => x.Id),skip)); return Task.CompletedTask; }
        void SetRows(IEnumerable<Item> rows,bool local)
        {
            grid.ItemsSource = rows.ToList(); installed = local; Enable();
            status.Text = L("Packages found","Намерени пакети") + "   " + grid.Items.Count;
        }
        Item[] Selected()
        {
            var selected = grid.SelectedItems.Cast<Item>().ToArray();
            if (selected.Length == 0) throw new InvalidOperationException(L("Select a package first.","Първо изберете пакет."));
            return selected;
        }
        async Task<ProcResult> Query(string args)
        {
            status.Text = L("Reading winget…","Четене от winget…");
            var r = await Winget.RunAsync(args + " --source winget --accept-source-agreements" + Winget.NoInteract,null,cancel.Token,TimeSpan.FromMinutes(3));
            cancel.Token.ThrowIfCancellationRequested();
            if (r.ExitCode != 0 || r.TimedOut || r.StartFailed) throw new IOException(Winget.Describe(r));
            return r;
        }
        internal static IEnumerable<Item> Parse(string output) => TableParser.Parse(output)
            .Where(x => Scanner.SafeId(x.Id))
            .GroupBy(x => x.Id,StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First()).Select(r => new Item { Name = r.Name, Id = r.Id, Version = r.Version, Available = r.Available });
        async Task LoadList(bool local)
        {
            var q = query.Text.Trim();
            if (!local && (q.Length < 2 || q.StartsWith("-") || q.Any(char.IsControl)))
                throw new InvalidOperationException(L("Enter at least two characters.","Въведете поне два символа."));
            SetRows(Enumerable.Empty<Item>(),false);
            var r = await Query(local ? "list" : "search --query " + Winget.Quote(q));
            SetRows(Parse(r.Output),local);
        }
        void ShowText(string heading,string text)
        {
            new Window { Owner = this, Title = heading, Width = 760, Height = 520, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new TextBox { IsReadOnly = true, Text = text, Padding = new Thickness(14), FontFamily = new FontFamily("Consolas"),
                    FontSize = 14, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } }.ShowDialog();
        }
        async Task Details()
        {
            var selected = Selected();
            if (selected.Length != 1) throw new InvalidOperationException(L("Select one package.","Изберете един пакет."));
            var args = "show --id " + Winget.Quote(selected[0].Id) + " --exact";
            var details = await Query(args);
            var versions = await Query(args + " --versions");
            status.Text = selected[0].Id;
            ShowText(status.Text,details.Output + "\n\n" + versions.Output);
        }
        internal static string Command(ActionKind action, Item item)
        {
            var id = item.Id;
            if (!Scanner.SafeId(id)) throw new ArgumentException("ID");
            switch(action)
            {
                case ActionKind.Install: return Winget.InstallArgs(id,"winget",null) + " --no-upgrade";
                case ActionKind.Update: return Winget.UpgradeArgs(id,"winget");
                case ActionKind.Reinstall:
                    if (!Scanner.SafeId(item.Version) || !Winget.IsPinnableVersion(item.Version))
                        throw new InvalidOperationException(id + " · " + L("Cannot determine installed version.","Неизвестна инсталирана версия."));
                    return Winget.InstallArgs(id,"winget",item.Version) + " --force";
                case ActionKind.Remove: return "uninstall --id " + Winget.Quote(id) + " --exact --source winget --accept-source-agreements" + Winget.NoInteract;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        async Task Change(ActionKind action)
        {
            var items = Selected();
            var commands = items.Select(i => Command(action,i)).ToArray();
            var label = (action == ActionKind.Remove ? remove : action == ActionKind.Reinstall ? reinstall : action == ActionKind.Update ? upgrade : install).Content.ToString();
            var warning = action == ActionKind.Remove ? L("Application data may be removed.","Възможно е да бъдат изтрити данни.") :
                L("Proceed and accept the package agreements?","Продължавате ли с приемане на условията на пакетите?");
            var review = new Window { Owner = this, Title = label, Width = 640, Height = 420, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var box = new DockPanel { Margin = new Thickness(16) };
            var title = new TextBlock { Text = label + "  (" + items.Length + ")\n" + warning, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,10) };
            DockPanel.SetDock(title,Dock.Top); box.Children.Add(title);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,12,0,0) };
            DockPanel.SetDock(buttons,Dock.Bottom); box.Children.Add(buttons);
            var ok = new Button { Content = label, Padding = new Thickness(14,7,14,7) };
            ok.Click += (s,e) => review.DialogResult = true;
            buttons.Children.Add(ok); buttons.Children.Add(new Button { IsCancel = true, Content = Lang.T("Cancel"), Padding = ok.Padding, Margin = new Thickness(8,0,0,0) });
            box.Children.Add(new ListBox { ItemsSource = items.Select(i => i.Id + "    " + i.Version).ToArray() });
            review.Content = box;
            if (review.ShowDialog() != true) return;
            var gate = AppUpdater.TryLock();
            if (gate == null) throw new InvalidOperationException(L("An update is in progress.","Извършва се обновяване."));
            mutating = true;
            var results = new List<string>();
            try
            {
                Directory.CreateDirectory(AppUpdater.LogDir);
                for (int i = 0; i < items.Length && !stopAfter; i++)
                {
                    status.Text = label + "   " + (i+1) + "/" + items.Length + "   " + items[i].Id;
                    var r = await Winget.RunAsync(commands[i],null,CancellationToken.None,AppUpdater.PerAppTimeout);
                    string line = DateTime.Now.ToString("s") + "   " + label + "   " + items[i].Id + "   " +
                        (r.ExitCode == 0 && !r.TimedOut ? "OK" : Winget.Describe(r));
                    results.Add(line);
                    try { File.AppendAllText(HistoryFile,line + Environment.NewLine); }
                    catch (Exception ex) { results.Add(ex.Message); }
                    if (r.TimedOut || r.StartFailed || Winget.Classify(r) == InstallOutcome.RebootRequired) break;
                }
            }
            finally { AppUpdater.Unlock(gate); mutating = false; SetRows(Enumerable.Empty<Item>(),false); }
            status.Text = L("Refresh the list to see changes.","Обновете списъка, за да видите промените.");
            ShowText(label,string.Join("\n",results));
        }
    }
}
