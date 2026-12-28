using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using OrclWAMP;
class FileTests
{
    static void Check(bool value,string label)
    {
        if(!value)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    [STAThread]
    static void Main()
    {
        var root=Path.Combine(Path.GetTempPath(),"OrclWAMP-files-"+Guid.NewGuid().ToString("N"));
        var src=Path.Combine(root,"src");
        var dst=Path.Combine(root,"dst");
        Directory.CreateDirectory(src);
        Directory.CreateDirectory(dst);
        try{
            var input=Path.Combine(src,"данни.txt");
            var output=Path.Combine(dst,"данни.txt");
            File.WriteAllText(input,"1111");File.WriteAllText(output,"2222");
            File.SetLastWriteTimeUtc(output,File.GetLastWriteTimeUtc(input));
            File.WriteAllText(output+".orclwamp-part","keep");
            CopyResult Copy(ExistingFile policy)=>PersonalFiles.Copy(src,dst,policy,"other",0,null,null,CancellationToken.None);
            Check(Copy(ExistingFile.Skip).Skipped==1,"skip");
            Check(Copy(ExistingFile.KeepBoth).Renamed==1 && File.ReadAllText(output)=="2222","keep both with identical timestamps");
            Check(Copy(ExistingFile.Overwrite).Copied==1 && File.ReadAllText(output)=="1111","replace");
            Check(File.ReadAllText(output+".orclwamp-part")=="keep","unrelated temporary file");
            Check(Copy(ExistingFile.KeepBoth).Skipped==1,"identical content");
            try{PersonalFiles.Copy(src,Path.Combine(src,"child"),ExistingFile.Skip,"",0,null,null,CancellationToken.None);throw new Exception("nested");}
            catch(IOException){Console.WriteLine("OK recursive destination rejected");}
            var csv=Path.Combine(root,"test.csv");
            PackageWriter.WriteCsv(csv,new[]{new AppEntry{Name="=1+1"}});
            Check(File.ReadAllText(csv).Contains("'=1+1"),"spreadsheet-safe app list");
            var pack=new FilesPack {SourceComputer="TEST"};
            pack.Folders.Add(new FolderData{Key="Custom",Name="Data",SourcePath=src,SubDir="docs"});
            using(var w=new FilesForm(pack,src)){
                ((FrameworkElement)w.Content).Measure(new Size(900,600));
                Check(w.Result==null,"restore view opens without copying");
            }
            using(var w=new FilesForm(new FolderData[0])){
                ((FrameworkElement)w.Content).Measure(new Size(900,600));
                Check(!w.Selected.Any(),"empty initial folder choice");
            }
            var help=new Wizard();
            ((FrameworkElement)help.Content).Measure(new Size(740,540));
            help.Close();
            Check(true,"WPF migration assistant");
        }
        finally{Directory.Delete(root,true);}
    }
}
