using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static OrclWAMP.Desktop;
using static OrclWAMP.Lang;

namespace OrclWAMP
{
    internal sealed partial class ClassicWindow
    {
        sealed class RibbonItem
        {
            public int Page;
            public string Group, Caption, Glyph, Terms;
            public Action Run;
        }

        int ribbonPage;
        bool ribbonFolded;
        TextBox commandSearch;
        Popup suggestions;
        Action drawRibbon;

        void FocusCommandSearch()
        {
            if(commandSearch==null || !commandSearch.IsEnabled)return;
            commandSearch.Focus();commandSearch.SelectAll();
        }

        void ToggleRibbon()
        {
            if(suggestions!=null)suggestions.IsOpen=false;
            ribbonFolded=!ribbonFolded;
            drawRibbon?.Invoke();
        }

        void BuildRibbon()
        {
            if(suggestions!=null)suggestions.IsOpen=false;
            ribbon.Children.Clear();
            bool dark=Theme.IsDark;
            var accent=Paint(dark?"8FC3FF":"1558A7");
            var muted=Paint(dark?"BAC4D2":"536173");
            var hot=Paint(dark?"314561":"E3EFFF");
            var paper=ColorOf(Theme.Surface);
            var symbols=new FontFamily("Segoe MDL2 Assets");
            var categories=new[]{L("Home","Начало"),L("Applications","Приложения"),L("Backups","Архивиране"),
                L("Tools","Инструменти"),L("View","Изглед")};
            var all=new List<RibbonItem>();
            int page=0;
            string group="";
            void Add(string glyph,string en,string bg,Action action,string terms="")
            {
                all.Add(new RibbonItem{Page=page,Group=group,Caption=L(en,bg),Glyph=glyph,Run=action,
                    Terms=en+" "+bg+" "+terms+" "+categories[page]+" "+group});
            }
            Action ScannerCommand(Action action)=>()=>ScannerAction(action);
            group=L("Migration","Миграция");
            Add("\uE895","Scan","Сканирай",ScannerCommand(Scan),"F5");
            Add("\uE7B8","Create package","Създай пакет",Create,"new package нов пакет");
            Add("\uE777","Restore","Възстанови",Restore,"Ctrl+O restore package възстановяване от пакет");
            group=L("Selection","Избор");
            Add("\uE762","All","Всички",ScannerCommand(()=>Mark(true)),"select all избери всички");
            Add("\uE739","None","Никое",ScannerCommand(()=>Mark(false)),"clear selection изчисти избора");
            Add("\uE7A7","Invert","Обърни",ScannerCommand(()=>Mark(null)),"invert selection обърни избора");
            group=L("Contents","Съдържание");
            Add("\uE71D","Apps","Приложения",ShowTool<AppsWindow>,"application manager управление");
            Add("\uE8B7","Files","Файлове",()=>PackageAction(ChooseFiles),"personal files лични файлове");
            Add("\uE770","Windows","Windows",()=>PackageAction(ChooseSettings),"settings настройки");
            Add("\uE713","App settings","Конфигурации",()=>PackageAction(ChooseConfigs),"bookmarks отметки настройки на приложения");
            group=L("Checks","Проверки");
            Add("\uE73E","Verify","Проверка",ShowTool<IntegrityWindow>,"checksums verify package провери пакет");
            Add("\uE9D9","Diagnostics","Диагностика",ShowTool<Diagnostics>,"help помощ");

            page=1;group=L("Catalogue","Каталог");
            Add("\uE721","Search WinGet","Търси в WinGet",ScannerCommand(Catalogue),"add apps добави приложения");
            Add("\uE8BC","Match packages","Намери пакети",ScannerCommand(Match),"find winget packages съответствия");
            Add("\uE896","Manual downloads","Ръчни изтегляния",ScannerCommand(Manual),"manual apps download links ръчни приложения добави ръчно");
            group=L("Management","Управление");
            Add("\uE71D","App manager","Приложения",ShowTool<AppsWindow>,"installed favourites history инсталирани любими история");
            Add("\uE72C","Updates","Обновления",Updates,"Ctrl+U update обнови");
            Add("\uE787","Weekly schedule","Седмичен график",ShowTool<ScheduleDialog>);
            group=L("Profiles","Профили");
            Add("\uE8E5","Open profile","Отвори профил",ScannerCommand(LoadProfile));
            Add("\uE74E","Save profile","Запази профил",ScannerCommand(SaveProfile),"Ctrl+S");
            Add("\uEDE1","Export CSV","Експорт в CSV",ScannerCommand(Export));

            page=2;group=L("Folder snapshots","Архиви на папки");
            Add("\uE8B7","Back up & restore","Архивирай и възстанови",ShowTool<BackupWindow>,
                "snapshots create backup restore backup compare schedule versions нов архив избери папки създай архив възстанови архив сравни график");
            group=L("Package protection","Защита на пакета");
            Add("\uE72E","Protect & verify","Защити и провери",ShowTool<IntegrityWindow>,
                "encrypt decrypt verify package защити пакета шифроване провери пакет");
            Add("\uE777","Restore package","Възстанови пакет",Restore);

            page=3;group=L("Assistants","Помощници");
            Add("\uE80F","Dashboard","Общ преглед",ShowTool<Dashboard>);
            Add("\uE735","Migration assistant","Съветник за миграция",Assistant,"Ctrl+N wizard помощник");
            group=L("Support","Поддръжка");
            Add("\uE72E","Package protection","Защита на пакета",ShowTool<IntegrityWindow>);
            Add("\uE9D9","Diagnostics & help","Диагностика и помощ",ShowTool<Diagnostics>,"history activity история");
            Add("\uE8A5","Logs","Дневници",()=>{Directory.CreateDirectory(AppUpdater.LogDir);Ui.Open(AppUpdater.LogDir);},"журнали");
            Add("\uE774","Project website","Сайт на проекта",()=>Ui.Open("https://oracooll.github.io/OrclWAMP/"+(IsBg?"#bg":"#en")));
            group=L("Compatibility","Съвместимост");
            Add("\uE8A7","Classic scanner (1.4)","Класически скенер (1.4)",()=>Launch("/classic"),"separate window отделен прозорец");
            group=L("Program","Програма");
            Add("\uE8BB","Exit","Изход",Close);

            page=4;group=L("Layout","Оформление");
            Add("\uE70E","Collapse ribbon","Свий лентата",ToggleRibbon,"Ctrl+F1 expand разгъни");
            group=L("Appearance","Външен вид");
            Add("\uE706","Light","Светла",()=>Theme.Mode=ThemeMode.Light,"theme тема");
            Add("\uE708","Dark","Тъмна",()=>Theme.Mode=ThemeMode.Dark,"theme тема");
            Add("\uE7F4","System","Системна",()=>Theme.Mode=ThemeMode.System,"theme тема");
            group=L("Language","Език");
            Add("\uE774","Bulgarian","Български",()=>SelectLanguage("bg"),"BG");
            Add("\uE774","English","English",()=>SelectLanguage("en"),"EN английски");

            Button Tool(string name,Action action)
            {
                var b=Command(name,action);
                b.Margin=new Thickness(0);b.Padding=new Thickness(7,4,7,4);
                b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
                b.Foreground=text;
                void Highlight()
                {
                    b.Background=b.IsMouseOver||b.IsKeyboardFocused ? hot : Brushes.Transparent;
                }
                b.MouseEnter+=(s,e)=>Highlight();b.MouseLeave+=(s,e)=>Highlight();
                b.IsKeyboardFocusedChanged+=(s,e)=>Highlight();
                return b;
            }
            var header=new DockPanel{Margin=new Thickness(9,3,7,3)};
            ribbon.Children.Add(new Border{Height=36,Background=Background,BorderBrush=edge,BorderThickness=new Thickness(0,0,0,1),Child=header});
            using(var stream=typeof(Program).Assembly.GetManifestResourceStream("OrclWAMP.logo.png"))
            {
                if(stream!=null)
                {
                    var image=new BitmapImage();
                    image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();
                    header.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center,
                        Padding=new Thickness(1),Child=new Image{Source=image,Width=22,Height=22}});
                }
            }
            var brandLabel=Label(Program.AppName,true,14);brandLabel.Foreground=accent;
            header.Children.Add(brandLabel);
            var version=Label(Program.VersionText);version.Foreground=muted;
            header.Children.Add(version);
            var switches=new StackPanel{Orientation=Orientation.Horizontal};
            DockPanel.SetDock(switches,Dock.Right);header.Children.Add(switches);
            void Switch(string caption,Action action,bool selected)
            {
                var button=Tool(caption,action);
                if(selected){button.FontWeight=FontWeights.Bold;button.Foreground=accent;button.BorderBrush=edge;}
                switches.Children.Add(button);
            }
            Switch(L("Light","Светла"),()=>Theme.Mode=ThemeMode.Light,Theme.Mode==ThemeMode.Light);
            Switch(L("Dark","Тъмна"),()=>Theme.Mode=ThemeMode.Dark,Theme.Mode==ThemeMode.Dark);
            Switch(L("System","Системна"),()=>Theme.Mode=ThemeMode.System,Theme.Mode==ThemeMode.System);
            Switch("BG",()=>SelectLanguage("bg"),IsBg);Switch("EN",()=>SelectLanguage("en"),!IsBg);

