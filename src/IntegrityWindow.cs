using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal sealed class IntegrityWindow : ClassicDialog
    {
        readonly PasswordBox password = new PasswordBox { Margin = new Thickness(6), Padding = new Thickness(8) };
        readonly PasswordBox repeat = new PasswordBox { Margin = new Thickness(6), Padding = new Thickness(8) };
        readonly StackPanel page = new StackPanel { Margin = new Thickness(10) };
        readonly TextBlock status = LabelText("");
        public IntegrityWindow()
        {
            Title = L("Package protection", "Защита на пакета");
            Width = 620; Height = 535;
            Background = CanvasColor;
            Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            page.Children.Add(Heading(Title));
            page.Children.Add(LabelText(L("Encrypt a copy of a migration package. Keep the original in a safe location. The archive password cannot be recovered.",
                "Шифровайте копие на миграционен пакет. Пазете оригинала на сигурно място. Забравена парола за архива не може да се възстанови.")));
            page.Children.Add(LabelText(L("Password", "Парола"), 14, true));
            page.Children.Add(password);
            page.Children.Add(LabelText(L("Repeat for encryption only (12 characters minimum)", "Повторете само при шифроване (поне 12 знака)"), 14, true));
            page.Children.Add(repeat);
            page.Children.Add(ActionButton(L("Encrypt package…", "Шифроване на пакет…"), Encrypt, true));
            page.Children.Add(ActionButton(L("Extract readable copy…", "Извличане на нешифровано копие…"), Extract));
            page.Children.Add(ActionButton(L("Verify package checksums…", "Проверка на контролни суми…"), Verify));
            page.Children.Add(status);
            Closing += (s, e) => e.Cancel = !page.IsEnabled;
        }

        string ManifestPath()
        {
            var dialog = new OpenFileDialog { Filter = "OrclWAMP|" + Program.ManifestFileName };
            return dialog.ShowDialog(HostWindow) == true ? dialog.FileName : null;
        }

        void Verify()
        {
            string path = ManifestPath();
            if (path == null) return;
            Work(() =>
            {
                Integrity.Verify(path);
                return Manifest.Load(path).Indexed ? L("Checksums match.", "Контролните суми съвпадат.") :
                    L("Older package without checksums.", "Стар пакет без контролни суми.");
            });
        }

        void Encrypt()
        {
            var pw = password.Password;
            if (pw.Length < 12 || pw != repeat.Password)
                throw new ArgumentException(L("Enter the same password of at least 12 characters twice.", "Въведете еднаква парола от поне 12 знака два пъти."));
            string path = ManifestPath();
            if (path == null) return;
            var target = new SaveFileDialog { Filter = "OrclWAMP|*.owa", DefaultExt = ".owa", FileName = "OrclWAMP-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") };
            if (target.ShowDialog(HostWindow) != true) return;
            string output = target.FileName;
            if (File.Exists(output)) throw new IOException(L("Choose a new file name.", "Изберете ново име за файла."));
            Work(() => { IntegrityArchive.Pack(path, output, pw); return output; });
        }

        void Extract()
        {
            var pw = password.Password;
            if (pw.Length == 0) throw new ArgumentException(L("Enter the archive password.", "Въведете паролата за архива."));
            var file = new OpenFileDialog { Filter = "OrclWAMP|*.owa" };
            if (file.ShowDialog(HostWindow) != true) return;
            using var folder = new System.Windows.Forms.FolderBrowserDialog { Description = L("Extract into a new subfolder", "Извличане в нова подпапка") };
            if (folder.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            string parent = folder.SelectedPath, input = file.FileName;
            Work(() => IntegrityArchive.Unpack(input, parent, pw));
        }

        async void Work(Func<string> action)
        {
            password.Clear();
            repeat.Clear();
            status.Text = L("Working…", "Обработка…");
            page.IsEnabled = false;
            try { status.Text = await Task.Run(action); }
            catch (Exception ex) { status.Text = ex.Message; }
            finally { page.IsEnabled = true; }
        }
    }
}
