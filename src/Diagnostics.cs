using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Controls;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class Diagnostics : ClassicDialog
    {
        [DataContract]
        internal sealed class Field
        {
            [DataMember] public string Check;
            [DataMember] public string Result;
            public Field(string name, string value){Check=name;Result=value;}
        }

        // Export only fixed labels, versions and result codes. Never include log contents or paths.
        static List<Field> Basic() => new List<Field>{
            new Field("OrclWAMP",Program.VersionText),
            new Field("Windows",Environment.OSVersion.Version.ToString()),
            new Field("OS",Environment.Is64BitOperatingSystem?"64-bit":"32-bit"),
            new Field("CLR",Environment.Version.ToString()),
            new Field("Language",Lang.Code),
            new Field("Theme",Theme.Mode.ToString())
        };
        static async Task<List<Field>> Probe(CancellationToken ct)
        {
            var fields=Basic();
            var available=await Task.Run(()=>Winget.IsAvailable);
            ct.ThrowIfCancellationRequested();
            fields.Add(new Field("winget",available?Winget.Version?.ToString()??"unknown":"unavailable"));
            if(available)
            {
                var result=await Winget.RunAsync("source list",null,ct,TimeSpan.FromSeconds(25));
                ct.ThrowIfCancellationRequested();
                fields.Add(new Field("source list",result.TimedOut?"timeout":result.StartFailed?"failed":"0x"+unchecked((uint)result.ExitCode).ToString("X8")));
                if(result.ExitCode==0)fields.Add(new Field("default CDN",result.Output.IndexOf("cdn.winget.microsoft.com",StringComparison.OrdinalIgnoreCase)>=0?"detected":"not detected"));
            }
            return fields;
        }
        internal static void Export(string path,List<Field> values)
        {
            string Csv(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
            string Escape(string s)=>System.Net.WebUtility.HtmlEncode(s);
            var formats=new Dictionary<string,string>{
                {".json",Json.Serialize(values)},
                {".csv","Check,Result\r\n"+string.Join("\r\n",values.Select(f=>Csv(f.Check)+","+Csv(f.Result)))},
                {".html","<!doctype html><meta charset=utf-8><title>OrclWAMP</title><style>body{font:16px Segoe UI;margin:3rem}td,th{padding:.6rem;text-align:left;border-bottom:1px solid #ccc}</style><h1>OrclWAMP</h1><table>"+
                    string.Concat(values.Select(f=>"<tr><th>"+Escape(f.Check)+"</th><td>"+Escape(f.Result)+"</td></tr>"))+"</table>"}
            };
            var ext=Path.GetExtension(path).ToLowerInvariant();
            if(ext==".zip"){
                using(var stream=new FileStream(path,FileMode.Create,FileAccess.Write))
                using(var archive=new ZipArchive(stream,ZipArchiveMode.Create))
                    foreach(var kv in formats)
                        using(var writer=new StreamWriter(archive.CreateEntry("OrclWAMP"+kv.Key).Open()))writer.Write(kv.Value);
            }else if(formats.TryGetValue(ext,out string text))File.WriteAllText(path,text,new UTF8Encoding(ext==".csv"));
            else throw new IOException(L("Choose .json, .csv, .html or .zip","Избери .json, .csv, .html или .zip"));
        }
        public static int Report(string path)
        {
            try{
                path=Path.GetFullPath(path);
                if(File.Exists(path))return 2;
                var temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+Path.GetExtension(path));
                try{
                    Export(temp,Probe(CancellationToken.None).GetAwaiter().GetResult());
                    File.Move(temp,path);return 0;
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }
            catch{return 1;}
        }
        internal static bool SuppressHistory;
        internal static void Record(string action)
        {
            try{
                if(SuppressHistory)return;
                Directory.CreateDirectory(AppUpdater.LogDir);
                File.AppendAllText(Path.Combine(AppUpdater.LogDir,"activity.log"),DateTime.Now.ToString("s")+"   "+action+Environment.NewLine);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void History()
        {
            var entries=new List<string>();
            foreach(string name in new[]{"activity.log","manager.log"}){
                string path=Path.Combine(AppUpdater.LogDir,name);
                if(!File.Exists(path))continue;
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
                    if(file.Length>256000)file.Seek(-256000,SeekOrigin.End);
                    using(var reader=new StreamReader(file)){
                        if(file.Position>0)reader.ReadLine();
                        while(!reader.EndOfStream)entries.Add(reader.ReadLine());
                    }
                }
            }
            var history=new DockPanel{Margin=new Thickness(10)};
            var title=L("Activity","История");
            var banner=Heading(title);DockPanel.SetDock(banner,Dock.Top);history.Children.Add(banner);
            history.Children.Add(new TextBox{Text=entries.Count==0?L("No activity yet.","Все още няма записи."):
                    string.Join(Environment.NewLine,entries.OrderByDescending(x=>x,StringComparer.Ordinal).Take(300)),
                    IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(8)});
            Open(this,new ClassicDialog{Title=title,Width=800,Height=510,Content=history});
        }
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly TextBlock report=LabelText(""),message=LabelText("");
        List<Field> values=Basic();
        void Refresh()=>report.Text=string.Join("\n",values.Select(f=>f.Check+"    ·    "+f.Result));
        public Diagnostics()
        {
            Width=790;Height=505;Background=CanvasColor;Title=L("Diagnostics & help","Диагностика и помощ");
            var panel=new StackPanel{Margin=new Thickness(10)};
            Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            panel.Children.Add(Heading(Title));
            panel.Children.Add(report);Refresh();
            var bar=new WrapPanel();
            void Command(string name,Func<Task> run){
                bar.Children.Add(ActionButton(name,async ()=>{
                    bar.IsEnabled=false;message.Text=L("Working…","Обработка…");
                    try{await run();}
                    catch(Exception ex){message.Text=ex.Message;}
                    finally{bar.IsEnabled=true;}
                }));
            }
            Command(L("Test winget","Провери winget"),async ()=>{
                values=await Probe(stop.Token);Refresh();message.Text=L("Check complete.","Проверката приключи.");});
            Command(L("Export report","Запази отчет"),()=>{
                var dlg=new Microsoft.Win32.SaveFileDialog{FileName="OrclWAMP-report",Filter="ZIP|*.zip|HTML|*.html|CSV|*.csv|JSON|*.json"};
                message.Text="";
                if(dlg.ShowDialog(HostWindow)==true){Export(dlg.FileName,values);message.Text=dlg.FileName;}
                return Task.CompletedTask;});
            Command(L("Check OrclWAMP","Провери OrclWAMP"),async ()=>{
                var r=await UpdateCheck.CheckAsync(true);
                message.Text=r==null?L("No newer version found or GitHub unavailable.","Не е открита нова версия или GitHub е недостъпен."):r.Version;
                if(r!=null && IsVisible && Notice.Show(this,r.Version+" · GitHub?",Title,MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                    Ui.Open(Program.RepoUrl+"/releases/latest");
            });
            Command(L("Local logs","Локални журнали"),()=>{
                Directory.CreateDirectory(AppUpdater.LogDir);Ui.Open(AppUpdater.LogDir);message.Text="";return Task.CompletedTask;});
            bar.Children.Add(ActionButton(L("Activity","История"),History));panel.Children.Add(bar);panel.Children.Add(message);
            panel.Children.Add(LabelText(L("Reports contain only the fields above. Local logs can contain personal details.",
                "Отчетите съдържат само горните полета. Локалните журнали може да съдържат лични данни."),14));
            panel.Children.Add(LabelText(L("Moving to a new PC","Преместване на нов компютър"),21,true));
            foreach(string item in new[]{
                L("1   Create a package with Ctrl+N. Choose apps, preferences and folders. Review available space before writing.",
                  "1   С Ctrl+N избери приложения, настройки и папки. Провери свободното място преди запис."),
                L("2   Protection encrypts a separate copy. Keep the password safe. Folder snapshots are not encrypted.",
                  "2   Защита шифрова отделно копие. Пази паролата. Архивите на папки не са шифровани."),
                L("3   Open a trusted package with Ctrl+O on the destination PC. Review the dry run before installing.",
                  "3   На новия компютър отвори доверен пакет с Ctrl+O. Провери плана преди инсталиране."),
                L("4   Ctrl+U opens updates. Use Ctrl+S in the scanner to save a migration profile.",
                  "4   Ctrl+U отваря обновленията. С Ctrl+S в скенера запази профил за миграция.")})
                panel.Children.Add(LabelText(item));
            Closed+=(s,e)=>stop.Cancel();
        }
    }
}