            var field=new Grid{Margin=new Thickness(10,1,10,1),MaxWidth=295,VerticalAlignment=VerticalAlignment.Center};
            header.Children.Add(field);
            var hint=L("Search commands…","Търсене на команда…");
            commandSearch=new TextBox{Background=paper,Foreground=text,CaretBrush=text,
                Padding=new Thickness(7,3,7,3),BorderBrush=edge,ToolTip=hint};
            AutomationProperties.SetName(commandSearch,hint);
            var box=commandSearch;
            field.Children.Add(box);
            var placeholder=new TextBlock{Text=hint,Foreground=muted,IsHitTestVisible=false,
                VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0),TextTrimming=TextTrimming.CharacterEllipsis};
            field.Children.Add(placeholder);

            var strip=new DockPanel{Margin=new Thickness(4,0,4,0)};
            ribbon.Children.Add(strip);
            var tabs=new WrapPanel();
            var groups=new WrapPanel{Margin=new Thickness(2,3,2,3)};
            var panel=new Border{Child=groups,BorderBrush=edge,BorderThickness=new Thickness(0,1,0,1),MinHeight=42,
                Background=paper};
            groups.VerticalAlignment=VerticalAlignment.Center;
            ribbon.Children.Add(panel);
            var fold=Tool("",ToggleRibbon);
            DockPanel.SetDock(fold,Dock.Right);strip.Children.Add(fold);strip.Children.Add(tabs);
            void InvokeCommand(RibbonItem item)=>Safe(item.Run);
            drawRibbon=()=>{
                tabs.Children.Clear();groups.Children.Clear();
                panel.Visibility=ribbonFolded?Visibility.Collapsed:Visibility.Visible;
                fold.Content=new TextBlock{Text=ribbonFolded?"\uE70D":"\uE70E",FontFamily=symbols,FontSize=14};
                string foldText=(ribbonFolded?L("Expand ribbon","Разгъни лентата"):L("Collapse ribbon","Свий лентата"))+" (Ctrl+F1)";
                fold.ToolTip=foldText;AutomationProperties.SetName(fold,foldText);
                for(int i=0;i<categories.Length;i++)
                {
                    int index=i;
                    var tab=Tool(categories[i],()=>{ribbonPage=index;ribbonFolded=false;drawRibbon();});
                    tab.BorderThickness=new Thickness(0,0,0,2);tab.Padding=new Thickness(11,5,11,5);tab.FontSize=13;
                    if(index==ribbonPage){tab.BorderBrush=accent;tab.Foreground=accent;tab.FontWeight=FontWeights.SemiBold;}
                    tabs.Children.Add(tab);
                }
                foreach(var block in all.Where(x=>x.Page==ribbonPage).GroupBy(x=>x.Group))
                {
                    var items=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
                    AutomationProperties.SetName(items,block.Key);
                    groups.Children.Add(new Border{Child=items,BorderThickness=new Thickness(groups.Children.Count==0?0:1,0,0,0),
                        BorderBrush=edge,Padding=new Thickness(4,0,4,0)});
                    foreach(var item in block)
                    {
                        var button=Tool(item.Caption,()=>InvokeCommand(item));
                        var content=new StackPanel{Orientation=Orientation.Horizontal};
                        content.Children.Add(new TextBlock{FontFamily=symbols,Text=item.Glyph,FontSize=17,VerticalAlignment=VerticalAlignment.Center,
                            Foreground=item==all[0]?Paint(dark?"FFAB60":"C65B07"):accent,Margin=new Thickness(0,0,5,0)});
                        content.Children.Add(new TextBlock{Text=item.Caption,VerticalAlignment=VerticalAlignment.Center});
                        button.Content=content;items.Children.Add(button);
                    }
                }
            };
            drawRibbon();

            var results=new ListBox{Background=paper,Foreground=text,BorderBrush=edge,MaxHeight=280,
                MinWidth=315,MaxWidth=490,Focusable=false,IsTabStop=false};
            results.Resources[SystemColors.HighlightBrushKey]=hot;
            results.Resources[SystemColors.HighlightTextBrushKey]=text;
            results.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=hot;
            results.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=text;
            var popup=suggestions=new Popup{PlacementTarget=box,Placement=PlacementMode.Bottom,Child=results,StaysOpen=true};
            void ExecuteSelection()
            {
                if(!(results.SelectedItem is ListBoxItem entry) || !(entry.Tag is RibbonItem item))return;
                popup.IsOpen=false;box.Clear();ribbonPage=item.Page;
                if(item.Run!=(Action)ToggleRibbon)ribbonFolded=false;
                drawRibbon();InvokeCommand(item);
            }
            void Filter()
            {
                string query=box.Text.Trim();
                placeholder.Visibility=box.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                results.Items.Clear();
                if(query.Length==0 || !box.IsKeyboardFocused){popup.IsOpen=false;return;}
                foreach(var item in all.Where(x=>x.Terms.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderByDescending(x=>x.Caption.Equals(query,StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(x=>x.Caption.StartsWith(query,StringComparison.OrdinalIgnoreCase)))
                {
                    var entry=new ListBoxItem{Content=item.Caption+"    ·    "+categories[item.Page],Tag=item,Focusable=false,IsTabStop=false};
                    entry.PreviewMouseLeftButtonDown+=(s,e)=>{e.Handled=true;results.SelectedItem=entry;ExecuteSelection();};
                    results.Items.Add(entry);
                }
                if(results.Items.Count>0)results.SelectedIndex=0;
                else results.Items.Add(new ListBoxItem{Content=L("No matching commands","Няма намерени команди"),IsEnabled=false});
                popup.IsOpen=true;
            }
            box.TextChanged+=(s,e)=>Filter();
            box.GotKeyboardFocus+=(s,e)=>Filter();
            box.LostKeyboardFocus+=(s,e)=>popup.IsOpen=false;
            box.Unloaded+=(s,e)=>popup.IsOpen=false;
            box.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape){popup.IsOpen=false;box.Clear();e.Handled=true;return;}
                if(!popup.IsOpen)return;
                if(e.Key==Key.Enter){e.Handled=true;if(!e.IsRepeat)ExecuteSelection();return;}
                if(e.Key!=Key.Up && e.Key!=Key.Down)return;
                e.Handled=true;
                if(results.SelectedIndex<0)return;
                results.SelectedIndex=(results.SelectedIndex+(e.Key==Key.Up?-1:1)+results.Items.Count)%results.Items.Count;
                results.ScrollIntoView(results.SelectedItem);
            };
        }
    }
}
