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
        public static Brush Ink => Paint(Theme.IsDark?"F0F5FF":"152941");
        public static Brush Paper => Paint(Theme.IsDark?"213048":"FFFFFF");
        public static Brush CanvasColor => Paint(Theme.IsDark?"111E30":"F0F4FA");
        public static TextBlock LabelText(string s,double size=15, bool bold=false,string color=null)
            => new TextBlock { Text=s, TextWrapping=TextWrapping.Wrap, FontSize=size, Foreground=color==null?Ink:Paint(color),
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal, Margin=new Thickness(6,4,6,6) };
        public static Button ActionButton(string caption,Action run,bool primary=false,double radius=8)
        {
            var b=new Button { Content=new TextBlock {Text=caption,TextWrapping=TextWrapping.Wrap}, FontSize=15,
                Background=primary?Paint("1759BB"):Paper, Foreground=primary?Brushes.White:Ink,
                BorderBrush=Paint("879DB8"), Padding=new Thickness(15,10,15,10), Margin=new Thickness(5),Cursor=Cursors.Hand };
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
            b.Template=template;b.ToolTip=caption;
            b.Click+=(s,e)=>{try {run();} catch(Exception ex){MessageBox.Show(ex.Message,Program.AppName);}};
            return b;
        }
        public static void Open(Window owner,Window w){ w.Owner=owner; w.WindowStartupLocation=WindowStartupLocation.CenterOwner; w.ShowDialog(); }
        public static void Launch(string args) => Ui.Launch(System.Windows.Forms.Application.ExecutablePath,args);
    }

    internal sealed class Dashboard : Window
    {
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly StackPanel page=new StackPanel { Margin=new Thickness(28,24,28,20) };
        readonly StackPanel nav=new StackPanel { Width=205, Background=Paint("102745") };
        TextBlock inventory;
        bool busy;
        bool expert=AppSettings.Get("Expert")=="1";
        public Dashboard()
        {
            Title="OrclWAMP   /   "+Program.VersionText;
            Width=1050;Height=740;MinWidth=720;MinHeight=470;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            FontFamily=new FontFamily("Segoe UI");
            var root=new DockPanel();
            var rail=new ScrollViewer {Content=nav, VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            DockPanel.SetDock(rail,Dock.Left); root.Children.Add(rail);
            root.Children.Add(new ScrollViewer {Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Content=root;
            if(int.TryParse(AppSettings.Get("DashboardWidth"),out int width)) Width=Math.Max(MinWidth,width);
            if(int.TryParse(AppSettings.Get("DashboardHeight"),out int height)) Height=Math.Max(MinHeight,height);
            Width=Math.Min(Width,SystemParameters.WorkArea.Width);
            Height=Math.Min(Height,SystemParameters.WorkArea.Height);
            Closing+=(s,e)=>{
                if(IsVisible && WindowState==WindowState.Normal)
                    AppSettings.Set(new System.Collections.Generic.Dictionary<string,string>{
                        {"DashboardWidth",((int)ActualWidth).ToString()},{"DashboardHeight",((int)ActualHeight).ToString()}});
            };
            KeyDown+=(s,e)=>{
                if(e.IsRepeat)return;
                if(e.Key==Key.F5){Home();Check();}
                if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                switch(e.Key){
                    case Key.N:Create();break;
                    case Key.O:Launch("/restore");break;
                    case Key.U:Launch("/upgrade");break;
                    case Key.Home:Home();break;
                }
            };
            Closed+=(s,e)=>stop.Cancel();
            Home();
        }
        void Link(string name, Action run)
        {
            var b=ActionButton(name,run);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Background=Paint(name==L("Overview","Общ преглед")?"1759BB":"193659"); b.Foreground=Brushes.White; b.BorderThickness=new Thickness(0);
            b.Margin=new Thickness(12,3,12,3);nav.Children.Add(b);
        }
        void Home()
        {
            Background=CanvasColor; nav.Children.Clear();page.Children.Clear();
            var brand=LabelText("OrclWAMP",24,true,"FFFFFF");brand.Margin=new Thickness(21,28,0,2);
            nav.Children.Add(brand);
            var v=LabelText("v"+Program.VersionText,13,false,"97C3FF");v.Margin=new Thickness(22,0,0,30);nav.Children.Add(v);
            Link(L("Overview","Общ преглед"),Home);
            Link(L("Scanner","Скенер"),()=>Launch("/scan"));
            if(expert) Link(L("Classic scanner","Класически скенер"),()=>Launch("/classic"));
            Link(L("Applications","Приложения"),()=>Open(this,new AppsWindow()));
            Link(L("Updates","Обновления"),()=>Launch("/upgrade"));
            Link(L("Protection","Защита"),()=>Open(this,new IntegrityWindow()));
            Link(L("Snapshots","Архиви"),()=>Open(this,new BackupWindow()));
            Link(L("Diagnostics","Диагностика"),()=>Open(this,new Diagnostics()));
            Link(L("Preferences","Предпочитания"),Preferences);
            page.Children.Add(LabelText(L("Overview","Общ преглед"),32,true));
            page.Children.Add(LabelText(Environment.MachineName+"   /   "+WinSettings.OsName()+"   /   "+
                (Environment.Is64BitOperatingSystem?"64-bit":"32-bit")));
            var cards=new UniformGrid {Columns=2, Margin=new Thickness(0,20,0,16)};
            void Tile(string mark,string title,string hint,Action run)
            {
                var body=new StackPanel();
                body.Children.Add(LabelText(mark,15,true,Theme.IsDark?"82B9FF":"1759BB"));
                body.Children.Add(LabelText(title,20,true));body.Children.Add(LabelText(hint,14));
                var b=ActionButton(title,run); b.Content=body; b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.BorderThickness=new Thickness(0); b.Padding=new Thickness(14);b.ToolTip=hint;
                System.Windows.Automation.AutomationProperties.SetName(b,title); cards.Children.Add(b);
            }
            Tile("01   /   →",L("Create a package","Създай пакет"),L("Choose apps, files and preferences.","Избери приложения, файлове и настройки."),Create);
            Tile("02   /   ↓",L("Restore this PC","Възстанови този компютър"),L("Open a migration package.","Отвори пакет за миграция."),()=>Launch("/restore"));
            Tile("03   /   ↻",L("App updates","Обнови приложения"),L("Review versions and weekly rules.","Версии и седмичен график."),()=>Launch("/upgrade"));
            Tile("04   /   ⚙",L("Preferences","Предпочитания"),L("Change language and appearance.","Език и външен вид."),Preferences);
            page.Children.Add(cards);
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
                    ()=>{if(File.Exists(path)) Launch("/restore "+Winget.Quote(path));else MessageBox.Show(L("File unavailable","Файлът е недостъпен"));}));
            }
        }
        void Create(){Open(this,new Wizard());Home();}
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
            page.Children.Clear();
            page.Children.Add(LabelText(L("Preferences","Предпочитания"),30,true));
            page.Children.Add(ActionButton(expert?L("Switch to simple mode","Към опростен режим"):L("Show expert tools","Покажи експертните инструменти"),
                ()=>{expert=!expert;AppSettings.Set("Expert",expert?"1":"0");Home();}));
            page.Children.Add(LabelText(L("Ctrl+N   New package     Ctrl+O   Restore     Ctrl+U   Updates     F5   Check",
                "Ctrl+N   Нов пакет     Ctrl+O   Възстановяване     Ctrl+U   Обновления     F5   Проверка")));
            foreach(ThemeMode mode in Enum.GetValues(typeof(ThemeMode)))
                page.Children.Add(ActionButton(L(mode.ToString(),new[]{"Системна","Светла","Тъмна"}[(int)mode]),()=>{Theme.Mode=mode;Home();Preferences();},Theme.Mode==mode));
            page.Children.Add(LabelText(L("Language after restart","Език след рестартиране"),18,true));
            foreach(var code in new[]{"bg","en"})
                page.Children.Add(ActionButton(code=="bg"?"Български":"English",()=>{Lang.Save(code);Home();},code==Lang.Code));
        }
    }
}
