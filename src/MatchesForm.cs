using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using static OrclWAMP.Lang;

namespace OrclWAMP
{
    internal sealed class MatchesForm : ClassicDialog, IDisposable
    {
        public List<Scanner.WingetMatch> Result { get; } = new List<Scanner.WingetMatch>();
        static string L(string en,string bg) => IsBg ? bg : en;
        public MatchesForm(List<Scanner.WingetMatch> matches)
        {
            Title = T("winget packages found for manual apps");
            Width = 990; Height = 580; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"); FontSize = 12;
            var panel = new DockPanel { Margin = new Thickness(10) };
            Content = panel; var banner=Heading(Title); DockPanel.SetDock(banner,Dock.Top); panel.Children.Add(banner);
            var info = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,14),
                Text = L("Choose one package per app. Check the ID. *Publisher is estimated from the package ID. Architecture comes from the displayed names.",
                "Изберете по един пакет за приложение. Проверете идентификатора. *Издателят е предположение по идентификатора. Архитектурата се определя по имената.") };
            DockPanel.SetDock(info,Dock.Top); panel.Children.Add(info);
            var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,14,0,0) };
            DockPanel.SetDock(bottom,Dock.Bottom); panel.Children.Add(bottom);
            var choices = new List<CheckBox>();
            var rows = new StackPanel();
            panel.Children.Add(new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
            foreach(var m in matches)
            {
                var cb = new CheckBox { Tag = m, IsChecked = m.Prior, Margin = new Thickness(3,8,3,8),
                    Content = m.Entry.Name + "   →   " + m.Row.Name + "   ·   " + m.Row.Id + "   (" + m.Row.Source + ")\n" +
                    m.Confidence + "    " + m.Entry.Publisher + "    " + Scanner.Architecture(m.Entry.Name) };
                cb.Checked += (s,e) => {
                    foreach(var other in choices)
                        if (other != cb && ((Scanner.WingetMatch)other.Tag).Entry == m.Entry) other.IsChecked = false;
                };
                choices.Add(cb); rows.Children.Add(cb);
            }
            var remember = new CheckBox { Content = L("Remember choices","Запомни избора"), IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
            var accept = new Button { Content = T("Install these with winget"), Padding = new Thickness(14,7,14,7), Margin = new Thickness(14,0,8,0) };
            accept.Click += (s,e) => {
                var prefs = new Dictionary<string,string>();
                foreach(var cb in choices)
                {
                    var m = (Scanner.WingetMatch)cb.Tag;
                    if (cb.IsChecked == true) { Result.Add(m); prefs[Scanner.MatchKey(m.Entry)] = m.Preference; }
                    else if (m.Prior && !prefs.ContainsKey(Scanner.MatchKey(m.Entry))) prefs[Scanner.MatchKey(m.Entry)] = "";
                }
                if (remember.IsChecked == true && prefs.Count > 0 && !AppSettings.Set(prefs))
                    MessageBox.Show(this,L("Could not save choices.","Изборът не можа да се запише."));
                DialogResult = true;
            };
            bottom.Children.Add(remember); bottom.Children.Add(accept);
            bottom.Children.Add(new Button { IsCancel = true, Content = T("Cancel"), Padding = new Thickness(14,7,14,7) });
        }
        public Forms.DialogResult ShowDialog(Forms.IWin32Window owner)
        {
            new WindowInteropHelper(this).Owner = owner.Handle;
            return base.ShowDialog() == true ? Forms.DialogResult.OK : Forms.DialogResult.Cancel;
        }
        public void Dispose() { if (IsVisible) Close(); }
    }
}
