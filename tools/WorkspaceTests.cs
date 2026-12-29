using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Interop;

namespace OrclWAMP
{
    internal sealed partial class ClassicWindow
    {
        [STAThread] static void Main()
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var shell=new ClassicWindow(false){ShowInTaskbar=false,ShowActivated=false,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
            shell.Show();
            shell.CheckWorkspace();
            app.Shutdown();
        }
        void CheckWorkspace()
        {
            void Check(bool success,string label){
                if(!success)throw new Exception(label);
                Console.WriteLine("OK "+label);
            }
            void Settle(){
                UpdateLayout();
                Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                UpdateLayout();
            }
            Settle();
            var size=ribbon.ActualHeight;
            ToggleRibbon();Settle();Check(ribbon.ActualHeight<size,"collapse ribbon");
            ToggleRibbon();Settle();Check(ribbon.ActualHeight==size,"expand ribbon");
            Check(tabs.Count==1 && activeTab==scanner,"pinned scanner");
            search.Text="remember";Create();timeout.Text="125";
            Check(tabs.Count==2 && activeTab==package,"new draft");
            GoScanner();Check(search.Text=="remember","filter retained");
            Create();Check(tabs.Count==2 && timeout.Text=="125","draft reuse");
            CloseTab(package);Create();Check(timeout.Text=="125" && tabs.Count==2,"reopen draft");
            PaintWindow();Settle();
            Check(timeout.Text=="125" && activeTab==package,"repaint draft");
            var child=new ClassicDialog{Title="Test",Content=new TextBox()};
            bool loaded=false;
            child.Loaded+=(s,e)=>loaded=true;
            var result=child.PickAsync(this);
            Settle();
            Check(loaded && child.IsVisible && new WindowInteropHelper(child).Handle==IntPtr.Zero,"tab without native child window");
            Check(package.Child==activeTab && !package.Body.IsEnabled,"pending choice locks its source");
            GoScanner();Check(activeTab==scanner,"independent navigation");
            Create();Check(activeTab.Dialog==child,"return to pending choice");
            child.DialogResult=true;
            Check(result.IsCompleted && result.Result && activeTab==package && package.Body.IsEnabled,"result delivered");
            var cancel=new ClassicDialog{Title="Cancel",Content=new Grid()};
            var cancelled=cancel.PickAsync(this);
            CloseTab(activeTab);
            Check(cancelled.IsCompleted && !cancelled.Result && !cancel.IsVisible,"cancel choice");
            var busy=new ClassicDialog{Title="Busy",Content=new Grid()};
            bool running=true;
            busy.Closing+=(s,e)=>e.Cancel=running;
            ShowPage(busy);
            Check(!CloseTab(activeTab) && activeTab.Dialog==busy,"closing veto");
            running=false;
            Check(CloseTab(activeTab),"close after completion");
            ShowTool<AppsWindow>();Settle();
            var manager=activeTab;
            ShowTool<Diagnostics>();ShowTool<AppsWindow>();
            Check(activeTab==manager && tabs.Count==4,"single instance tool");
            Check(manager.Dialog.HostHandle==Handle,"native picker owner");
            Assistant();Settle();
            Check(activeTab.Dialog is Wizard,"assistant tab");
            var nested=new SearchForm();
            var nestedResult=nested.PickAsync(activeTab.Dialog);
            Settle();
            Check(!CloseTab(activeTab.Parent),"protect parent");
            nested.Close();
            Check(nestedResult.IsCompleted && activeTab.Dialog is Wizard,"back to wizard");
            Dispatcher.BeginInvoke(new Action(()=>prompt.DialogResult=true));
            Check(Notice.Show(this,"test","test",MessageBoxButton.YesNo)==MessageBoxResult.Yes && prompt==null,"inline confirmation");
            Dispatcher.BeginInvoke(new Action(()=>prompt.Close()));
            Check(PasswordDialog.Ask(this,"test",true)==null && prompt==null,"cancel password");
            var gate=AppUpdater.TryLock();
            Check(gate!=null && AppUpdater.TryLock()==null,"prevent dispatcher lock reentry");
            AppUpdater.Unlock(gate);
            gate=AppUpdater.TryLock();Check(gate!=null,"release lock");AppUpdater.Unlock(gate);
            Settle();
            var items=new List<AppEntry>{
                new AppEntry{Id="Example.Tool",Name="Tool",Selected=true,Category=AppCategory.Winget},
                new AppEntry{Id="Example.Manual",Name="Manual",Selected=true,Category=AppCategory.NotAvailable},
                new AppEntry{Id="Example.System",Name="System",Selected=true,Category=AppCategory.System}};
            Display(items);Create();Settle();
            var model=Build();
            Check(preview.Items.Count==model.Packages.Count+model.ManualApps.Count,"preview includes all selected categories");
            Check(preview.ActualHeight>=95,"preview viewport");
            GoScanner();items[0].Selected=false;Counts();Create();Settle();
            Check(preview.Items.Count==2,"preview updates from scanner");
            var wizardTab=tabs.Find(t=>t.Dialog is Wizard);
            wizardTab.Dirty=true;
            Dispatcher.BeginInvoke(new Action(()=>prompt.DialogResult=false));
            Check(!CloseTab(wizardTab) && tabs.Contains(wizardTab),"decline discard");
            Dispatcher.BeginInvoke(new Action(()=>prompt.DialogResult=true));
            Check(CloseTab(wizardTab),"accept discard");
            var source=new ClassicDialog{Title="Source",Content=new TextBox()};
            ShowPage(source);
            var custom=new ClassicDialog{Title="Custom",Content=new TextBox()};
            var pending=custom.PickAsync(source);
            GoScanner();
            custom.DialogResult=true;
            Check(activeTab==scanner && pending.IsCompleted && pending.Result,"background completion keeps current tab");
            source.Close();
            ShowTool<IntegrityWindow>();ShowTool<BackupWindow>();ShowTool<Dashboard>();
            Width=730;Height=495;Settle();
            Check(activeTab.Body.ActualHeight>160,"narrow window");
            Check(!CloseTab(scanner),"scanner cannot be closed");
            var state=typeof(Theme).GetField("_mode",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            var changed=typeof(Theme).GetField("Changed",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            foreach(var mode in new[]{ThemeMode.Dark,ThemeMode.Light}){
                state.SetValue(null,mode);((Action)changed.GetValue(null))();Settle();
                Check(((System.Windows.Media.SolidColorBrush)activeTab.Body.Background).Color.R==Theme.Surface.R,"live theme "+mode);
                Check(((System.Windows.Media.SolidColorBrush)manager.Body.Resources["Ink"]).Color.R==Theme.Text.R,"hidden tab theme "+mode);
            }
            Check(tabs.TrueForAll(t=>t.Dialog==null||new WindowInteropHelper(t.Dialog).Handle==IntPtr.Zero),"no additional native tool windows");
            Check(prompt==null && scanner.Child==null && package.Child==null,"no orphaned prompts");
            GoScanner();
            Check(HandleShortcut(Key.Tab,ModifierKeys.Control) && activeTab==package,"next tab shortcut");
            Check(HandleShortcut(Key.Tab,ModifierKeys.Control|ModifierKeys.Shift) && activeTab==scanner,"previous tab shortcut");
            HandleShortcut(Key.F1,ModifierKeys.Control);
            Check(ribbonFolded,"Ctrl F1");
            HandleShortcut(Key.F1,ModifierKeys.Control);
            for(int i=0;i<5;i++){
                ribbonPage=i;drawRibbon();Settle();
                Check(ribbon.ActualHeight<Height-160,"narrow ribbon "+i);
            }
            var empty=new Manifest();
            var restore=new RestoreWindow(empty,System.IO.Path.GetFullPath("test-profile.json"));
            ShowPage(restore);restore.Preview();Settle();
            var first=activeTab.Dialog;
            Check(first is RestorePreview && activeTab.Parent.Dialog==restore,"restore preview bound to session");
            HandleShortcut(Key.W,ModifierKeys.Control);
            Check(activeTab.Dialog==restore,"Ctrl W returns to source");
            restore.Preview();
            Check(activeTab.Dialog is RestorePreview && activeTab.Dialog!=first,"new preview on second invocation");
            CloseTab(activeTab);
            CloseTab(activeTab);
            Check(activeTab==scanner,"return to previous independent tab");
            Catalogue();Settle();
            Check(activeTab.Dialog is SearchForm && scanner.Child==activeTab,"catalogue choice");
            CloseTab(activeTab);Settle();
            Check(scanner.Child==null && scanner.Body.IsEnabled,"catalogue cancel");
            PackageAction(ChooseConfigs);Settle();
            Check(activeTab.Dialog is AppConfigsForm && package.Child==activeTab,"app preferences linked to package");
            CloseTab(activeTab);Settle();
            Check(activeTab==package && package.Body.IsEnabled,"cancel app preferences");
            shown=false;Close();
            Check(!IsVisible && tabs.Count==1,"close shell");
        }
    }
}
