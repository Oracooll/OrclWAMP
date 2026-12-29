using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed partial class ClassicWindow
    {
        readonly StackPanel ribbon=new StackPanel();
        readonly StackPanel strip=new StackPanel{Orientation=Orientation.Horizontal};
        readonly Grid pages=new Grid();
        readonly List<PageTab> history=new List<PageTab>();
        readonly List<PageTab> tabs=new List<PageTab>();
        readonly StackPanel draft=new StackPanel{Margin=new Thickness(10)};
        readonly DataGrid preview=new DataGrid{BorderThickness=new Thickness(0),Margin=new Thickness(4),MinHeight=95,
            AutoGenerateColumns=false,IsReadOnly=true,HeadersVisibility=DataGridHeadersVisibility.Column,
            RowHeight=24,ColumnHeaderHeight=26,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal};
        readonly TextBlock summary=new TextBlock{FontWeight=FontWeights.SemiBold,FontSize=14,Margin=new Thickness(6),TextWrapping=TextWrapping.Wrap};
        PageTab scanner,activeTab,package;
        bool shuttingDown;

        sealed class PageTab
        {
            public string Name;
            public ClassicDialog Dialog;
            public Border Body,Header;
            public PageTab Parent,Child;
            public bool Dirty;
            public readonly TaskCompletionSource<bool> Done=new TaskCompletionSource<bool>();
        }
        void BuildShell()
        {
            var frame=new DockPanel();
            Content=frame;
            var scroll=new ScrollViewer{Content=strip,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(6,3,6,0)};
            DockPanel.SetDock(ribbon,Dock.Top);frame.Children.Add(ribbon);
            DockPanel.SetDock(scroll,Dock.Top);frame.Children.Add(scroll);
            pages.Margin=new Thickness(6,0,6,3);
            frame.Children.Add(pages);
            viewport.Content=root;
            scanner=AddTab("",viewport,null,null);
            draft.Children.Add(summary);draft.Children.Add(options);draft.Children.Add(extras);draft.Children.Add(actions);
            draft.Children.Add(preview);
            pages.SizeChanged+=(s,e)=>FitPreview();
            draft.SizeChanged+=(s,e)=>FitPreview();
            PreviewKeyDown+=TabShortcut;
        }
        void FitPreview()
        {
            if(activeTab!=package || package==null)return;
            preview.Height=Math.Max(95,pages.ActualHeight-draft.Children.Cast<FrameworkElement>().Where(x=>x!=preview).Sum(x=>x.DesiredSize.Height)-38);
        }
        void StylePreview()
        {
            preview.Foreground=text;preview.Background=preview.RowBackground=ColorOf(Theme.Surface);
            preview.CellStyle=table.CellStyle;preview.ColumnHeaderStyle=table.ColumnHeaderStyle;
            preview.HorizontalGridLinesBrush=table.HorizontalGridLinesBrush;
            var label=new Style(typeof(TextBlock));
            label.Setters.Add(new Setter(MarginProperty,new Thickness(9,0,4,0)));
            label.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
            label.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
            preview.Columns.Clear();
            void Column(string name,string path,double width){
                preview.Columns.Add(new DataGridTextColumn{Header=Lang.T(name),ElementStyle=label,
                    Binding=new System.Windows.Data.Binding(path),Width=new DataGridLength(width,DataGridLengthUnitType.Star),MinWidth=95});
            }
            Column("Name","Name",3);Column("Package ID","Id",3);Column("Version","Version",1.3);Column("Source","Source",1);
        }
        void PreviewApps()
        {
            if(activeTab!=package||package==null)return;
            preview.ItemsSource=apps.Where(x=>x.Selected)
                .OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase)
                .Select(x=>new {x.Name,x.Version,x.Id,Source=x.IsInstallable?x.Source:L("Manual","Ръчно")}).ToList();
            FitPreview();
        }
        PageTab AddTab(string name,FrameworkElement child,ClassicDialog dialog,PageTab parent)
        {
            var body=new Border{Child=child,BorderThickness=new Thickness(1)};
            var tab=new PageTab{Name=name,Body=body,Dialog=dialog,Parent=parent};
            if(dialog!=null){
                body.Resources=dialog.Resources;
                TextElement.SetForeground(body,dialog.Foreground);
                dialog.Closed+=(s,e)=>RemoveTab(tab,dialog.Accepted);
                if(dialog.TracksChanges){
                    void Edited(object sender,RoutedEventArgs e){
                        if(!tab.Dirty && body.IsKeyboardFocusWithin){
                            tab.Dirty=true;PaintTabs();
                        }
                    }
                    body.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>{
                        if(e.OriginalSource is ToggleButton)Edited(s,e);
                    }),true);
                    body.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler(Edited),true);
                    body.AddHandler(PasswordBox.PasswordChangedEvent,new RoutedEventHandler(Edited),true);
                    body.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler(Edited),true);
                }
            }
            if(parent!=null){parent.Child=tab;parent.Body.IsEnabled=false;}
            pages.Children.Add(body);tabs.Add(tab);SelectTab(tab);
            return tab;
        }
        void PaintTabs()
        {
            strip.Children.Clear();
            if(scanner!=null)scanner.Name=L("Scanner","Скенер");
            if(package!=null)package.Name=L("New package","Нов пакет");
            var highlight=Paint(Theme.IsDark?"95C7FF":"155895");
            foreach(var t in tabs){
                bool selected=t==activeTab;
                t.Body.BorderBrush=edge;
                t.Body.Background=ColorOf(Theme.Surface);
                var line=new StackPanel{Orientation=Orientation.Horizontal};
                var label=Command(t.Name+(t.Dirty?" •":""),()=>SelectTab(t),selected);
                label.MaxWidth=215;
                if(label.Content is TextBlock title){
                    title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
                }
                line.Children.Add(label);
                if(selected)label.Foreground=highlight;
                if(t!=scanner && scanner!=null){
                    var close=Command("×",()=>CloseTab(t));
                    close.ToolTip=Lang.T("Close")+"  "+t.Name+"  (Ctrl+W)";
                    System.Windows.Automation.AutomationProperties.SetName(close,(string)close.ToolTip);
                    line.Children.Add(close);
                }
                foreach(Button b in line.Children){
                    b.BorderThickness=new Thickness(0);b.Background=Brushes.Transparent;
                    b.Padding=new Thickness(b==label?12:7,5,b==label?12:7,5);
                    b.Margin=new Thickness(0);
                }
                t.Header=new Border{Child=line,BorderBrush=selected?highlight:edge,
                    Background=selected?ColorOf(Theme.Surface):Background,
                    BorderThickness=selected?new Thickness(0,2,0,0):new Thickness(0,0,1,0)};
                strip.Children.Add(t.Header);
            }
            var current=activeTab;
            if(current!=null)Dispatcher.BeginInvoke(new Action(()=>{if(activeTab==current && current.Header.IsLoaded)current.Header.BringIntoView();}));
        }
        void SelectTab(PageTab tab)
        {
            if(tab==null || !tabs.Contains(tab))return;
            while(tab.Child!=null)tab=tab.Child;
            activeTab=tab;
            history.Remove(tab);history.Add(tab);
            PreviewApps();
            foreach(var t in tabs)t.Body.Visibility=t==tab && prompt==null?Visibility.Visible:Visibility.Collapsed;
            PaintTabs();
        }
        void RemoveTab(PageTab t,bool accepted)
        {
            if(!tabs.Remove(t))return;
            history.Remove(t);
            var target=t.Parent;
            if(target!=null){target.Child=null;target.Body.IsEnabled=true;}
            pages.Children.Remove(t.Body);
            t.Body.Child=null;
            if(t==package){((ScrollViewer)draft.Parent).Content=null;package=null;}
            if(!shuttingDown && t.Dialog is ScheduleDialog)foreach(var other in tabs)if(other.Dialog is UpgradeWindow updates)updates.ScheduleChanged();
            if(t==activeTab)SelectTab(target??history.LastOrDefault()??scanner);else PaintTabs();
            t.Done.TrySetResult(accepted);
        }
        bool CloseTab(PageTab t)
        {
            if(t==scanner)return false;
            if(t.Child!=null){SelectTab(t.Child);return false;}
            if(t.Dirty && !shuttingDown){
                SelectTab(t);
                if(Notice.Show(this,L("Discard changes in ","Отхвърляне на промените в ")+t.Name+"?",Program.AppName,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return false;
            }
            if(!tabs.Contains(t))return true;
            if(t.Dialog==null)RemoveTab(t,false);else t.Dialog.Close();
            if(tabs.Contains(t)){SelectTab(t);return false;}
            return true;
        }
        void ClosingShell(object sender,System.ComponentModel.CancelEventArgs e)
        {
            if(prompt!=null){e.Cancel=true;prompt.Close();return;}
            if(shuttingDown){e.Cancel=true;return;}
            if(job!=null){
                e.Cancel=true;
                if(scanner.Child!=null){SelectTab(scanner.Child);return;}
                closeRequested=true;job.Cancel();return;
            }
            if(tabs.Any(t=>t.Dirty) && Notice.Show(this,L("Discard unsaved tab changes and exit?","Отхвърляне на незапазените промени в табовете и изход?"),Program.AppName,MessageBoxButton.YesNo)!=MessageBoxResult.Yes){
                e.Cancel=true;return;
            }
            shuttingDown=true;
            try{
                foreach(var t in tabs.AsEnumerable().Reverse().ToArray()){
                    if(t==scanner||!tabs.Contains(t))continue;
                    if(!CloseTab(t)){e.Cancel=true;break;}
                }
            }finally{shuttingDown=false;}
        }
        void TabShortcut(object sender,KeyEventArgs e)
        {
            if(prompt!=null){
                if(e.Key==Key.Escape){e.Handled=true;prompt.Close();}
                return;
            }
            if(e.IsRepeat)return;
            if(e.Key==Key.Escape && activeTab.Dialog is ScheduleDialog && !(Keyboard.FocusedElement is ComboBox)){e.Handled=true;CloseTab(activeTab);return;}
            if(HandleShortcut(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers))e.Handled=true;
        }
        bool HandleShortcut(Key key, ModifierKeys modifiers)
        {
            if(key==Key.Tab && (modifiers==ModifierKeys.Control || modifiers==(ModifierKeys.Control|ModifierKeys.Shift))){
                var visible=tabs.Where(t=>t.Child==null).ToList();
                SelectTab(visible[(visible.IndexOf(activeTab)+visible.Count+(modifiers==ModifierKeys.Control?1:-1))%visible.Count]);
                return true;
            }
            if(modifiers==ModifierKeys.Control){
                if(key==Key.W){CloseTab(activeTab);return true;}
                if(key==Key.F1){ToggleRibbon();return true;}
            }
            if(modifiers==ModifierKeys.Alt && key==Key.Q){FocusCommandSearch();return true;}
            return false;
        }
        string TabTitle(ClassicDialog dialog)
        {
            if(dialog is Dashboard)return L("Dashboard","Общ преглед");
            if(dialog is UpgradeWindow)return L("Updates","Обновления");
            if(dialog is ScheduleDialog)return L("Weekly schedule","Седмичен график");
            if(dialog is RestoreWindow)return L("Restore","Възстановяване");
            return dialog.Title.Replace(Program.AppName+"   /   ","");
        }
        PageTab Mount(ClassicDialog dialog,PageTab parent=null)
        {
            var view=dialog.Detach(this);
            var title=TabTitle(dialog);
            var tab=AddTab(title,view,dialog,parent);
            try{dialog.StartTab();}
            catch{dialog.Close();throw;}
            return tab;
        }
        internal Task<bool> Pick(Window owner,ClassicDialog dialog)
        {
            var parent=owner==this?(dialog is MatchesForm?scanner:activeTab):tabs.FirstOrDefault(t=>t.Dialog==owner);
            if(parent==null || parent.Child!=null || shuttingDown){dialog.Close();return Task.FromResult(false);}
            return Mount(dialog,parent).Done.Task;
        }
        internal void ShowPage(ClassicDialog dialog)
        {
            var same=tabs.FirstOrDefault(t=>t.Parent==null && t.Dialog?.GetType()==dialog.GetType() && dialog.GetType()!=typeof(ClassicDialog));
            if(same!=null){dialog.Close();SelectTab(same);return;}
            Mount(dialog);
        }
        void ShowTool<T>() where T:ClassicDialog,new() =>ShowTool(()=>new T());
        void ShowTool<T>(Func<T> create) where T:ClassicDialog
        {
            var old=tabs.FirstOrDefault(t=>t.Parent==null && t.Dialog is T);
            if(old!=null)SelectTab(old);else ShowPage(create());
        }
        void ScannerAction(Action run)
        {
            SelectTab(scanner);
            if(activeTab==scanner && job==null)run();
        }
        internal void GoScanner()=>SelectTab(scanner);
        void Assistant(){
            var wizard=tabs.FirstOrDefault(t=>t.Dialog is Wizard);
            if(wizard!=null){SelectTab(wizard);return;}
            if(job!=null||scanner.Child!=null||package?.Child!=null){SelectTab(package?.Child??scanner);return;}
            ShowTool(()=>new Wizard(apps,Build(),Selection()));
        }
        void Create()
        {
            if(package!=null){SelectTab(package);return;}
            package=AddTab(L("New package","Нов пакет"),new ScrollViewer{Content=draft,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},null,null);
            package.Body.Resources=root.Resources;
            Counts();
        }
        void PackageAction(Action action)
        {
            Create();
            if(activeTab==package && job==null)action();
            else if(job!=null)SelectTab(scanner);
        }
        void Restore()=>OpenRestore(null);
        internal void OpenRestore(string path)
        {
            var current=tabs.FirstOrDefault(t=>t.Dialog is RestoreWindow);
            if(current!=null){
                SelectTab(current);
                if(path!=null)Notice.Show(this,L("Close the current restore before opening another package.","Затворете текущото възстановяване, преди да отворите друг пакет."));
                return;
            }
            if(path==null){
                var picker=new Microsoft.Win32.OpenFileDialog{Title=Lang.T("Open migration package"),Filter=Lang.T("OrclWAMP package (*.json)|*.json|All files|*.*")};
                if(picker.ShowDialog(this)!=true)return;
                path=picker.FileName;
            }
            Integrity.Verify(path);
            ShowPage(new RestoreWindow(Manifest.Load(path),System.IO.Path.GetFullPath(path)));
        }
        void Updates()=>ShowTool<UpgradeWindow>();
    }
}
