using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Color = System.Drawing.Color;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class ManualAppsForm : PackagePicker
    {
        internal sealed class Row : INotifyPropertyChanged
        {
            public ManualApp App;
            public LinkKind Kind;
            public string Url, Note, File;
            public string Name => App.Name;
            public string Version => App.Version;
            public string Publisher => App.Publisher;
            public string Link => Downloads.KindText(Kind);
            public bool Tick { get; set; } = true;
            public string Status { get; private set; }
            public Brush TextColor { get; private set; } = Ink;
            public bool CanDownload => Kind == LinkKind.Direct || Kind == LinkKind.Custom;
            public bool HasLink => Kind != LinkKind.None;
            public string Hint => (HasLink ? Url : T("No download link OrclWAMP can be sure of – right-click > Set download link…")) + "\n" + Status;
            public event PropertyChangedEventHandler PropertyChanged;
            public void Set(string message,Color color)
            {
                Status = message;
                TextColor = new SolidColorBrush(System.Windows.Media.Color.FromRgb(color.R,color.G,color.B));
                PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(""));
            }
        }

        internal readonly List<Row> Rows = new List<Row>();
        readonly Action _changed;
        readonly Button _dlTicked, _dlAll, _stop;
        readonly TextBlock info = LabelText("",14);
        CancellationTokenSource _cts;
        bool _running,_closeAfterStop;
        public ManualAppsForm(IList<ManualApp> apps,Action changed,Action openChecklist) : base(T("Manual apps & downloads"),1180,665)
        {
            _changed = changed;
            top.Children.Add(info);
            Column("App","Name",235); Column("Version","Version",110); Column("Publisher","Publisher",155);
            Column("Download link","Link",165); Column("Status","Status",390);
            var style = new Style(typeof(ListViewItem),(Style)FindResource("ClassicRow"));
            style.Setters.Add(new Setter(Control.ForegroundProperty,new Binding("TextColor")));
            style.Setters.Add(new Setter(Control.ToolTipProperty,new Binding("Hint")));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(3,2,3,2)));
            list.ItemContainerStyle = style;
            foreach(var app in apps.OrderBy(x => x.Name,StringComparer.CurrentCultureIgnoreCase))
            {
                var r = new Row { App = app };
                Rows.Add(r); Resolve(r);
            }
            list.ItemsSource = Rows; list.ContextMenu = Menu();
            list.ContextMenuOpening += (s,e) => { if (_running || list.SelectedItems.Count == 0) e.Handled = true; };
            _dlTicked = ActionButton(T("Download ticked"),() => Start(() => DownloadManyAsync(Rows.Where(r => r.Tick).ToList())),true);
            _dlAll = ActionButton(T("Download all"),() => Start(() => DownloadManyAsync(Rows.ToList())));
            _stop = ActionButton(T("Stop"),() => _cts?.Cancel()); _stop.IsEnabled = false;
            buttons.Children.Add(_dlTicked); buttons.Children.Add(_dlAll); buttons.Children.Add(_stop);
            buttons.Children.Add(ActionButton(T("Open downloads folder"),OpenFolder));
            if (openChecklist != null) buttons.Children.Add(ActionButton(T("Printable checklist"),openChecklist));
            Summarize();
            Closing += (s,e) => { if (_running) { e.Cancel = true; _closeAfterStop = true; _cts?.Cancel(); } };
        }
        void Summarize()
        {
            info.Text = F("{0} apps can't be installed by winget.  {1} can be downloaded directly, {2} have an official download page, {3} have no link OrclWAMP can be sure of.",
                Rows.Count, Rows.Count(r => r.CanDownload),Rows.Count(r => r.HasLink && !r.CanDownload),Rows.Count(r => !r.HasLink)) + "\r\n" +
                F("Double-click an app to download it (or open its page). Right-click to set your own link. Files are saved to: {0}", Downloads.DownloadFolder);
        }
        async void Start(Func<Task> work)
        {
            if (_running) return;
            try { await work(); }
            catch(Exception ex) { status.Text = ex.Message; }
        }
        protected override void ActivateRow(object selected) => Start(() => ActivateAsync((Row)selected));
        List<Row> Selected() => list.SelectedItems.Cast<Row>().ToList();
        ContextMenu Menu()
        {
            var menu = new ContextMenu();
            void ActionItem(string name,Action action)
            {
                var item = new MenuItem { Header = T(name) };
                item.Click += (s,e) => {
                    if (_running || list.SelectedItems.Count == 0) return;
                    try { action(); } catch(Exception ex) { status.Text = ex.Message; }
                };
                menu.Items.Add(item);
            }
            ActionItem("Download / open link",() => Start(() => Selected().Count == 1 ? ActivateAsync(Selected()[0],false) : DownloadManyAsync(Selected())));
            ActionItem("Run downloaded installer",() => { var r = Selected().FirstOrDefault(x => File.Exists(x.File)); if (r != null) Run(r); });
            ActionItem("Show file in folder",() => {
                var r = Selected().FirstOrDefault(x => File.Exists(x.File));
                if (r != null) Process.Start("explorer.exe","/select," + Winget.Quote(r.File))?.Dispose();
            });
            menu.Items.Add(new Separator());
            ActionItem("Set download link…",() => EditLink(Selected()[0]));
            ActionItem("Copy link",() => { var r = Selected().FirstOrDefault(x => x.HasLink); if (r != null) Clipboard.SetText(r.Url); });
            ActionItem("Open publisher website",() => {
                var r = Selected().FirstOrDefault(x => Downloads.IsWebUrl(x.App.Homepage));
                if (r != null) Ui.Open(r.App.Homepage.Trim()); else Ui.Info(this,T("No publisher website is known for this app."));
            });
            ActionItem("Search the web for this app",() => Ui.Open(Downloads.SearchUrl(Selected()[0].Name)));
            return menu;
        }
        void Resolve(Row r)
        {
            r.Kind = Downloads.Resolve(r.App,out r.Url,out r.Note);
            r.File = null;
            r.Set(r.Note.Length > 0 ? Lang.Note(r.Note) : r.HasLink ? "" : T("Install manually (right-click for options)"),r.HasLink ? Theme.Text : Theme.Muted);
        }
        void SetStatus(Row r,string text,Func<Color> color)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => SetStatus(r,text,color))); return; }
            r.Set(text,color());
        }

        async Task ActivateAsync(Row r, bool runIfDownloaded = true)
        {
            if (_running) return;
            if (runIfDownloaded && r.File != null && File.Exists(r.File)) { Run(r); return; }
            if (!r.HasLink) { EditLink(r); return; }
            await RunBatchAsync(new List<Row> { r }, askForPages: false);
        }

        async Task DownloadManyAsync(List<Row> rows)
        {
            if (_running) return;
            if (rows.Count == 0) { Ui.Info(this, T("No apps are ticked.")); return; }
            await RunBatchAsync(rows, askForPages: true);
        }

        async Task RunBatchAsync(List<Row> rows, bool askForPages)
        {
            using var busy = Ui.Busy();
            _running = true;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _dlTicked.IsEnabled = _dlAll.IsEnabled = false;
            _stop.IsEnabled = true;
            int downloaded = 0, opened = 0, failed = 0;
            try
            {
                var files = rows.Where(r => r.CanDownload).ToList();
                for (int i = 0; i < files.Count && !ct.IsCancellationRequested; i++)
                {
                    var r = files[i];
                    status.Text = F("Downloading {0} of {1}: {2}", i + 1, files.Count, r.App.Name);
                    var res = await DownloadOneAsync(r, ct);
                    if (res == 1) downloaded++; else if (res == 2) opened++; else if (res == 0) failed++;
                }

                var pages = rows.Where(r => r.HasLink && !r.CanDownload).ToList();
                if (pages.Count > 0 && !ct.IsCancellationRequested &&
                    (!askForPages || Ui.Ask(this, F("{0} app(s) can't be downloaded directly – they have an official download page instead.\r\n\r\nOpen these pages in your browser now?", pages.Count))))
                {
                    foreach (var r in pages)
                    {
                        if (ct.IsCancellationRequested) break;
                        Ui.Open(r.Url);
                        SetStatus(r, r.Kind == LinkKind.WebApp ? T("Opened web app – install it from the browser menu") : T("Opened download page"), () => Theme.Busy);
                        opened++;
                        await Task.Delay(400);
                    }
                }

                int none = rows.Count(r => !r.HasLink);
                status.Text = ct.IsCancellationRequested ? T("Stopped.")
                    : none > 0 ? F("{0} downloaded, {1} page(s) opened, {2} failed, {3} without a link.", downloaded, opened, failed, none)
                               : F("{0} downloaded, {1} page(s) opened, {2} failed.", downloaded, opened, failed);
                if (askForPages && !ct.IsCancellationRequested && (downloaded > 0 || none > 0))
                {
                    var msg = downloaded > 0 ? F("{0} installer(s) saved to:\r\n{1}\r\n\r\nDouble-click an app in the list to run its installer.", downloaded, Downloads.DownloadFolder) : "";
                    if (none > 0) msg += (msg.Length > 0 ? "\r\n\r\n" : "") + F("{0} app(s) have no link OrclWAMP can be sure of. Right-click them to search the web or set your own link.", none);
                    Ui.Info(this, msg);
                }
            }
            finally
            {
                _running = false;
                _stop.IsEnabled = false;
                _dlTicked.IsEnabled = _dlAll.IsEnabled = true;
                _cts.Dispose(); _cts = null;
                if (_closeAfterStop) _ = Dispatcher.BeginInvoke(new Action(Close));
            }
        }

        /// <returns>1 = downloaded, 2 = link was a web page (opened), 0 = failed, -1 = stopped</returns>
        async Task<int> DownloadOneAsync(Row r, CancellationToken ct)
        {
            r.File = null;
            SetStatus(r, T("Downloading…"), () => Theme.Busy);
            try
            {
                var path = await Downloads.DownloadAsync(r.Url, r.App.Name, p => SetStatus(r, T("Downloading…") + " " + p, () => Theme.Busy), ct);
                ct.ThrowIfCancellationRequested();
                if (path == null)
                {
                    Ui.Open(r.Url);
                    SetStatus(r, T("Link is a web page – opened it in the browser"), () => Theme.Warn);
                    return 2;
                }
                r.File = path;
                SetStatus(r, F("Downloaded: {0}  (double-click to install)", Path.GetFileName(path)), () => Theme.Ok);
                return 1;
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                SetStatus(r, T("Stopped"), () => Theme.Muted);
                return -1;
            }
            catch (Exception ex)
            {
                SetStatus(r, F("Download failed: {0}", ex.Message), () => Theme.Fail);
                return 0;
            }
        }

        void Run(Row r)
        {
            if (!Ui.Ask(this, F("Run the installer for {0}?\r\n\r\n{1}", r.App.Name, r.File))) return;
            try { Process.Start(new ProcessStartInfo(r.File) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(r.File) })?.Dispose(); }
            catch (Exception ex) { Ui.Warn(this, T("Could not start the installer:") + "\r\n" + ex.Message); }
        }

        void EditLink(Row r)
        {
            var current = r.Kind == LinkKind.Custom ? r.Url : "";
            var url = Prompt(F("Download link for {0}", r.App.Name),
                T("Paste a download link (a direct installer link or the official download page).\r\nLeave empty to remove your link."), current);
            if (url == null) return;
            url = url.Trim();
            if (url.Length > 0 && !Downloads.IsWebUrl(url)) { Ui.Warn(this, T("That isn't a web address (it must start with https:// or http://).")); return; }
            r.App.DownloadUrl = url;
            Resolve(r);
            Summarize();
            _changed?.Invoke();
        }

        string Prompt(string title,string text,string value)
        {
            var dialog = new ClassicDialog { Title = title, Owner = this, Width = 640, Height = 260,
                MinWidth = 390, MinHeight = 210, Background = CanvasColor, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var body = new StackPanel { Margin = new Thickness(10) };
            body.Children.Add(Heading(title)); dialog.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            body.Children.Add(LabelText(text));
            var field = new TextBox { Text = value, Padding = new Thickness(6), FontSize = 12, Margin = new Thickness(6) };
            body.Children.Add(field);
            var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            body.Children.Add(actions);
            var ok = ActionButton(T("OK"),() => dialog.DialogResult = true,true);
            ok.IsDefault = true;
            var cancel = ActionButton(T("Cancel"),() => dialog.DialogResult = false);
            cancel.IsCancel = true;
            actions.Children.Add(ok); actions.Children.Add(cancel);
            dialog.Loaded += (s,e) => field.Focus();
            return dialog.ShowDialog() == true ? field.Text : null;
        }
        static void OpenFolder()
        {
            Directory.CreateDirectory(Downloads.DownloadFolder);
            Ui.Open(Downloads.DownloadFolder);
        }
    }
}
