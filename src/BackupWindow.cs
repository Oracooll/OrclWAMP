using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class BackupWindow : Window
    {
        readonly StackPanel page = new StackPanel { Margin = new Thickness(22) };
        readonly TextBlock status = LabelText("");
        readonly TextBox source = PathBox("SnapshotInput"), destination = PathBox("SnapshotOutput");
        readonly ComboBox frequency = Choices(new[] { L("Daily", "Всеки ден"), L("Weekly", "Всяка седмица"), L("Monthly on day 1", "На първо число") }, "SnapshotFrequency", 0);
        readonly ComboBox hour = Choices(Enumerable.Range(0, 24).Select(h => h.ToString("00") + ":00").ToArray(), "SnapshotHour", 20);
        readonly TextBox retention = new TextBox { Text = AppSettings.Get("SnapshotKeep") ?? "7", Padding = new Thickness(6), Width = 60, Margin = new Thickness(5) };

        static TextBox PathBox(string key) => new TextBox { Text = AppSettings.Get(key) ?? "", Margin = new Thickness(5), Padding = new Thickness(8) };
        static ComboBox Choices(string[] values, string key, int fallback) => new ComboBox
        {
            ItemsSource = values, Margin = new Thickness(5), Padding = new Thickness(7),
            SelectedIndex = int.TryParse(AppSettings.Get(key), out int n) && n >= 0 && n < values.Length ? n : fallback
        };

        public BackupWindow()
        {
            Title = L("Incremental backups", "Инкрементални архиви");
            Width = 805; Height = 745; MinWidth = 480; MinHeight = 440;
            Background = CanvasColor;
            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            page.Children.Add(LabelText(Title, 25, true));
            page.Children.Add(LabelText(L("Back up a folder to a separate drive or network share. Snapshots are unencrypted. Use a private destination. Only new content is copied.",
                "Архивирайте папка на друг диск или в мрежов ресурс. Архивите не са шифровани. Изберете защитена папка. Копира се само ново съдържание.")));
            AddFolder(L("Source", "Източник"), source);
            AddFolder(L("Destination", "Цел"), destination);
            var row = new WrapPanel();
            row.Children.Add(LabelText(L("Keep 1–365 versions", "Запази 1–365 версии"), 15, true));
            row.Children.Add(retention);
            row.Children.Add(ActionButton(L("Back up now", "Архивирай сега"), () => Start(false), true));
            page.Children.Add(row);
            page.Children.Add(LabelText(L("Schedule while signed in", "График при влязъл потребител"), 18, true));
            page.Children.Add(LabelText(L("Saved schedule at opening   ", "Записан график при отваряне   ") +
                (string.IsNullOrEmpty(AppSettings.Get("SnapshotFrequency")) ? "—" : frequency.SelectedItem + "   " + hour.SelectedItem), 14));
            page.Children.Add(LabelText(L("Weekly starts at the next chosen hour and repeats every seven days. The schedule uses the saved folders.",
                "Седмичната задача започва при следващото настъпване на избрания час и се повтаря на седем дни. Използва записаните папки."), 14));
            var schedule = new WrapPanel();
            schedule.Children.Add(frequency);
            schedule.Children.Add(hour);
            schedule.Children.Add(ActionButton(L("Save schedule", "Запиши графика"), () => Start(true)));
            schedule.Children.Add(ActionButton(L("Disable", "Изключи"), () => Work(BackupStore.UnSchedule)));
            page.Children.Add(schedule);
            page.Children.Add(LabelText(L("Last scheduled run   ", "Последно изпълнение по график   ") + (AppSettings.Get("SnapshotResult") ?? "—"), 14));
            page.Children.Add(LabelText(L("Saved versions", "Запазени версии"), 18, true));
            var actions = new WrapPanel();
            actions.Children.Add(ActionButton(L("Extract version…", "Извличане на версия…"), Extract));
            actions.Children.Add(ActionButton(L("Compare two versions…", "Сравняване на версии…"), Compare));
            actions.Children.Add(ActionButton(L("Protect package…", "Защита на пакет…"), () => Open(this, new IntegrityWindow())));
            page.Children.Add(actions);
            page.Children.Add(status);
            Closing += (s, e) => e.Cancel = !page.IsEnabled;
        }

        static string Folder(string title)
        {
            using var chooser = new System.Windows.Forms.FolderBrowserDialog { Description = title };
            return chooser.ShowDialog() == System.Windows.Forms.DialogResult.OK ? chooser.SelectedPath : null;
        }

        void AddFolder(string text, TextBox input)
        {
            var row = new DockPanel();
            var choose = ActionButton(text + "…", () => input.Text = Folder(text) ?? input.Text);
            choose.Width = 155;
            DockPanel.SetDock(choose, Dock.Left);
            row.Children.Add(choose);
            row.Children.Add(input);
            page.Children.Add(row);
        }

        void Start(bool scheduled)
        {
            string from = source.Text.Trim(), to = destination.Text.Trim();
            int period = frequency.SelectedIndex, time = hour.SelectedIndex;
            if (!Directory.Exists(from) || !Directory.Exists(to)) throw new IOException(L("Choose two existing folders.", "Изберете две съществуващи папки."));
            if (!int.TryParse(retention.Text, out int keep) || keep < 1 || keep > 365) throw new ArgumentException(L("Choose 1–365 versions.", "Изберете 1–365 версии."));
            if (MessageBox.Show(this, (scheduled ? L("Replace the schedule?", "Замяна на графика?") : L("Start backup?", "Стартиране на архивирането?"))
                + "\n" + from + "\n→ " + to + "\n" + L("Older versions beyond this limit will be deleted: ", "По-старите версии над този лимит ще бъдат изтрити: ") + keep,
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            Work(() => scheduled ? BackupStore.Schedule(from, to, keep, period, time) : BackupStore.Capture(from, to, keep));
        }

        string VersionFile(string title)
        {
            var chooser = new Microsoft.Win32.OpenFileDialog { Filter = "OrclWAMP|*.snapshot.json", Title = title };
            string dir = Path.Combine(destination.Text.Trim(), BackupStore.Folder);
            if (Directory.Exists(dir)) chooser.InitialDirectory = dir;
            return chooser.ShowDialog(this) == true ? chooser.FileName : null;
        }

        void Extract()
        {
            string path = VersionFile(L("Select a version", "Изберете версия"));
            if (path == null) return;
            string parent = Folder(L("Extract to a new subfolder", "Извличане в нова подпапка"));
            if (parent != null) Work(() => BackupStore.Restore(path, parent));
        }

        void Compare()
        {
            var older = VersionFile(L("First version", "Първа версия"));
            if (older == null) return;
            var newer = VersionFile(L("Second version", "Втора версия"));
            if (newer != null) Work(() => BackupStore.Compare(older, newer));
        }

        async void Work(Func<string> action)
        {
            page.IsEnabled = false;
            status.Text = L("Working…", "Обработка…");
            try { status.Text = await Task.Run(action); }
            catch (Exception ex) { status.Text = ex.GetBaseException().Message; }
            finally { page.IsEnabled = true; status.BringIntoView(); }
        }
    }
}
