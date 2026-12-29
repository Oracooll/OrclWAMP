using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class Wizard : ClassicDialog, System.Windows.Forms.IWin32Window
    {
        readonly string[] steps={L("Applications","Приложения"),L("Windows preferences","Настройки на Windows"),
            L("App preferences","Настройки на приложенията"),L("Personal folders","Лични папки"),
            L("Destination","Местоназначение"),L("Review","Преглед"),L("Package created","Пакетът е създаден")};
        readonly StackPanel body=new StackPanel();
        readonly TextBlock status=LabelText("");
        readonly Button next,back,cancel;
        readonly ScrollViewer scroll;
        List<AppEntry> apps=new List<AppEntry>();
        readonly HashSet<string> settings=new HashSet<string>(),configs=new HashSet<string>();
        readonly List<FolderData> folders=new List<FolderData>();
        readonly List<FolderData> chosen=new List<FolderData>();
        readonly PasswordBox password=new PasswordBox{Margin=new Thickness(6),Padding=new Thickness(6)};
        readonly PasswordBox repeat=new PasswordBox{Margin=new Thickness(6),Padding=new Thickness(6)};
        readonly List<string> log=new List<string>();
        string destination,filter="";
        CancellationTokenSource job;
        int step;
        bool pin,admin,restart;
        int minutes=Manifest.DefaultTimeout;
        public IntPtr Handle=>HostHandle;
        public Wizard(IEnumerable<AppEntry> initial,Manifest options,PackageWriter.Options selection):this()
        {
            apps=initial.Select(a=>a.Copy()).ToList();
            pin=options.PinVersions;admin=options.RequestAdmin;restart=options.RestartWhenDone;minutes=options.TimeoutMinutes;
            if(selection.SettingsIds!=null)settings.UnionWith(selection.SettingsIds);
            if(selection.AppConfigIds!=null)configs.UnionWith(selection.AppConfigIds);
            foreach(var source in selection.Folders??new List<FolderData>()){
                var entry=folders.FirstOrDefault(f=>string.Equals(f.SourcePath,source.SourcePath,StringComparison.OrdinalIgnoreCase));
                if(entry==null){
                    entry=new FolderData{Key=source.Key,Name=source.Name,SourcePath=source.SourcePath};
                    folders.Add(entry);
                }
                chosen.Add(entry);
            }
            if(selection.Password!=null)password.Password=repeat.Password=selection.Password;
            Draw();
        }
        public Wizard(bool scan):this(){if(scan)Loaded+=(s,e)=>Scan();}
        public Wizard()
        {
            Width=850;Height=535;MinWidth=560;MinHeight=420;
            Title=L("Migration assistant","Помощник за миграция");Background=CanvasColor;
            var layout=new DockPanel{Margin=new Thickness(10)};
            var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
            back=ActionButton(L("Back","Назад"),()=>{step--;Draw();});
            next=ActionButton("",Advance,true);
            cancel=ActionButton(L("Cancel","Отказ"),()=>job?.Cancel());
            footer.Children.Add(cancel);footer.Children.Add(back);footer.Children.Add(next);
            foreach(UIElement el in new UIElement[]{footer,status}){DockPanel.SetDock(el,Dock.Bottom);layout.Children.Add(el);}
            scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            layout.Children.Add(scroll);Content=layout;
            Closing+=(s,e)=>{if(job!=null){e.Cancel=true;status.Text=L("Cancel or wait for completion.","Изчакай или избери Отказ.");}};
            foreach(var k in PersonalFiles.Known){
                var p=PersonalFiles.KnownPath(k.Key);
                if(Directory.Exists(p))folders.Add(new FolderData{Key=k.Key,Name=k.Name,SourcePath=p});
            }
            Draw();
        }
        void Add(UIElement el)=>body.Children.Add(el);
        void Note(string s)=>Add(LabelText(s));
        CheckBox Option(string name,bool value,Action<bool> change)
        {
            var c=new CheckBox{Content=new TextBlock{Text=name,TextWrapping=TextWrapping.Wrap},Foreground=Ink,
                IsChecked=value,FontSize = 12,Margin=new Thickness(7)};
            c.Click+=(s,e)=>change(c.IsChecked==true);Add(c);return c;
        }
        static void Set(HashSet<string> set,string id,bool add){if(add)set.Add(id);else set.Remove(id);}
        void Profile(bool save)
        {
            if(save){
                var dlg=new Microsoft.Win32.SaveFileDialog{Filter="OrclWAMP|*.orclwamp.json",FileName="Applications.orclwamp.json"};
                if(dlg.ShowDialog(HostWindow)!=true)return;
                if(Path.GetFileName(dlg.FileName).Equals(Program.ManifestFileName,StringComparison.OrdinalIgnoreCase))
                    throw new IOException(L("Choose a profile name.","Избери име за профила."));
                MainForm.BuildManifest(apps,pin,admin,restart,minutes).Save(dlg.FileName);
                AppSettings.Set("LastProfile",dlg.FileName);status.Text=dlg.FileName;
            }else{
                var dlg=new Microsoft.Win32.OpenFileDialog{Filter="OrclWAMP / winget|*.json"};
                if(dlg.ShowDialog(HostWindow)!=true)return;
                var m=Manifest.Load(dlg.FileName);
                if(apps.Count>0 && Notice.Show(this,L("Replace this list?","Замяна на текущия списък?"),Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                apps=m.Packages.Select(p=>new AppEntry{Name=p.Name,Id=p.Id,Source=p.Source,Version=p.Version,
                    Selected=true,ManuallyAdded=true,Category=p.Source.Equals("msstore",StringComparison.OrdinalIgnoreCase)?AppCategory.Store:AppCategory.Winget}).ToList();
                apps.AddRange(m.ManualApps.Select(p=>new AppEntry{Name=p.Name,Id=p.Id,Publisher=p.Publisher,Homepage=p.Homepage,
                    Note=p.Note,DownloadUrl=p.DownloadUrl,Version=p.Version,Category=AppCategory.NotAvailable,Selected=true,ManuallyAdded=true}));
                AppSettings.Set("LastProfile",dlg.FileName);
                pin=m.PinVersions;filter="";Draw();
            }
        }
        void Scan()=>Run(async ct=>{
            var list=await Task.Run(()=>Scanner.ScanAsync(null,ct));
            ct.ThrowIfCancellationRequested();
            var previous=apps.ToLookup(a=>a.Id+"|"+a.Name,StringComparer.OrdinalIgnoreCase);
            foreach(var app in list){
                var old=previous[app.Id+"|"+app.Name].FirstOrDefault();
                if(old!=null)app.Selected=old.Selected;
            }
            list.AddRange(apps.Where(a=>a.ManuallyAdded&&!list.Any(b=>string.Equals(a.Id,b.Id,StringComparison.OrdinalIgnoreCase))).ToList());
            apps=list;Draw();
        });
        async void Catalogue()
        {
            try{await SelectApps();}catch(Exception ex){status.Text=ex.Message;}
        }
        async Task SelectApps()
        {
            using(var dialog=new SearchForm()){
                if(!await dialog.PickAsync(this))return;
                foreach(var item in dialog.Result){
                    var found=apps.FirstOrDefault(a=>a.IsInstallable&&string.Equals(item.Id,a.Id,StringComparison.OrdinalIgnoreCase));
                    if(found!=null)found.Selected=true;
                    else{item.ManuallyAdded=item.Selected=true;apps.Add(item);}
                }
                filter="";Draw();
            }
        }
        void Match()=>Run(async ct=>{
            var manual=apps.Where(a=>a.Category==AppCategory.NotAvailable).ToList();
            var matches=await Scanner.FindWingetMatchesAsync(manual,(i,n,name)=>status.Text=i+" / "+n+"    "+name,ct);
            ct.ThrowIfCancellationRequested();
            if(matches.Count==0){status.Text=Lang.T("No winget packages found for the manual apps.");return;}
            using(var dialog=new MatchesForm(matches)){
                if(!await dialog.PickAsync(this))return;
                foreach(var m in dialog.Result){
                    var found=apps.FirstOrDefault(a=>a.IsInstallable&&string.Equals(m.Row.Id,a.Id,StringComparison.OrdinalIgnoreCase));
                    if(found!=null){found.Selected=true;apps.Remove(m.Entry);continue;}
                    var e=m.Entry;
                    e.Id=m.Row.Id;e.Version=m.Row.Version;e.Source=string.IsNullOrEmpty(m.Row.Source)?"winget":m.Row.Source;
                    e.Category=e.Source.Equals("msstore",StringComparison.OrdinalIgnoreCase)?AppCategory.Store:AppCategory.Winget;
                    e.ManuallyAdded=e.Selected=true;e.DownloadUrl=e.Homepage="";
                }
                Draw();
            }
        });
        void Draw()
        {
            body.Children.Clear();scroll.ScrollToTop();
            cancel.Visibility=Visibility.Collapsed;
            back.IsEnabled=step>0 && step<6;
            next.Content=step==5?L("Create package","Създай пакет"):step==6?L("Done","Готово"):L("Continue","Напред");
            next.ToolTip=next.Content;
            status.Text="";
            Note(L("MIGRATION","МИГРАЦИЯ")+"     /     0"+(step+1)+"   ·   07");
            Add(Heading(steps[step]));
            if(step==0)
            {
                Note(L("Start with a scan or continue with settings and files only.","Сканирай или продължи само с настройки и файлове."));
                Add(ActionButton(L("Scan this computer","Сканирай компютъра"),Scan,true));
                var tools=new WrapPanel();
                tools.Children.Add(ActionButton(L("Add from winget","Добави от winget"),Catalogue));
                if(apps.Any(a=>a.Category==AppCategory.NotAvailable))tools.Children.Add(ActionButton(L("Match manual apps","Намери съвпадения"),Match));
                tools.Children.Add(ActionButton(L("Open profile","Отвори профил"),()=>Profile(false)));
                if(apps.Count>0){
                    tools.Children.Add(ActionButton(L("Save profile","Запази профил"),()=>Profile(true)));
                    tools.Children.Add(ActionButton(L("Export CSV","Експорт CSV"),()=>{
                        var dlg=new Microsoft.Win32.SaveFileDialog{Filter="CSV|*.csv",FileName="Apps.csv"};
                        if(dlg.ShowDialog(HostWindow)==true)PackageWriter.WriteCsv(dlg.FileName,apps);
                    }));
                }
                Add(tools);
                Add(ActionButton(L("Template · Recommended Windows settings","Шаблон · Препоръчани настройки на Windows"),
                    ()=>{settings.UnionWith(WinSettings.DefaultIds.Where(id=>!WinSettings.Find(id).Sensitive));status.Text=settings.Count+" Windows";}));
                Add(ActionButton(L("Template · Apps only (clear other choices)","Шаблон · Само приложения (изчисти другите избори)"),
                    ()=>{settings.Clear();configs.Clear();chosen.Clear();password.Clear();repeat.Clear();status.Text=steps[0];}));
                Option(L("Keep exact versions where available","Запази точните версии, когато са налични"),pin,v=>pin=v);
                Option(Lang.T("Run as administrator on the new PC (fewer UAC prompts)"),admin,v=>admin=v);
                Option(Lang.T("Restart the new PC when finished"),restart,v=>restart=v);
                if(apps.Count>0){
                    var search=new TextBox{Text=filter,Margin=new Thickness(6),Padding=new Thickness(6),ToolTip=Lang.T("Search")};Add(search);
                    var selection=new WrapPanel();Add(selection);
                    var rows=apps.Select(a=>Option(a.Name+"    "+(a.IsInstallable?a.Id:L("Manual","Ръчно")),a.Selected,v=>a.Selected=v)).ToList();
                    void Filter(){filter=search.Text;foreach(var row in rows)row.Visibility=((TextBlock)row.Content).Text.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;}
                    search.TextChanged+=(s,e)=>Filter();Filter();
                    void Mark(bool? selected){
                        for(int i=0;i<rows.Count;i++)if(rows[i].Visibility==Visibility.Visible){
                            apps[i].Selected=selected??!apps[i].Selected;
                            rows[i].IsChecked=apps[i].Selected;
                        }
                    }
                    selection.Children.Add(ActionButton(L("All visible","Всички видими"),()=>Mark(true)));
                    selection.Children.Add(ActionButton(L("None","Нито едно"),()=>Mark(false)));
                    selection.Children.Add(ActionButton(L("Invert","Обърни избора"),()=>Mark(null)));
                }
            }
            if(step==1){
                Note(L("Optional password for sensitive entries only. Repeat it below.","Парола по избор само за чувствителни записи. Повтори я във второто поле."));
                Add(password);Add(repeat);
                foreach(var d in WinSettings.Catalog)
                    Option((d.Sensitive?"🔒 ":"")+Lang.T(d.Name),settings.Contains(d.Id),v=>Set(settings,d.Id,v)).ToolTip=Lang.T(d.Description);
            }
            if(step==2){
                Note(L("Detected on this PC. Locked items require a password in step 2.","Открити на този компютър. Заключените записи изискват парола в стъпка 2."));
                foreach(var d in AppConfigs.Detect())
                    Option((d.Sensitive?"🔒 ":"")+Lang.T(d.Name),configs.Contains(d.Id),v=>Set(configs,d.Id,v)).ToolTip=Lang.T(d.Description);
            }
            if(step==3){
                foreach(var f in folders)
                    Option(f.DisplayName+"   "+f.SourcePath+(PersonalFiles.IsOneDrive(f.SourcePath)?"   • OneDrive":""),
                        chosen.Contains(f),v=>{if(v)chosen.Add(f);else chosen.Remove(f);});
                Add(ActionButton(L("Add folder","Добави папка"),()=>Pick(false)));
            }
            if(step==4){Note(destination??L("Select a parent folder. A new subfolder will be created.","Избери родителска папка. Ще се създаде нова подпапка."));
                Add(ActionButton(L("Choose destination","Избери местоназначение"),()=>Pick(true)));}
            if(step==5){
                long size=chosen.Sum(f=>f.Bytes);
                Note(destination);
                if(chosen.Any(f=>f.FileCount==0))Note(L("Some folders are empty or inaccessible. Check cloud files.","Има празни или недостъпни папки. Провери облачните файлове."));
                if(PersonalFiles.SizeLimitFor(destination)>0)Note(L("FAT: files of 4 GB or larger cannot be copied.","FAT: файлове от 4 GB и повече няма да се копират."));
                Note(steps[0]+"   "+apps.Count(a=>a.Selected&&a.IsInstallable)+"   /   "+L("Manual","Ръчно")+"   "+apps.Count(a=>a.Selected&&!a.IsInstallable));
                if(admin||restart)Note(L("Advanced restore","Разширено възстановяване")+"   "+(admin?"Admin  ":"")+(restart?Lang.T("Restart the new PC when finished"):""));
                Note(steps[1]+"   "+settings.Count+"   /   "+steps[2]+"   "+configs.Count);
                Note(steps[3]+"   "+chosen.Count+"   /   "+PersonalFiles.Size(size));
                Note(L("Estimated file copy at 25 MB/s: ","Оценка за файловете при 25 MB/s: ")+TimeSpan.FromSeconds(Math.Ceiling(size/26214400d)));
                Note(L("Personal files are not encrypted. Use a trusted drive.","Личните файлове не са криптирани. Използвай доверен носител."));
                foreach(var f in chosen)Note(f.SourcePath+"   "+PersonalFiles.Size(f.Bytes));
            }
            if(step==6){Note(destination);Note(L("Check the log below for items skipped or not copied.","Прегледай журнала по-долу за пропуснати или некопирани записи."));Add(ActionButton(L("Open folder","Отвори папката"),()=>Ui.Open(destination)));foreach(var line in log)Note(line);}
        }
        void Pick(bool output)
        {
            using(var dlg=new System.Windows.Forms.FolderBrowserDialog()){
                if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                string path=dlg.SelectedPath;
                if(!output && Path.GetPathRoot(path)==path)throw new IOException(Lang.T("Please choose a folder, not a whole drive."));
                if(output)destination=Path.Combine(path,PackageWriter.FolderName+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                else if(!folders.Any(f=>string.Equals(f.SourcePath,path,StringComparison.OrdinalIgnoreCase)))
                    folders.Add(new FolderData{Key="Custom",Name=new DirectoryInfo(path).Name,SourcePath=path});
                Draw();
            }
        }
        static bool Inside(string path,string parent)=>(Path.GetFullPath(path).TrimEnd('\\')+"\\").StartsWith(Path.GetFullPath(parent).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        void Advance()
        {
            if(step==6){Close();return;}
            if((step==1||step==2) && (password.Password!=repeat.Password || (password.Password.Length>0 && string.IsNullOrWhiteSpace(password.Password)) ||
                (password.Password.Length<8 && (password.Password.Length>0 || settings.Any(i=>WinSettings.Find(i).Sensitive) ||
                (step==2 && configs.Any(i=>AppConfigs.Find(i).Sensitive)))))){
                status.Text=L("Set matching passwords of at least 8 characters in step 2.","Въведи еднакви пароли с поне 8 знака в стъпка 2.");return;}
            if(step<4){step++;Draw();return;}
            if(destination==null || (!apps.Any(a=>a.Selected)&&settings.Count+configs.Count+chosen.Count==0)){
                status.Text=L("Choose content and destination first.","Първо избери съдържание и местоназначение.");return;}
            if(chosen.Any(f=>Inside(destination,f.SourcePath)||chosen.Any(g=>g!=f&&Inside(f.SourcePath,g.SourcePath)))){
                status.Text=L("Avoid nested folders and destinations within the source.","Избягвай вложени папки и запис в източника.");return;}
            Run(async ct=>{
                if(Directory.Exists(destination))throw new IOException(L("Choose a new destination.","Избери ново местоназначение."));
                if(step==4){
                    foreach(var f in chosen){
                        if(!Directory.Exists(f.SourcePath))throw new DirectoryNotFoundException(f.SourcePath);
                        var r=await Task.Run(()=>PersonalFiles.Measure(f.SourcePath,ct));f.Bytes=r.Bytes;f.FileCount=r.Files;
                    }
                    ct.ThrowIfCancellationRequested();
                    if(PersonalFiles.FreeSpace(destination)<chosen.Sum(f=>f.Bytes)+52428800)throw new IOException(L("Not enough free space.","Недостатъчно място."));
                }else{
                    var manifest=MainForm.BuildManifest(apps,pin,admin,restart,minutes);
                    log.Clear();
                    var opt=new PackageWriter.Options{SettingsIds=settings,AppConfigIds=configs,Folders=chosen,Password=password.Password,Cancel=ct,Log=log.Add};
                    string exe=System.Windows.Forms.Application.ExecutablePath;
                    await Task.Run(()=>PackageWriter.Write(destination,manifest,exe,opt));
                    password.Clear();repeat.Clear();
                    AppSettings.Set("LastPackage",Path.Combine(destination,Program.ManifestFileName));
                }
                step++;Draw();
            });
        }
        async void Run(Func<CancellationToken,Task> work)
        {
            if(job!=null)return;
            job=new CancellationTokenSource();body.IsEnabled=back.IsEnabled=next.IsEnabled=false;
            cancel.Visibility=Visibility.Visible;status.Text=L("Working…","Обработка…");
            try{await work(job.Token);}
            catch(OperationCanceledException){status.Text=L("Cancelled. Check for incomplete files.","Отказано. Провери за недовършени файлове.");}
            catch(Exception e){status.Text=e.Message;}
            finally{job.Dispose();job=null;body.IsEnabled=next.IsEnabled=true;back.IsEnabled=step>0&&step<6;cancel.Visibility=Visibility.Collapsed;}
        }
    }
}
