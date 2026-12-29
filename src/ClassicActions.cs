using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed partial class ClassicWindow
    {
        internal sealed class Row : INotifyPropertyChanged
        {
            public AppEntry App;
            public Action Changed;
            public bool Selected{
                get=>App.Selected;
                set{if(value==App.Selected)return;App.Selected=value;
                    PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Selected)));Changed();}
            }
            public string Name=>App.Name;
            public string Id=>App.Id;
            public string Version=>App.Version;
            public string Source=>App.Source;
            public string Note=>Lang.Note(App.Note);
            public event PropertyChangedEventHandler PropertyChanged;
        }
        List<AppEntry> apps=new List<AppEntry>();
        CancellationTokenSource job;
        List<string> settingsIds=WinSettings.DefaultIds.ToList(),configIds;
        List<FolderData> folders=new List<FolderData>();
        string password;
        void GridStyle()
        {
            table.Background=table.RowBackground=ColorOf(Theme.Surface);table.Foreground=text;
            table.BorderBrush=ColorOf(Theme.Muted);table.HorizontalGridLinesBrush=Paint(Theme.IsDark?"3A3F47":"D4D8DF");table.BorderThickness=new Thickness(0);
            var header=new Style(typeof(DataGridColumnHeader));
            header.Setters.Add(new Setter(Control.BackgroundProperty,ColorOf(Theme.HeaderBack)));
            header.Setters.Add(new Setter(Control.ForegroundProperty,text));
            header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,1,1,1)));
            header.Setters.Add(new Setter(Control.BorderBrushProperty,edge));
            header.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0,0,1,1)));
            table.ColumnHeaderStyle=header;
            var cells=new Style(typeof(DataGridCell));
            cells.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
            cells.Setters.Add(new Setter(Control.ForegroundProperty,text));
            var selected=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};
            selected.Setters.Add(new Setter(Control.BackgroundProperty,Paint(Theme.IsDark?"214871":"CFE7FF")));
            cells.Triggers.Add(selected);table.CellStyle=cells;
            var widths=table.Columns.Take(4).Select(c=>c.ActualWidth).ToArray();
            table.Columns.Clear();
            var saved=(AppSettings.Get("ClassicGrid")??"").Split(',');
            double[] defaults={300,290,130,82};
            string[] names={"Name","Package ID","Version","Source","Note"};
            string[] fields={"Name","Id","Version","Source","Note"};
            for(int i=0;i<5;i++){
                var panel=new FrameworkElementFactory(typeof(DockPanel));
                if(i==0){
                    var tick=new FrameworkElementFactory(typeof(CheckBox));
                    tick.SetBinding(ToggleButton.IsCheckedProperty,new Binding("Selected"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
                    tick.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
                    tick.SetValue(FrameworkElement.MarginProperty,new Thickness(4,0,0,0));panel.AppendChild(tick);
                }
                var label=new FrameworkElementFactory(typeof(TextBlock));
                label.SetBinding(TextBlock.TextProperty,new Binding(fields[i]));
                label.SetBinding(FrameworkElement.ToolTipProperty,new Binding(fields[i]));
                label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
                label.SetValue(FrameworkElement.MarginProperty,new Thickness(4,0,2,0));
                label.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
                panel.AppendChild(label);
                double width=i==4?1:widths.Length>i&&widths[i]>40?widths[i]:
                    i<saved.Length&&int.TryParse(saved[i],out int n)&&n>=48&&n<=1300?n:defaults[i];
                table.Columns.Add(new DataGridTemplateColumn{Header=T(names[i]),SortMemberPath=fields[i],CanUserSort=true,
                    CellTemplate=new DataTemplate{VisualTree=panel},MinWidth=i==4?130:i==3?82:i==2?80:60,
                    Width=new DataGridLength(width,i==4?DataGridLengthUnitType.Star:DataGridLengthUnitType.Pixel)});
            }
        }
        internal void Display(List<AppEntry> data)
        {
            apps=data;Refresh();
            status.Text=L("Scan complete.","Сканирането завърши.")+"  "+apps.Count(a=>a.IsInstallable)+" winget  ·  "+
                apps.Count(a=>a.Category==AppCategory.NotAvailable)+L(" manual"," за ръчно инсталиране");
        }
        void Refresh()
        {
            var sort=table.Items.SortDescriptions.ToArray();
            table.Items.SortDescriptions.Clear();
            var q=search.Text.Trim();
            bool Contains(string s)=>s.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0;
            table.ItemsSource=apps.Where(a=>(system.IsChecked==true||a.Category!=AppCategory.System)
                &&(view.SelectedIndex==2||(view.SelectedIndex==0)==a.IsInstallable)
                &&(Contains(a.Name)||Contains(a.Id)||Contains(a.Publisher??"")))
                .OrderBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase)
                .Select(a=>new Row{App=a,Changed=Counts}).ToList();
            foreach(var order in sort){
                table.Items.SortDescriptions.Add(order);
                var col=table.Columns.FirstOrDefault(c=>c.SortMemberPath==order.PropertyName);
                if(col!=null)col.SortDirection=order.Direction;
            }
            Counts();
        }
        void Counts()
        {
            var selection=L("Selected ","Избрани ")+apps.Count(a=>a.IsInstallable&&a.Selected)+
                L(" of "," от ")+apps.Count(a=>a.IsInstallable)+" winget   ·   "+apps.Count(a=>!a.IsInstallable&&a.Selected)+
                L(" manual"," в ръчния списък");
            counts.Text=selection+"   ·   "+table.Items.Count+L(" shown"," показани");
            summary.Text=L("New package    ·    ","Нов пакет    ·    ")+selection;
            PreviewApps();
        }
        void Mark(bool? value)
        {
            foreach(Row row in table.Items)row.App.Selected=value??!row.Selected;
            Refresh();
        }
        void MarkSelected()
        {
            var rows=table.SelectedItems.Cast<Row>().ToList();
            if(rows.Count==0)return;
            bool next=!rows[0].Selected;foreach(var row in rows)row.Selected=next;
        }
        async void Run(Func<CancellationToken,Task> work)
        {
            if(job!=null||scanner.Child!=null||package?.Child!=null){SelectTab(scanner.Child??package?.Child??scanner);return;}
            job=new CancellationTokenSource();
            void Busy(bool busy){
                top.IsEnabled=table.IsEnabled=options.IsEnabled=extras.IsEnabled=actions.IsEnabled=!busy;
                cancel.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
            }
            Busy(true);status.Text=L("Working…","Обработка…");
            try{await work(job.Token);}
            catch(OperationCanceledException){status.Text=L("Cancelled.","Отказано.");}
            catch(Exception e){status.Text=e.Message;if(IsVisible&&!closeRequested)Notice.Show(this,e.Message,Title);}
            finally{Busy(false);job.Dispose();job=null;if(closeRequested){closeRequested=false;Close();}}
        }
        void Scan()=>Run(async ct=>{
            Winget.Reset();
            if(!await Task.Run(()=>Winget.IsAvailable)){status.Text=T("winget was not found.");return;}
            ct.ThrowIfCancellationRequested();
            var list=await Scanner.ScanAsync(s=>status.Text=s,ct);
            ct.ThrowIfCancellationRequested();
            var old=apps.ToLookup(a=>a.Id+"|"+a.Name,StringComparer.OrdinalIgnoreCase);
            foreach(var item in list){
                var previous=old[item.Id+"|"+item.Name].FirstOrDefault();
                if(previous!=null){item.Selected=previous.Selected;item.DownloadUrl=previous.DownloadUrl;}
            }
            foreach(var added in apps.Where(a=>a.ManuallyAdded)){
                var match=list.FirstOrDefault(a=>a.IsInstallable==added.IsInstallable&&
                    string.Equals(a.Id,added.Id,StringComparison.OrdinalIgnoreCase)&&(added.IsInstallable||a.Name==added.Name));
                if(match==null)list.Add(added);else match.Selected=added.Selected;
            }
            Display(list);
        });
        async void HandleChoice(Func<Task> choose)
        {
            try{await choose();}
            catch(Exception ex){if(IsVisible)Notice.Show(this,ex.Message,Title);}
        }
        void Catalogue()=>HandleChoice(async ()=>
        {
            using var dialog=new SearchForm();
            if(!await dialog.PickAsync(this))return;
            foreach(var item in dialog.Result)AddApp(item);
            search.Clear();view.SelectedIndex=0;Refresh();
        });
        void AddApp(AppEntry item)
        {
            var found=apps.FirstOrDefault(a=>a.IsInstallable&&string.Equals(item.Id,a.Id,StringComparison.OrdinalIgnoreCase));
            if(found!=null)found.Selected=true;
            else{item.ManuallyAdded=item.Selected=true;apps.Add(item);}
        }
        void Match()=>Run(async ct=>{
            var manual=apps.Where(a=>a.Category==AppCategory.NotAvailable).ToList();
            if(manual.Count==0){status.Text=T("There are no manual-install apps in the list. Scan the PC first.");return;}
            var matches=await Scanner.FindWingetMatchesAsync(manual,(i,n,name)=>status.Text=i+" / "+n+"    "+name,ct);
            ct.ThrowIfCancellationRequested();
            if(matches.Count==0){status.Text=T("No winget packages found for the manual apps.");return;}
            using var dialog=new MatchesForm(matches);
            status.Text=T("No matches used.");
            if(!await dialog.PickAsync(this))return;
            ct.ThrowIfCancellationRequested();
            foreach(var m in dialog.Result){
                if(!apps.Remove(m.Entry))continue;
                string src=string.IsNullOrEmpty(m.Row.Source)?"winget":m.Row.Source;
                AddApp(new AppEntry{Id=m.Row.Id,Name=m.Entry.Name,Source=src,Version=m.Row.Version,
                    Category=src.Equals("msstore",StringComparison.OrdinalIgnoreCase)?AppCategory.Store:AppCategory.Winget});
            }
            Refresh();status.Text=F("{0} app(s) will now be installed with winget.",dialog.Result.Count);
        });
        void Manual()=>HandleChoice(async ()=>
        {
            var map=apps.Where(a=>a.Category==AppCategory.NotAvailable).ToDictionary(a=>a.ToManual());
            if(map.Count==0){status.Text=T("There are no manual-install apps in the list. Scan the PC first.");return;}
            using var dialog=new ManualAppsForm(map.Keys.ToList(),()=>{
                foreach(var kv in map)kv.Value.DownloadUrl=kv.Key.DownloadUrl;
            },()=>MainForm.OpenChecklist(map.Keys.ToList()));
            await dialog.PickAsync(this);
        });
        Manifest Build()
        {
            if(!int.TryParse(timeout.Text,out int minutes)||minutes<5||minutes>240)
                throw new ArgumentException(L("Enter a timeout from 5 to 240 minutes.","Въведете лимит между 5 и 240 минути."));
            return MainForm.BuildManifest(apps,pin.IsChecked==true,admin.IsChecked==true,restart.IsChecked==true,minutes);
        }
        void SaveProfile()
        {
            var m=Build();
            if(m.Packages.Count+m.ManualApps.Count==0)throw new IOException(T("Nothing is selected."));
            var dlg=new Microsoft.Win32.SaveFileDialog{Filter="OrclWAMP|*.orclwamp.json",FileName="Applications.orclwamp.json"};
            if(dlg.ShowDialog(this)!=true)return;
            if(Path.GetFileName(dlg.FileName).Equals(Program.ManifestFileName,StringComparison.OrdinalIgnoreCase))
                throw new IOException(L("Choose a profile name.","Избери име за профила."));
            m.Save(dlg.FileName);AppSettings.Set("LastProfile",dlg.FileName);status.Text=dlg.FileName;
        }
        void LoadProfile()
        {
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="OrclWAMP / winget|*.json"};
            if(dlg.ShowDialog(this)!=true)return;
            var m=Manifest.Load(dlg.FileName);
            if(apps.Count>0 && Notice.Show(this,L("Replace this list?","Замяна на текущия списък?"),Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            ApplyProfile(m);AppSettings.Set("LastProfile",dlg.FileName);status.Text=dlg.FileName;
        }
        void ApplyProfile(Manifest m)
        {
            apps=m.Packages.Select(p=>new AppEntry{Name=p.Name,Id=p.Id,Source=p.Source,Version=p.Version,
                Selected=true,ManuallyAdded=true,Category=p.Source.Equals("msstore",StringComparison.OrdinalIgnoreCase)?AppCategory.Store:AppCategory.Winget}).ToList();
            apps.AddRange(m.ManualApps.Select(p=>new AppEntry{Name=p.Name,Id=p.Id,Publisher=p.Publisher,Homepage=p.Homepage,
                Note=p.Note,DownloadUrl=p.DownloadUrl,Version=p.Version,Category=AppCategory.NotAvailable,Selected=true,ManuallyAdded=true}));
            pin.IsChecked=m.PinVersions;admin.IsChecked=m.RequestAdmin;restart.IsChecked=m.RestartWhenDone;
            timeout.Text=Math.Min(240,Math.Max(5,m.TimeoutMinutes)).ToString();
            search.Clear();view.SelectedIndex=2;Refresh();
        }
        void Export()
        {
            var dlg=new Microsoft.Win32.SaveFileDialog{Filter="CSV|*.csv",FileName="Apps.csv"};
            if(dlg.ShowDialog(this)==true){PackageWriter.WriteCsv(dlg.FileName,apps);status.Text=dlg.FileName;}
        }
        void ChooseSettings()=>HandleChoice(async ()=>
        {
            using var d=new SettingsForm(settingsIds,password!=null);
            if(await d.PickAsync(this)){settingsIds=d.SelectedIds;settings.IsChecked=settingsIds.Count>0;}
        });
        void ChooseConfigs()=>HandleChoice(async ()=>
        {
            using var d=new AppConfigsForm(configIds,password!=null);
            if(await d.PickAsync(this)){configIds=d.SelectedIds;configs.IsChecked=configIds.Count>0;}
        });
        void ChooseFiles()=>HandleChoice(async ()=>
        {
            using var d=new FilesForm(folders.Count==0?null:folders);
            if(await d.PickAsync(this))folders=d.Selected;
            files.IsChecked=folders.Count>0;
        });
        void Protection()
        {
            password=null;
            try{
                if(protect.IsChecked==true)
                    password=PasswordDialog.Ask(this,L("Protect sensitive entries only. To encrypt the full package use Tools → Package protection.",
                        "Защита само на чувствителните записи. За целия пакет използвайте Инструменти → Защита на пакета."),true);
            }finally{
                if(string.IsNullOrWhiteSpace(password)){
                    password=null;protect.IsChecked=false;
                    settingsIds.RemoveAll(id=>WinSettings.Find(id)?.Sensitive==true);
                    configIds?.RemoveAll(id=>AppConfigs.Find(id)?.Sensitive==true);
                }
            }
        }
        PackageWriter.Options Selection()=>new PackageWriter.Options{
                SettingsIds=settings.IsChecked==true?settingsIds:null,
                AppConfigIds=configs.IsChecked==true?configIds??AppConfigs.Detect().Where(d=>!d.Sensitive).Select(d=>d.Id).ToList():null,
                Folders=files.IsChecked==true?folders:null,Password=password};
        void WritePackage()
        {
            var m=Build();
            if(scanner.Child!=null||job!=null){SelectTab(scanner);return;}
            var opt=Selection();
            if(m.Packages.Count+m.ManualApps.Count+(opt.SettingsIds?.Count??0)+(opt.AppConfigIds?.Count??0)+(opt.Folders?.Count??0)==0)
                throw new IOException(T("Nothing is selected."));
            using var dlg=new Forms.FolderBrowserDialog{Description=L("Choose a parent folder for the package.","Изберете родителска папка за пакета.")};
            if(dlg.ShowDialog(this)!=Forms.DialogResult.OK)return;
            var dir=Path.Combine(dlg.SelectedPath,PackageWriter.FolderName+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            if(Directory.Exists(dir))throw new IOException(dir);
            if((opt.Folders?.Sum(f=>f.Bytes)??0)+52428800>PersonalFiles.FreeSpace(dlg.SelectedPath))
                throw new IOException(L("Insufficient free space.","Недостатъчно свободно място."));
            if(Notice.Show(this,dir+"\n\n"+L("Apps","Приложения")+": "+m.Packages.Count+
                "   /   "+L("Manual","Ръчно")+": "+m.ManualApps.Count+"   /   "+L("Folders","Папки")+": "+(opt.Folders?.Count??0)+
                "\n"+L("Windows settings","Настройки на Windows")+": "+(opt.SettingsIds?.Count??0)+"   /   "+
                L("App preferences","Настройки на приложенията")+": "+(opt.AppConfigIds?.Count??0)+
                "\n\n"+L("Create this package?","Създаване на пакета?"),Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            SelectTab(scanner);
            Run(async ct=>{
                var log=new List<string>();opt.Log=log.Add;opt.Cancel=ct;
                string exe=Forms.Application.ExecutablePath;
                await Task.Run(()=>PackageWriter.Write(dir,m,exe,opt));
                AppSettings.Set("LastPackage",Path.Combine(dir,Program.ManifestFileName));
                status.Text=dir;protect.IsChecked=false;Protection();
                if(closeRequested)return;
                var result=new ClassicDialog{Title=L("Package created","Създаден пакет"),Width=720,Height=440};
                var panel=new DockPanel();result.Content=panel; var banner=ClassicDialog.Heading(result.Title); DockPanel.SetDock(banner,Dock.Top); panel.Children.Add(banner);
                var open=ActionButton(L("Open folder","Отвори папката"),()=>Ui.Open(dir),true);DockPanel.SetDock(open,Dock.Bottom);panel.Children.Add(open);
                panel.Children.Add(new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    Text=dir+Environment.NewLine+string.Join(Environment.NewLine,log)});
                ShowPage(result);
            });
        }
    }
}
