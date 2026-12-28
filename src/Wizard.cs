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
    internal sealed class Wizard : Window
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
        bool pin;
        public Wizard()
        {
            Width=850;Height=690;MinWidth=560;MinHeight=420;
            Title=L("Migration assistant","Помощник за миграция");Background=CanvasColor;
            var layout=new DockPanel{Margin=new Thickness(24)};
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
                IsChecked=value,FontSize=15,Margin=new Thickness(7)};
            c.Click+=(s,e)=>change(c.IsChecked==true);Add(c);return c;
        }
        static void Set(HashSet<string> set,string id,bool add){if(add)set.Add(id);else set.Remove(id);}
        void Draw()
        {
            body.Children.Clear();scroll.ScrollToTop();
            cancel.Visibility=Visibility.Collapsed;
            back.IsEnabled=step>0 && step<6;
            next.Content=step==5?L("Create package","Създай пакет"):step==6?L("Done","Готово"):L("Continue","Напред");
            next.ToolTip=next.Content;
            status.Text="";
            Note(L("MIGRATION","МИГРАЦИЯ")+"     /     0"+(step+1)+"   ·   07");
            Add(LabelText(steps[step],29,true));
            if(step==0)
            {
                Note(L("Start with a scan or continue with settings and files only.","Сканирай или продължи само с настройки и файлове."));
                Add(ActionButton(L("Scan this computer","Сканирай компютъра"),()=>Run(async ct=>{
                    var list=await Task.Run(()=>Scanner.ScanAsync(null,ct));
                    ct.ThrowIfCancellationRequested();
                    var previous=apps.ToLookup(a=>a.Id+"|"+a.Name,StringComparer.OrdinalIgnoreCase);
                    foreach(var app in list){
                        var old=previous[app.Id+"|"+app.Name].FirstOrDefault();
                        if(old!=null)app.Selected=old.Selected;
                    }
                    apps=list;Draw();
                }),true));
                Add(ActionButton(L("Template · Recommended Windows settings","Шаблон · Препоръчани настройки на Windows"),
                    ()=>{settings.UnionWith(WinSettings.DefaultIds.Where(id=>!WinSettings.Find(id).Sensitive));status.Text=settings.Count+" Windows";}));
                Add(ActionButton(L("Template · Apps only (clear other choices)","Шаблон · Само приложения (изчисти другите избори)"),
                    ()=>{settings.Clear();configs.Clear();chosen.Clear();password.Clear();repeat.Clear();status.Text=steps[0];}));
                Option(L("Keep exact versions where available","Запази точните версии, когато са налични"),pin,v=>pin=v);
                if(apps.Count>0){
                    var search=new TextBox{Text=filter,Margin=new Thickness(6),Padding=new Thickness(6),ToolTip=Lang.T("Search")};Add(search);
                    var rows=apps.Select(a=>Option(a.Name+"    "+(a.IsInstallable?a.Id:L("Manual","Ръчно")),a.Selected,v=>a.Selected=v)).ToList();
                    void Filter(){filter=search.Text;foreach(var row in rows)row.Visibility=((TextBlock)row.Content).Text.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;}
                    search.TextChanged+=(s,e)=>Filter();Filter();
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
                Note(steps[1]+"   "+settings.Count+"   /   "+steps[2]+"   "+configs.Count);
                Note(steps[3]+"   "+chosen.Count+"   /   "+PersonalFiles.Size(size));
                Note(L("Estimated file copy at 25 MB/s: ","Оценка за файловете при 25 MB/s: ")+TimeSpan.FromSeconds(Math.Ceiling(size/26214400d)));
                Note(L("Personal files are not encrypted. Use a trusted drive.","Личните файлове не са криптирани. Използвай доверен носител."));
                foreach(var f in chosen)Note(f.SourcePath+"   "+PersonalFiles.Size(f.Bytes));
            }
            if(step==6){Note(destination);Add(ActionButton(L("Open folder","Отвори папката"),()=>Ui.Open(destination)));foreach(var line in log)Note(line);}
        }
        void Pick(bool output)
        {
            using(var dlg=new System.Windows.Forms.FolderBrowserDialog()){
                if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                string path=dlg.SelectedPath;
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
                    var manifest=MainForm.BuildManifest(apps,pin,false,false,Manifest.DefaultTimeout);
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
