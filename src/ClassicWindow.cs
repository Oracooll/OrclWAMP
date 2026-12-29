using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Data;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed partial class ClassicWindow : Window, System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(this).Handle;
        readonly TextBlock status=new TextBlock(), counts=new TextBlock();
        readonly DataGrid table=new DataGrid {AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,
            IsReadOnly=true,HeadersVisibility=DataGridHeadersVisibility.Column,GridLinesVisibility=DataGridGridLinesVisibility.Vertical,
            RowHeight=19.2,ColumnHeaderHeight=22,SelectionMode=DataGridSelectionMode.Extended};
        readonly TextBox search=new TextBox{Width=160};
        readonly TextBox timeout=new TextBox{Text="60",Width=50,MaxLength=3};
        readonly ComboBox view=new ComboBox{MinWidth=185,MaxWidth=315};
        readonly CheckBox system=new CheckBox(),pin=new CheckBox(),admin=new CheckBox(),restart=new CheckBox(),
            settings=new CheckBox{IsChecked=true},configs=new CheckBox{IsChecked=true},files=new CheckBox(),protect=new CheckBox();
        readonly WrapPanel commands=new WrapPanel(),filters=new WrapPanel(),options=new WrapPanel(),
            extras=new WrapPanel(),actions=new WrapPanel(),brand=new WrapPanel();
        readonly Menu menu=new Menu();
        readonly DockPanel root=new DockPanel{LastChildFill=true};
        readonly StackPanel top=new StackPanel(), bottom=new StackPanel();
        readonly Button cancel;
        Action alignSwitches;
        readonly ScrollViewer viewport=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Brush text,edge;
        static Brush ColorOf(System.Drawing.Color c)=>new SolidColorBrush(Color.FromArgb(c.A,c.R,c.G,c.B));
        internal ClassicWindow(bool autoScan)
        {
            Title="OrclWAMP "+Program.VersionText+" – Oracooll Winget App Migration Program";
            FontFamily=new FontFamily("Segoe UI");FontSize=12;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=Math.Min(1230,SystemParameters.WorkArea.Width);Height=Math.Min(785,SystemParameters.WorkArea.Height);
            MinWidth=Math.Min(680,SystemParameters.WorkArea.Width);MinHeight=Math.Min(430,SystemParameters.WorkArea.Height);
            if(int.TryParse(AppSettings.Get("ClassicWidth"),out int w))Width=Math.Max(MinWidth,Math.Min(w,SystemParameters.WorkArea.Width));
            if(int.TryParse(AppSettings.Get("ClassicHeight"),out int h))Height=Math.Max(MinHeight,Math.Min(h,SystemParameters.WorkArea.Height));
            brand.SizeChanged+=(s,e)=>alignSwitches?.Invoke();
            Content=viewport;viewport.Content=root;root.Margin=new Thickness(7,0,7,0);
            DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
            DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
            root.Children.Add(table);table.MinHeight=145;
            viewport.SizeChanged+=Resize;
            void Resize(object s,SizeChangedEventArgs e)=>root.Height=Math.Max(viewport.ActualHeight,top.ActualHeight+bottom.ActualHeight+150);
            top.SizeChanged+=Resize;bottom.SizeChanged+=Resize;
            top.Children.Add(menu);top.Children.Add(brand);top.Children.Add(commands);top.Children.Add(filters);
            bottom.Children.Add(options);bottom.Children.Add(extras);bottom.Children.Add(actions);
            var line=new DockPanel{Margin=new Thickness(0,4,0,0)};
            cancel=ActionButton("",()=>job?.Cancel());cancel.Visibility=Visibility.Collapsed;cancel.Padding=new Thickness(7,2,7,2);
            DockPanel.SetDock(cancel,Dock.Left);line.Children.Add(cancel);
            DockPanel.SetDock(counts,Dock.Right);line.Children.Add(counts);line.Children.Add(status);
            foreach(var t in new[]{status,counts}){
                t.VerticalAlignment=VerticalAlignment.Center;t.TextTrimming=TextTrimming.CharacterEllipsis;
                t.Margin=new Thickness(4,2,4,2);t.SetBinding(ToolTipProperty,new Binding("Text"){Source=t});
            }
            bottom.Children.Add(line);
            PaintWindow();
            search.TextChanged+=(s,e)=>Refresh();
            view.SelectionChanged+=(s,e)=>Refresh();
            system.Click+=(s,e)=>{if(system.IsChecked==true && view.SelectedIndex==0)view.SelectedIndex=2;Refresh();};
            protect.Click+=(s,e)=>Safe(Protection);
            files.Click+=(s,e)=>{if(files.IsChecked==true && folders.Count==0)Safe(ChooseFiles);};
            table.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Space){MarkSelected();e.Handled=true;}};
            table.MouseDoubleClick+=(s,e)=>{if(e.OriginalSource is TextBlock label && label.DataContext is Row r)r.Selected=!r.Selected;};
            KeyDown+=Shortcut;
            Loaded+=(s,e)=>{Theme.Changed+=ThemeChanged;Theme.ApplyTitleBar(Handle);if(autoScan)Scan();};
            Closing+=(s,e)=>{if(job!=null){closeRequested=true;job.Cancel();e.Cancel=true;}};
            Closed+=(s,e)=>{
                Theme.Changed-=ThemeChanged;
                if(shown) SaveLayout();
            };
            ContentRendered+=(s,e)=>shown=true;
        }
        bool shown,closeRequested;
        void SaveLayout()
        {
            if(WindowState==WindowState.Normal)AppSettings.Set(new Dictionary<string,string>{
                ["ClassicWidth"]=((int)ActualWidth).ToString(),["ClassicHeight"]=((int)ActualHeight).ToString(),
                ["ClassicGrid"]=string.Join(",",table.Columns.Take(4).Select(c=>(int)c.ActualWidth))});
        }
        void ThemeChanged()=>Dispatcher.BeginInvoke(new Action(()=>{if(IsLoaded){Theme.ApplyTitleBar(Handle);PaintWindow();}}));
        void Safe(Action a){try{a();}catch(Exception ex){MessageBox.Show(this,ex.Message,Title);}}
        void Shortcut(object s,KeyEventArgs e)
        {
            if(job!=null||e.IsRepeat)return;
            if(e.Key==Key.F5){Scan();e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            switch(e.Key){
                case Key.F:search.Focus();search.SelectAll();break;
                case Key.N:Safe(Assistant);break;
                case Key.O:Restore();break;
                case Key.U:Safe(Updates);break;
                case Key.S:Safe(SaveProfile);break;
                default:return;
            }
            e.Handled=true;
        }
        TextBlock Label(string caption,bool bold=false,double size=12)=>new TextBlock{
            Text=caption,Foreground=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,4,4,4)};
        Button Command(string name,Action action,bool bold=false,bool on=false)
        {
            var b=ActionButton(name,action,false,2);
            b.FontSize=12;b.FontWeight=bold?FontWeights.Bold:FontWeights.Normal;
            b.Margin=new Thickness(3);b.Padding=new Thickness(15,7,15,7);
            b.Foreground=text;b.Background=on?ColorOf(Theme.ToggleOn):Paint(Theme.IsDark?"373737":"F8F8F8");b.BorderBrush=edge;
            return b;
        }
        void PaintWindow()
        {
            text=ColorOf(Theme.Text);edge=Paint(Theme.IsDark?"494949":"C5C5C5");
            Background=root.Background=ColorOf(Theme.Back);Foreground=status.Foreground=counts.Foreground=text;
            SetStyles();cancel.Content=cancel.ToolTip=T("Cancel");
            if(restart.Parent is Panel oldTiming)oldTiming.Children.Clear();
            if(timeout.Parent is Panel oldLimit)oldLimit.Children.Clear();
            foreach(var check in new[]{settings,configs,files})if(check.Parent is Panel group)group.Children.Clear();
            foreach(var panel in new[]{brand,commands,filters,options,extras,actions})panel.Children.Clear();
            menu.Items.Clear(); menu.Background=Background;
            BuildMenus();
            var logo=new BitmapImage();
            using(var stream=typeof(Program).Assembly.GetManifestResourceStream("OrclWAMP.logo.png")){
                if(stream!=null){logo.BeginInit();logo.CacheOption=BitmapCacheOption.OnLoad;logo.StreamSource=stream;logo.EndInit();
                    brand.Children.Add(new Image{Width=39,Height=39,Source=logo,Margin=new Thickness(8,0,5,0)});}
            }
            brand.Margin=new Thickness(0,5,0,4);
            var title=Label("OrclWAMP",true,24);title.Foreground=ColorOf(Theme.Accent);brand.Children.Add(title);
            var version=Label(Program.VersionText,false,16);version.Foreground=ColorOf(Theme.Muted);brand.Children.Add(version);
            var subtitle=Label(L("Winget App Migration Program","Програма за миграция на приложения с winget"),false,16);
            subtitle.FontWeight=FontWeights.SemiBold;brand.Children.Add(subtitle);
            var switches=new WrapPanel{Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            void Toggle(string name,Action act,bool active,int gap=0){
                var b=Command(name,act,false,active);b.Margin=new Thickness(gap,2,0,2);b.Padding=new Thickness(12,5,12,5);switches.Children.Add(b);}
            Toggle("EN",()=>SelectLanguage("en"),!IsBg);Toggle("BG",()=>SelectLanguage("bg"),IsBg);
            Toggle(L("☼  Light","☼  Светла"),()=>Theme.Mode=ThemeMode.Light,Theme.Mode==ThemeMode.Light,14);
            Toggle(L("☾  Dark","☾  Тъмна"),()=>Theme.Mode=ThemeMode.Dark,Theme.Mode==ThemeMode.Dark);
            Toggle(L("◐  System","◐  Системна"),()=>Theme.Mode=ThemeMode.System,Theme.Mode==ThemeMode.System);
            brand.Children.Add(switches);
            void Align(){
                var free=brand.ActualWidth-brand.Children.Cast<FrameworkElement>().Where(c=>c!=switches).Sum(c=>c.DesiredSize.Width);
                switches.Margin=new Thickness(Math.Max(10,Math.Floor(free-switches.ActualWidth-2)),0,0,0);
            }
            alignSwitches=Align;
            switches.SizeChanged+=(s,e)=>Align();
            switches.Loaded+=(s,e)=>Align();
            commands.Children.Add(Command(T("Scan this PC"),Scan,true));
            commands.Children.Add(Command(T("Add apps from winget…"),Catalogue));
            commands.Children.Add(Command(T("Find winget packages for manual apps…"),Match));
            commands.Children.Add(Command(T("Manual apps && downloads…").Replace("&&","&"),Manual));
            commands.Children.Add(Command(T("App updates…"),Updates));
            commands.Children.Add(Command(L("Application manager","Управление на приложения"),()=>Open(this,new AppsWindow())));
            commands.Children.Add(Command(L("Backups…","Архиви…"),()=>Open(this,new BackupWindow())));
            commands.Children.Add(Command(L("Diagnostics…","Диагностика…"),()=>Open(this,new Diagnostics())));
            foreach(var box in new[]{search,timeout}){
                box.VerticalAlignment=VerticalAlignment.Center;box.Margin=new Thickness(5,3,5,3);box.Padding=new Thickness(3);
                box.Foreground=text;box.Background=ColorOf(Theme.Surface);box.BorderBrush=ColorOf(Theme.Muted);
            }
            filters.Margin=new Thickness(0,4,0,3);
            filters.Children.Add(Label(T("Search:")));filters.Children.Add(search);
            filters.Children.Add(Label(T("Show:")));
            int selected=Math.Max(0,view.SelectedIndex);
            view.ItemsSource=new[]{T("Apps winget can install"),T("Apps to install manually"),T("All apps")};
            view.SelectedIndex=selected;view.VerticalAlignment=VerticalAlignment.Center;
            view.Padding=new Thickness(5,3,5,3);filters.Children.Add(view);
            void Check(Panel panel,CheckBox c,string name){
                c.Content=T(name);c.Foreground=text;c.VerticalAlignment=VerticalAlignment.Center;
                c.Margin=new Thickness(8,6,6,6);panel.Children.Add(c);
            }
            Check(filters,system,"Show system items");
            filters.Children.Add(Command(T("All"),()=>Mark(true)));
            filters.Children.Add(Command(T("None"),()=>Mark(false)));
            filters.Children.Add(Command(T("Invert"),()=>Mark(null)));
            options.Margin=new Thickness(0,4,0,0);
            options.Children.Add(Label(T("Migration package:"),true));
            Check(options,pin,"Install the exact same versions");
            Check(options,admin,"Run as administrator on the new PC (fewer UAC prompts)");
            var timing=new WrapPanel();
            Check(timing,restart,"Restart the new PC when finished");
            var limit=new StackPanel{Orientation=Orientation.Horizontal};
            limit.Children.Add(Label(T("Timeout per app (min):")));limit.Children.Add(timeout);
            var arrows=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            foreach(int delta in new[]{1,-1}){
                var arrow=new RepeatButton{Content=delta>0?"▴":"▾",FontSize=8,Width=15,Height=12};
                arrow.Click+=(s,e)=>timeout.Text=Math.Max(5,Math.Min(240,(int.TryParse(timeout.Text,out int n)?n:60)+delta)).ToString();
                arrows.Children.Add(arrow);
            }
            timeout.Margin=new Thickness(5,3,0,3);limit.Children.Add(arrows);timing.Children.Add(limit);
            options.Children.Add(timing);
            extras.Children.Add(Label(T("Also take along:"),true));
            void Pair(CheckBox box,string name,Action choose){
                var pair=new StackPanel{Orientation=Orientation.Horizontal};
                Check(pair,box,name);pair.Children.Add(Command(T("Choose…"),choose));extras.Children.Add(pair);
            }
            Pair(settings,"Windows settings",ChooseSettings);
            Pair(configs,"App settings & bookmarks",ChooseConfigs);
            Pair(files,"Personal files",ChooseFiles);
            Check(extras,protect,"Protect with password");
            protect.ToolTip=L("Sensitive entries only. Use Protection for the whole package.","Само за чувствителни записи. За целия пакет използвайте Защита.");
            actions.Margin=new Thickness(18,0,0,0);
            actions.Children.Add(Command(T("Create migration package…"),Create,true));
            actions.Children.Add(Command(L("Restore package…","Възстановяване от пакет…"),Restore));
            actions.Children.Add(Command(L("Migration assistant…","Помощник за миграция…"),Assistant));
            foreach(Button b in actions.Children)b.Padding=new Thickness(18,12,18,12);
            GridStyle();Refresh();
        }
        void SelectLanguage(string code)
        {
            if(job!=null||code==Lang.Code)return;
            if(!AppSettings.Set("Language",code))throw new IOException(L("Cannot save language","Грешка при запис на езика"));
            Lang.Code=code;status.Text="";PaintWindow();
        }
        void BuildMenus()
        {
            MenuItem Group(string name){
                var group=new MenuItem{Header=name,Foreground=text};menu.Items.Add(group);return group;
            }
            void Item(MenuItem parent,string label,Action run){
                var entry=new MenuItem{Header=label,Foreground=SystemColors.MenuTextBrush};
                entry.Click+=(s,e)=>Safe(run);parent.Items.Add(entry);
            }
            var file=Group(L("_File","_Файл"));
            Item(file,L("Open profile…","Отвори профил…"),LoadProfile);
            Item(file,L("Save profile…","Запази профил…"),SaveProfile);
            Item(file,L("Export CSV…","Експорт в CSV…"),Export);
            Item(file,L("Restore package…","Възстановяване от пакет…"),Restore);
            Item(file,L("Exit","Изход"),Close);
            var tools=Group(L("_Tools","_Инструменти"));
            Item(tools,L("Dashboard","Общ преглед"),()=>Open(this,new Dashboard()));
            Item(tools,L("Package protection","Защита на пакета"),()=>Open(this,new IntegrityWindow()));
            Item(tools,L("Backups","Архиви"),()=>Open(this,new BackupWindow()));
            Item(tools,L("Classic scanner (1.4)","Класически скенер (1.4)"),()=>Launch("/classic"));
            var help=Group(L("_Help","_Помощ"));
            Item(help,L("Diagnostics and help","Диагностика и помощ"),()=>Open(this,new Diagnostics()));
            Item(help,L("Project website","Сайт на проекта"),()=>Ui.Open("https://oracooll.github.io/OrclWAMP/"+(IsBg?"#bg":"#en")));
        }
        void Assistant()=>Open(this,new Wizard(apps,Build(),Selection()));
        void Restore()=>Launch("/restore");
        void Updates()=>Open(this,new UpgradeWindow());
    }
}
