using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using static OrclWAMP.Lang;
using static OrclWAMP.Desktop;

namespace OrclWAMP
{
    internal static class PasswordDialog
    {
        public const int MinLength = 8;
        internal static string Validate(string first,string second,bool confirm)
        {
            if (confirm && first.Length < MinLength) return F("Use at least {0} characters.", MinLength);
            if (confirm && first != second) return T("The two passwords are different.");
            return first.Length == 0 ? T("Please enter the password.") : "";
        }

        sealed class Entry : Grid
        {
            readonly PasswordBox secret = new PasswordBox { Padding = new Thickness(7), FontSize = 12 };
            readonly TextBox plain = new TextBox { Padding = new Thickness(7), FontSize = 12, IsUndoEnabled = false, Visibility = Visibility.Collapsed };
            public Entry(string label)
            {
                Margin = new Thickness(6);
                Children.Add(secret); Children.Add(plain);
                System.Windows.Automation.AutomationProperties.SetName(secret,label);
                System.Windows.Automation.AutomationProperties.SetName(plain,label);
            }
            public string Value => secret.Visibility == Visibility.Visible ? secret.Password : plain.Text;
            public void Activate() => secret.Focus();
            public void Reveal(bool visible)
            {
                if (visible) { plain.Text = secret.Password; secret.Clear(); }
                else { secret.Password = plain.Text; plain.Clear(); }
                secret.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
                plain.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            }
            public void ClearBoth() { secret.Clear(); plain.Clear(); }
        }

        public static string Ask(Forms.IWin32Window owner, string prompt, bool confirm)
        {
            var dialog = new ClassicDialog { Title = Program.AppName + "   /   " + T("Password"), Width = 580, Height = confirm ? 470 : 355,
                MinWidth = 390, MinHeight = 260, Background = CanvasColor, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            if (owner is Window w) dialog.Owner = w;
            else if (owner != null) new WindowInteropHelper(dialog).Owner = owner.Handle;
            var body = new StackPanel { Margin = new Thickness(10) };
            body.Children.Add(ClassicDialog.Heading(T("Password"))); dialog.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            body.Children.Add(LabelText(prompt));
            var first = new Entry(T("Password"));
            var second = new Entry(T("Type it again:"));
            body.Children.Add(first);
            if (confirm) { body.Children.Add(LabelText(T("Type it again:"))); body.Children.Add(second); }
            var show = new CheckBox { Content = T("Show password"), Foreground = Ink, FontSize = 12, Margin = new Thickness(6) };
            show.Checked += (s,e) => { first.Reveal(true); second.Reveal(true); };
            show.Unchecked += (s,e) => { first.Reveal(false); second.Reveal(false); };
            body.Children.Add(show);
            var error = LabelText(""); error.Foreground=ClassicDialog.Colors.Error;
            body.Children.Add(error);
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            body.Children.Add(buttons);
            var ok = ActionButton(T("OK"),() => {
                error.Text = Validate(first.Value,second.Value,confirm);
                if (error.Text == "") dialog.DialogResult = true;
                else error.BringIntoView();
            },true);
            ok.IsDefault = true;
            var cancel = ActionButton(T("Cancel"),() => dialog.DialogResult = false);
            cancel.IsCancel = true;
            buttons.Children.Add(ok); buttons.Children.Add(cancel);
            dialog.Loaded += (s,e) => first.Activate();
            try { return dialog.ShowDialog() == true ? first.Value : null; }
            finally { first.ClearBoth(); second.ClearBoth(); }
        }
    }
}
