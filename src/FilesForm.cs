using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class FilesForm : Window, Forms.IWin32Window, IDisposable
    {
        sealed class Row
        {
            public FolderData Folder;
            public string Target;
            public CheckBox Check;
            public TextBlock Info;
            public StackPanel Panel;
        }
        readonly FilesPack pack;
        readonly string source;
        readonly List<Row> rows=new List<Row>();
        readonly StackPanel list=new StackPanel();
        readonly WrapPanel bar=new WrapPanel();
        readonly TextBlock status=LabelText("");
        readonly TextBox log=new TextBox{Height=115,IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        readonly ComboBox mode=new ComboBox{Margin=new Thickness(5),Padding=new Thickness(7)};
        CancellationTokenSource job;
        readonly Button stop;
        public List<FolderData> Selected {get;}=new List<FolderData>();
        public CopyResult Result {get; private set;}
        public IntPtr Handle=>new WindowInteropHelper(this).Handle;
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            new WindowInteropHelper(this).Owner=owner.Handle;
            return base.ShowDialog()==true?Forms.DialogResult.OK:Forms.DialogResult.Cancel;
        }
        public void Dispose(){if(IsVisible)Close();}
        FilesForm(string name)
        {
            Width=930;Height=690;MinWidth=590;MinHeight=460;Background=CanvasColor;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;Title=name;
            var root=new DockPanel{Margin=new Thickness(22)};Content=root;
            void Dock(UIElement el,Dock side){DockPanel.SetDock(el,side);root.Children.Add(el);}
            Dock(LabelText(name,24,true),System.Windows.Controls.Dock.Top);
            var bottom=new DockPanel();
            stop=ActionButton(T("Stop"),()=>job?.Cancel());stop.IsEnabled=false;
            DockPanel.SetDock(stop,System.Windows.Controls.Dock.Right);
            bottom.Children.Add(stop);bottom.Children.Add(status);
            Dock(bottom,System.Windows.Controls.Dock.Bottom);
            Dock(bar,System.Windows.Controls.Dock.Bottom);
            Dock(log,System.Windows.Controls.Dock.Bottom);
            root.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Closing+=(s,e)=>{if(job!=null){e.Cancel=true;job.Cancel();}};
        }
        public FilesForm(IEnumerable<FolderData> previous):this(T("Personal files to take along"))
        {
            log.Visibility=Visibility.Collapsed;
            foreach(var k in PersonalFiles.Known){
                string path=PersonalFiles.KnownPath(k.Key);
                if(Directory.Exists(path))Add(new FolderData{Key=k.Key,Name=k.Name,SourcePath=path},previous?.Any(f=>f.Key==k.Key)??(!PersonalFiles.IsOneDrive(path)&&k.Key!="Downloads"));
            }
            if(previous!=null)foreach(var f in previous.Where(f=>f.Key=="Custom"))Add(f,true);
            bar.Children.Add(ActionButton(T("Add folder…"),()=>{
                using(var d=new Forms.FolderBrowserDialog()){
                    if(d.ShowDialog(this)!=Forms.DialogResult.OK)return;
                    string path=d.SelectedPath;
                    if(Path.GetPathRoot(path)==path){MessageBox.Show(this,T("Please choose a folder, not a whole drive."));return;}
                    if(rows.Any(r=>string.Equals(r.Folder.SourcePath,path,StringComparison.OrdinalIgnoreCase)))return;
                    Add(new FolderData{Key="Custom",Name=Path.GetFileName(path),SourcePath=path},true);
                    Run(false);
                }
            }));
            bar.Children.Add(ActionButton(T("Use these folders"),()=>Run(true),true));
            Loaded+=(s,e)=>Run(false);
        }
        public FilesForm(FilesPack data,string filesDir):this(T("Copy personal files to this PC"))
        {
            pack=data;source=filesDir;
            foreach(var f in data.Folders)Add(f,true);
            foreach(string item in new[]{T("Keep both (rename the copy)"),T("Skip it"),T("Replace it")})mode.Items.Add(item);
            mode.SelectedIndex=0;
            bar.Children.Add(mode);bar.Children.Add(ActionButton(T("Copy ticked folders"),()=>Run(false),true));
            Total();
        }
        void Add(FolderData f,bool selected)
        {
            var r=new Row{Folder=f,Panel=new StackPanel(),Check=new CheckBox{Content=f.DisplayName,IsChecked=selected,Foreground=Ink,
                FontSize=16,Margin=new Thickness(6)},Info=LabelText("",13)};
            r.Target=pack==null?f.SourcePath:PersonalFiles.DefaultTarget(f,pack.SourceComputer);
            r.Check.Click+=(s,e)=>Total();
            var line=new WrapPanel();line.Children.Add(r.Check);
            if(pack!=null)line.Children.Add(ActionButton(T("Change destination…"),()=>{
                using(var d=new Forms.FolderBrowserDialog{SelectedPath=r.Target})
                    if(d.ShowDialog(this)==Forms.DialogResult.OK){r.Target=d.SelectedPath;Describe(r);}
            }));
            else if(f.Key=="Custom")line.Children.Add(ActionButton(T("Remove folder"),()=>{rows.Remove(r);list.Children.Remove(r.Panel);Total();}));
            r.Panel.Children.Add(line);r.Panel.Children.Add(r.Info);Describe(r);list.Children.Add(r.Panel);rows.Add(r);
        }
        void Describe(Row r)=>r.Info.Text=r.Target+"    /    "+PersonalFiles.Size(r.Folder.Bytes)+"    /    "+r.Folder.FileCount+" "+T("Files")+(PersonalFiles.IsOneDrive(r.Target)?"    OneDrive":"");
        IEnumerable<Row> Chosen=>rows.Where(r=>r.Check.IsChecked==true);
        void Total()=>status.Text=Chosen.Count()+"   /   "+PersonalFiles.Size(Chosen.Sum(r=>r.Folder.Bytes));
        void Log(string text)=>Dispatcher.BeginInvoke(new Action(()=>{log.AppendText(text+Environment.NewLine);log.ScrollToEnd();}));
        async void Run(bool accept)
        {
            if(job!=null)return;
            job=new CancellationTokenSource();var ct=job.Token;
            list.IsEnabled=bar.IsEnabled=false;stop.IsEnabled=true;
            bool ok=false;
            try{
                if(pack==null){
                    status.Text=T("Measuring folders…");
                    foreach(var r in (accept?Chosen:rows)){
                        var size=await Task.Run(()=>PersonalFiles.Measure(r.Target,ct));ct.ThrowIfCancellationRequested();
                        r.Folder.Bytes=size.Bytes;r.Folder.FileCount=size.Files;Describe(r);
                    }
                    Total();
                    if(accept){
                        Selected.AddRange(Chosen.Where(r=>!Chosen.Any(other=>r!=other&&r.Target.StartsWith(other.Target.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))).Select(r=>r.Folder));
                        ok=true;
                    }
                }else await Copy(ct);
            }catch(OperationCanceledException){status.Text=T("Stopped.");}
            catch(Exception ex){status.Text=ex.Message;}
            finally{job.Dispose();job=null;list.IsEnabled=bar.IsEnabled=true;stop.IsEnabled=false;}
            if(ok)DialogResult=true;
        }
        async Task Copy(CancellationToken ct)
        {
            if(!Chosen.Any()){status.Text=T("No folders are ticked.");return;}
            var policy=(ExistingFile)mode.SelectedIndex;
            if(policy==ExistingFile.Overwrite && !Ui.Ask(this,L("Replace conflicting files?","Замяна на файловете при конфликт?")))return;
            foreach(var g in Chosen.GroupBy(r=>Path.GetPathRoot(Path.GetFullPath(r.Target)),StringComparer.OrdinalIgnoreCase))
                if(PersonalFiles.FreeSpace(g.Key)<g.Sum(r=>r.Folder.Bytes)&&!Ui.Ask(this,F("Drive {0} may not have enough free space for these files. Copy anyway?",g.Key)))return;
            var total=Result=new CopyResult();
            Ui.KeepAwake(true);
            try{
                foreach(var r in Chosen){
                    ct.ThrowIfCancellationRequested();
                    status.Text=T("Copying…")+" "+r.Target;
                    var f=r.Folder;var src=Path.Combine(source,f.SubDir);
                    if(!Directory.Exists(src))throw new DirectoryNotFoundException(src);
                    var last=System.Diagnostics.Stopwatch.StartNew();
                    var res=await Task.Run(()=>PersonalFiles.Copy(src,r.Target,policy,F("from {0}",PersonalFiles.SafeName(pack.SourceComputer)),PersonalFiles.SizeLimitFor(r.Target),
                        (b,file)=>{if(last.ElapsedMilliseconds>180){last.Restart();Dispatcher.BeginInvoke(new Action(()=>status.Text=PersonalFiles.Size(b)+"   "+file));}},
                        Log,ct,IsDocuments(f.Key,r.Target)?PersonalFiles.ScriptFolders:null));
                    total.Copied+=res.Copied;total.Skipped+=res.Skipped;total.Renamed+=res.Renamed;total.Failed+=res.Failed;total.Bytes+=res.Bytes;
                    Log(r.Target+"   "+F("{0} copied, {1} skipped, {2} failed",res.Copied,res.Skipped,res.Failed));
                }
                status.Text=F("{0} files copied ({1}), {2} skipped, {3} renamed, {4} failed.",total.Copied,PersonalFiles.Size(total.Bytes),total.Skipped,total.Renamed,total.Failed);
            }finally{Ui.KeepAwake(false);}
        }

        static bool IsDocuments(string key, string target)
        {
            if (key == "Documents") return true;
            try { return string.Equals(Path.GetFullPath(target).TrimEnd('\\'), (PersonalFiles.KnownPath("Documents") ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        /// <summary>Unattended restore: copy everything to the default places, keeping both copies on conflicts.</summary>
        public static CopyResult CopyAllUnattended(FilesPack pack, string filesDir, Action<string> log, CancellationToken ct)
        {
            var total = new CopyResult();
            foreach (var f in pack.Folders)
            {
                // Nobody reviews the destinations in unattended mode, so custom folders always go to "From <PC>".
                var target = PersonalFiles.DefaultTarget(f, pack.SourceComputer, allowSamePath: false);
                ct.ThrowIfCancellationRequested();
                log?.Invoke(F("{0} -> {1}", f.DisplayName, target));
                CopyResult r;
                try { r = PersonalFiles.Copy(Path.Combine(filesDir, f.SubDir), target, ExistingFile.KeepBoth, F("from {0}", PersonalFiles.SafeName(pack.SourceComputer)), 0, null, log, ct, IsDocuments(f.Key, target) ? PersonalFiles.ScriptFolders : null); }
                catch (OperationCanceledException) { log?.Invoke(T("Stopped.")); break; } // keep what was counted so far for the report
                catch (Exception ex) { log?.Invoke(F("   could not copy {0}: {1}", f.DisplayName, ex.Message)); total.Failed++; continue; }
                total.Copied += r.Copied; total.Skipped += r.Skipped; total.Renamed += r.Renamed; total.Failed += r.Failed; total.Bytes += r.Bytes;
            }
            return total;
        }
    }
}
