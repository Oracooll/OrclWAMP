using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal static class Desktop
    {
        public static string L(string en,string bg) => Lang.IsBg ? bg : en;
        public static Brush Paint(string hex) => (Brush)new BrushConverter().ConvertFromString("#"+hex);
        public static Brush Ink => ClassicDialog.Colors.Ink;
        public static Brush Paper => ClassicDialog.Colors.Field;
        public static Brush CanvasColor => ClassicDialog.Colors.Canvas;
        public static TextBlock LabelText(string s,double size=12, bool bold=false,string color=null)
            => new TextBlock { Text=s, TextWrapping=TextWrapping.Wrap, FontSize=size>=21?16:size>=17?14:12, Foreground=color==null?Ink:Paint(color),
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal, Margin=new Thickness(4,3,4,4) };
        public static Button ActionButton(string caption,Action run,bool primary=false,double radius=8)
        {
            var b=new Button { Content=new TextBlock {Text=caption,TextWrapping=TextWrapping.Wrap},
                FontWeight=primary?FontWeights.Bold:FontWeights.Normal, ToolTip=caption };
            System.Windows.Automation.AutomationProperties.SetName(b,caption);
            b.Click+=(s,e)=>{try {run();} catch(Exception ex){Notice.Show(Window.GetWindow(b),ex.Message,Program.AppName);}};
            // The scanner supplies its own brushes and a two-pixel template.
            if(radius!=2) return b;
            var template=new ControlTemplate(typeof(Button));
            var border=new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
            border.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            border.AppendChild(presenter);template.VisualTree=border;
            foreach(var prop in new[]{UIElement.IsMouseOverProperty,UIElement.IsKeyboardFocusedProperty})
            {
                var hover=new Trigger {Property=prop,Value=true};
                hover.Setters.Add(new Setter(UIElement.OpacityProperty,0.82));template.Triggers.Add(hover);
            }
            var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty,0.5));template.Triggers.Add(disabled);
            b.Template=template;
            return b;
        }
        public static void Open(Window owner,ClassicDialog page)
        {
            var shell=ClassicDialog.FindShell(owner);
            if(shell!=null){shell.ShowPage(page);return;}
            page.Owner=owner;
            page.WindowStartupLocation=WindowStartupLocation.CenterOwner;
            page.ShowDialog();
        }
        public static void Launch(string args) => Ui.Launch(System.Windows.Forms.Application.ExecutablePath,args);
    }

    internal sealed class Dashboard : ClassicDialog
    {
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly StackPanel page=new StackPanel { Margin=new Thickness(3,8,3,6) };
        readonly WrapPanel nav=new WrapPanel();
        TextBlock inventory;
        bool busy;
        bool expert=AppSettings.Get("Expert")=="1";
        public Dashboard()
        {
            Title="OrclWAMP   /   "+Program.VersionText;
            Width=940;Height=550;MinWidth=Math.Min(620,SystemParameters.WorkArea.Width);MinHeight=Math.Min(390,SystemParameters.WorkArea.Height);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var root=new StackPanel{Margin=new Thickness(9,8,9,6)};
            root.Children.Add(Heading(L("Winget App Migration Program","Програма за миграция на приложения с winget")));
            root.Children.Add(nav);root.Children.Add(page);
            Content=new ScrollViewer {Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            if(int.TryParse(AppSettings.Get("DashboardWidth"),out int width)) Width=Math.Max(MinWidth,width);
            if(int.TryParse(AppSettings.Get("DashboardHeight"),out int height)) Height=Math.Max(MinHeight,height);
            Width=Math.Min(Width,SystemParameters.WorkArea.Width);
            Height=Math.Min(Height,SystemParameters.WorkArea.Height);
            Closing+=(s,e)=>{
                if(Shell==null && IsVisible && WindowState==WindowState.Normal)
                    AppSettings.Set(new System.Collections.Generic.Dictionary<string,string>{
                        {"DashboardWidth",((int)ActualWidth).ToString()},{"DashboardHeight",((int)ActualHeight).ToString()}});
            };
            root.KeyDown+=(s,e)=>{
                if(e.IsRepeat)return;
                if(e.Key==Key.F5){e.Handled=true;Home();Check();return;}
                if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                switch(e.Key){
                    case Key.N:Create();break;
                    case Key.O:Navigate("/restore");break;
                    case Key.U:Navigate("/upgrade");break;
                    case Key.Home:Home();break;
                    default:return;
                }
                e.Handled=true;
            };
            Closed+=(s,e)=>stop.Cancel();
            Home();
        }
        void Navigation(bool preferences)
        {
            nav.Children.Clear();
            void Link(string name, Action run, bool active=false)
            {
                var b=ActionButton(name,run);
                if(active)b.Background=Colors.Active;
                nav.Children.Add(b);
            }
            Link(L("Overview","Общ преглед"),Home,!preferences);
            Link(L("Scanner","Скенер"),()=>Navigate("/scan"));
            if(expert) Link(L("Classic scanner","Класически скенер"),()=>Launch("/classic"));
            Link(L("Applications","Приложения"),()=>Open(this,new AppsWindow()));
            Link(L("Updates","Обновления"),()=>Navigate("/upgrade"));
            Link(L("Protection","Защита"),()=>Open(this,new IntegrityWindow()));
            Link(L("Snapshots","Архиви"),()=>Open(this,new BackupWindow()));
            Link(L("Diagnostics","Диагностика"),()=>Open(this,new Diagnostics()));
            Link(L("Preferences","Предпочитания"),Preferences,preferences);
        }
        void Home()
        {
            Navigation(false);page.Children.Clear();
            page.Children.Add(LabelText(L("Overview","Общ преглед"),18,true));
            page.Children.Add(LabelText(Environment.MachineName+"   /   "+WinSettings.OsName()+"   /   "+
                (Environment.Is64BitOperatingSystem?"64-bit":"32-bit")));
            var commands=new UniformGrid {Columns=2, Margin=new Thickness(0,5,0,9)};
            void Command(string title,string hint,Action run)
            {
                var body=new StackPanel();
                body.Children.Add(LabelText(title,14,true));
                body.Children.Add(LabelText(hint));
                var b=ActionButton(title,run); b.Content=body;
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.Padding=new Thickness(8,4,8,4);b.ToolTip=hint;
                commands.Children.Add(b);
            }
            Command(L("Create a package","Създай пакет"),L("Choose apps, files and preferences.","Избери приложения, файлове и настройки."),Create);
            Command(L("Restore this PC","Възстанови този компютър"),L("Open a migration package.","Отвори пакет за миграция."),()=>Navigate("/restore"));
            Command(L("App updates","Обнови приложения"),L("Review versions and weekly rules.","Версии и седмичен график."),()=>Navigate("/upgrade"));
            Command(L("Preferences","Предпочитания"),L("Change language and appearance.","Език и външен вид."),Preferences);
            page.Children.Add(commands);
            page.Children.Add(LabelText(L("System check","Проверка на системата"),19,true));
            inventory=LabelText(inventory?.Text ?? L("Scan to count apps and available updates.","Сканирай за брой приложения и налични обновления."));
            page.Children.Add(inventory);
            var check=ActionButton(L("Check with winget","Провери с winget"),Check,true);
            check.HorizontalAlignment=HorizontalAlignment.Left;page.Children.Add(check);
            page.Children.Add(LabelText(L("Last automatic update: ","Последно автоматично обновяване: ")+AppUpdater.LastRunText(),13));
            foreach(string k in new[]{"LastPackage","LastRestore","LastProfile"})
            {
                var path=AppSettings.Get(k);
                if(!string.IsNullOrEmpty(path)) page.Children.Add(ActionButton(
                    (k=="LastPackage"?L("Package","Пакет"):k=="LastRestore"?L("Restore","Възстановяване"):L("Restore profile","Възстанови профил"))+"   "+path,
                    ()=>{if(File.Exists(path)){if(Shell!=null)Shell.OpenRestore(path);else Launch("/restore "+Winget.Quote(path));}else Notice.Show(this,L("File unavailable","Файлът е недостъпен"));}));
            }
        }
        void Create(){Open(this,new Wizard());Home();}
        void Navigate(string args){
            if(Shell==null){Launch(args);return;}
            if(args=="/restore")Shell.OpenRestore(null);
            else if(args=="/upgrade")Shell.ShowPage(new UpgradeWindow());
            else Shell.GoScanner();
        }
        async void Check()
        {
            if(busy)return;
            busy=true;
            inventory.Text=L("Scanning…","Сканиране…");
            try
            {
                var apps=await Task.Run(()=>Scanner.ScanAsync(null,stop.Token));
                inventory.Text=apps.Count+L(" apps"," приложения");
                var updates=await AppUpdater.ListAsync(stop.Token);
                inventory.Text+="   /   "+updates.Count+L(" updates"," обновления")+"   /   winget "+Winget.Version;
            }
            catch(Exception e){inventory.Text=e.Message;}
            finally {busy=false;}
        }
        void Preferences()
        {
            Navigation(true);page.Children.Clear();
            page.Children.Add(LabelText(L("Preferences","Предпочитания"),18,true));
            var modeToggle=ActionButton(expert?L("Switch to simple mode","Към опростен режим"):L("Show expert tools","Покажи експертните инструменти"),
                ()=>{
                    if(!AppSettings.Set("Expert",expert?"0":"1")) {UiError();return;}
                    expert=!expert;Preferences();
                });
            modeToggle.HorizontalAlignment=HorizontalAlignment.Left;
            page.Children.Add(modeToggle);
            page.Children.Add(LabelText(L("Ctrl+N   New package     Ctrl+O   Restore     Ctrl+U   Updates     F5   Check",
                "Ctrl+N   Нов пакет     Ctrl+O   Възстановяване     Ctrl+U   Обновления     F5   Проверка")));
            page.Children.Add(LabelText(L("Appearance","Външен вид"),18,true));
            var themes=new WrapPanel();page.Children.Add(themes);
            foreach(ThemeMode mode in Enum.GetValues(typeof(ThemeMode))){
                var b=ActionButton(L(mode.ToString(),new[]{"Системна","Светла","Тъмна"}[(int)mode]),()=>{Theme.Mode=mode;Preferences();});
                if(Theme.Mode==mode)b.Background=Colors.Active;
                themes.Children.Add(b);
            }
            page.Children.Add(LabelText(L("Language after restart","Език след рестартиране"),18,true));
            var languages=new WrapPanel();page.Children.Add(languages);
            var active=AppSettings.Get("Language")??Lang.Code;
            foreach(var code in new[]{"bg","en"}){
                var b=ActionButton(code=="bg"?"Български":"English",()=>{
                    if(!AppSettings.Set("Language",code)){UiError();return;}
                    Preferences();
                });
                if(code==active)b.Background=Colors.Active;
                languages.Children.Add(b);
            }
        }
        void UiError()=>Notice.Show(this,L("Could not save preferences.","Настройките не бяха записани."),Program.AppName);
    }
}
