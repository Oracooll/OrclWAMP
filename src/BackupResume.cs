using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    // One interrupted interactive queue per user and byte-identical manifest.
    internal static class BackupResume
    {
        public static string PathFor(string manifest) => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrclWAMP", "restore",
            Integrity.Hash(manifest) + ".pending");

        public static HashSet<int> Read(string path, int total)
        {
            if (path == null || !File.Exists(path)) return null;
            var queue = new HashSet<int>();
            foreach (var line in File.ReadLines(path))
            {
                if (!int.TryParse(line, out int index) || index < 0 || index >= total || !queue.Add(index)) return null;
            }
            return queue.Count > 0 ? queue : null;
        }

        public static void Write(string path, IEnumerable<int> remaining)
        {
            if (path == null) return;
            var rows = remaining.Select(i => i.ToString()).ToArray();
            if (rows.Length == 0) { File.Delete(path); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllLines(temp, rows);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal sealed class RestorePreview : Window
    {
        public RestorePreview(Manifest manifest, List<PackageRef> queue, bool pinned, bool reboot)
        {
            Title = L("Installation preview", "Преглед на инсталацията");
            Width = 830; Height = 580; MinWidth = 480; MinHeight = 340;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = CanvasColor;
            var panel = new DockPanel { Margin = new Thickness(18) };
            Content = panel;
            void Header(UIElement element) { DockPanel.SetDock(element, Dock.Top); panel.Children.Add(element); }
            Header(LabelText(Title, 24, true));
            Header(LabelText(L("Selected apps", "Избрани приложения") + "   " + queue.Count + " / " + manifest.Packages.Count
                + "     ·     " + L("Manual", "Ръчно") + "   " + manifest.ManualApps.Count
                + "     ·     " + L("Restart", "Рестартиране") + "   " + Lang.T(reboot ? "Yes" : "No")));
            Header(LabelText(L("Preview only. No commands run here. Package availability and exact versions depend on winget.",
                "Само преглед. Тук не се изпълняват команди. Наличността на приложенията и точните версии зависят от winget.")));
            var close = ActionButton(L("Back", "Назад"), Close);
            DockPanel.SetDock(close, Dock.Bottom); panel.Children.Add(close);
            panel.Children.Add(new TextBox
            {
                IsReadOnly = true, FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                Background = Paper, Foreground = Ink, Padding = new Thickness(10), Margin = new Thickness(6),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Text = string.Join("\r\n\r\n", queue.Select(p => p.Name + "\r\nwinget " +
                    Winget.InstallArgs(p.Id, p.Source, pinned && Winget.IsPinnableVersion(p.Version) ? p.Version : null)))
            });
        }
    }
}
