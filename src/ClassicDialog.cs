using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Markup;

namespace OrclWAMP
{
    // One palette per UI thread, including WPF dialogs owned by the compatibility forms.
    internal class ClassicDialog : Window
    {
        [ThreadStatic] static Palette current;
        internal static Palette Colors => current ?? (current=new Palette());
        internal sealed class Palette
        {
            public readonly SolidColorBrush Ink=new SolidColorBrush(), Field=new SolidColorBrush(),
                Canvas=new SolidColorBrush(), Accent=new SolidColorBrush(), Subtle=new SolidColorBrush(),
                Active=new SolidColorBrush(), Good=new SolidColorBrush(), Error=new SolidColorBrush(),
                Busy=new SolidColorBrush(), Warning=new SolidColorBrush();
            static Color Convert(System.Drawing.Color c)=>Color.FromRgb(c.R,c.G,c.B);
            public Palette(){Refresh();}
            static void Set(SolidColorBrush brush,System.Drawing.Color color){
                brush.Color=Convert(color);
            }
            public void Refresh()
            {
                Set(Ink,Theme.Text);Set(Field,Theme.Surface);
                Set(Canvas,Theme.Back);Set(Accent,Theme.Accent);
                Set(Subtle,Theme.Muted);Set(Active,Theme.ToggleOn);
                Set(Good,Theme.Ok);Set(Error,Theme.Fail);
                Set(Busy,Theme.Busy);Set(Warning,Theme.Warn);
            }
        }

        public ClassicDialog()
        {
            FontFamily=new FontFamily("Segoe UI");
            FontSize=12;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            Background=Colors.Canvas;Foreground=Colors.Ink;
            Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(ClassicWindow.Styles));
            Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Controls));
            ApplyPalette();
            SourceInitialized+=(s,e)=>{
                Theme.Changed+=Changed;
                ApplyPalette();
            };
            Closed+=(s,e)=>Theme.Changed-=Changed;
        }
        // Compatibility forms can still display a standalone WPF window. In the
        // main shell only its content is mounted, with its own local resources.
        internal ClassicWindow Shell {get; private set;}
        internal Window HostWindow => (Window)Shell ?? this;
        internal IntPtr HostHandle => new WindowInteropHelper(HostWindow).Handle;
        internal bool TracksChanges => this is Wizard || this is ScheduleDialog || this is FilesForm ||
            this is SettingsForm || this is AppConfigsForm || this is MatchesForm || this is SearchForm;
        internal bool Accepted {get; private set;}
        bool ended;
        public new bool IsVisible => !ended && (Shell!=null || base.IsVisible);
        public new bool? DialogResult {
            get=>Shell!=null?Accepted:base.DialogResult;
            set{
                if(Shell==null){base.DialogResult=value;return;}
                Accepted=value==true;
                Close();
                if(!ended)Accepted=false;
            }
        }
        internal FrameworkElement Detach(ClassicWindow shell)
        {
            Shell=shell;
            Theme.Changed+=Changed;
            Closed+=(s,e)=>ended=true;
            var view=(FrameworkElement)Content;
            Content=null;
            // Keep the original close handlers and respect the minimum usable page height.
            var wrap=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
            view.MinWidth=Math.Max(view.MinWidth,MinWidth);
            view.MinHeight=Math.Max(view.MinHeight,MinHeight);
            // Give inner lists finite bounds even inside this outer scroll viewer.
            var host=new Grid();
            host.Children.Add(view);
            wrap.Content=host;
            wrap.ScrollChanged+=(s,e)=>{
                if(e.OriginalSource!=wrap)return;
                if(wrap.ViewportWidth>0)host.Width=Math.Max(view.MinWidth,wrap.ViewportWidth);
                if(wrap.ViewportHeight>0)host.Height=Math.Max(view.MinHeight,wrap.ViewportHeight);
            };
            return wrap;
        }
        internal void StartTab()=>RaiseEvent(new RoutedEventArgs(LoadedEvent,this));
        internal static ClassicWindow FindShell(object owner)=>owner as ClassicWindow ?? (owner as ClassicDialog)?.Shell;
        internal System.Threading.Tasks.Task<bool> PickAsync(Window owner)
        {
            var shell=FindShell(owner);
            if(shell!=null)return shell.Pick(owner,this);
            Owner=owner;
            return System.Threading.Tasks.Task.FromResult(ShowDialog()==true);
        }
        internal bool PromptFor(object owner)
        {
            var shell=FindShell(owner);
            if(shell!=null)return shell.Prompt(this);
            if(owner is Window w)Owner=w;
            else if(owner is System.Windows.Forms.IWin32Window f)new WindowInteropHelper(this).Owner=f.Handle;
            return ShowDialog()==true;
        }
        void Changed()
        {
            if(Dispatcher.CheckAccess())ApplyPalette();
            else if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(ApplyPalette));
        }
        void ApplyPalette()
        {
            Colors.Refresh();
            bool dark=Theme.IsDark;
            Resources["Field"]=Colors.Field.CloneCurrentValue();
            Resources["Ink"]=Colors.Ink.CloneCurrentValue();
            Resources["CanvasBrush"]=Colors.Canvas.CloneCurrentValue();
            Resources["ButtonFace"]=Desktop.Paint(dark?"373737":"F8F8F8");
            Resources["ButtonEdge"]=Desktop.Paint(dark?"494949":"C5C5C5");
            Resources["Hover"]=Desktop.Paint(dark?"484848":"E5F1FB");
            Resources["Selected"]=Desktop.Paint(dark?"214871":"CFE7FF");
            Resources["Heading"]=Desktop.Paint(dark?"323232":"F3F3F3");
            Resources["Outline"]=Desktop.Paint(dark?"888888":"999999");
            Resources["Focus"]=Desktop.Paint(dark?"62B3FF":"0067C0");
            var hwnd=new WindowInteropHelper(this).Handle;
            if(hwnd!=IntPtr.Zero)Theme.ApplyTitleBar(hwnd);
        }

        internal static FrameworkElement Heading(string title)
        {
            return new TextBlock{Text=title,Foreground=Colors.Ink,FontSize=15,TextWrapping=TextWrapping.Wrap,
                FontWeight=FontWeights.SemiBold,Margin=new Thickness(4,2,4,7)};
        }

        // Local templates only. Keep the native editing, focus and automation behaviour.
        const string Controls=@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Button'>
    <Setter Property='Background' Value='{DynamicResource ButtonFace}'/>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource ButtonEdge}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='HorizontalContentAlignment' Value='Center'/>
    <Setter Property='Padding' Value='11,5'/>
    <Setter Property='Margin' Value='3'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='face' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='0' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='face' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='face' Property='Background' Value='{DynamicResource Selected}'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='face' Property='BorderBrush' Value='{DynamicResource Focus}'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='Input' TargetType='Control'>
    <Setter Property='Background' Value='{DynamicResource Field}'/>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource Outline}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='4,3'/>
    <Style.Triggers>
      <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter Property='BorderBrush' Value='{DynamicResource Focus}'/></Trigger>
    </Style.Triggers>
  </Style>
  <Style TargetType='TextBox' BasedOn='{StaticResource Input}'>
    <Setter Property='CaretBrush' Value='{DynamicResource Ink}'/>
  </Style>
  <Style TargetType='PasswordBox' BasedOn='{StaticResource Input}'>
    <Setter Property='CaretBrush' Value='{DynamicResource Ink}'/>
  </Style>
  <Style TargetType='ComboBox' BasedOn='{StaticResource Input}'>
    <Setter Property='Template' Value='{DynamicResource Filter}'/>
  </Style>
  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
    <Setter Property='Padding' Value='6,4'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Setter Property='Background' Value='{DynamicResource Field}'/>
    <Style.Triggers>
      <Trigger Property='IsSelected' Value='True'><Setter Property='Background' Value='{DynamicResource Selected}'/></Trigger>
      <Trigger Property='IsHighlighted' Value='True'><Setter Property='Background' Value='{DynamicResource Hover}'/></Trigger>
    </Style.Triggers>
  </Style>
  <Style TargetType='ListBox' BasedOn='{StaticResource Input}'/>
  <Style TargetType='ListView' BasedOn='{StaticResource Input}'><Setter Property='Padding' Value='0'/></Style>
  <Style x:Key='Column' TargetType='ButtonBase'>
    <Setter Property='Background' Value='{DynamicResource Heading}'/>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource ButtonEdge}'/>
    <Setter Property='BorderThickness' Value='0,0,1,1'/>
    <Setter Property='HorizontalContentAlignment' Value='Left'/>
    <Setter Property='Padding' Value='7,4'/>
  </Style>
  <Style TargetType='GridViewColumnHeader' BasedOn='{StaticResource Column}'/>
  <Style TargetType='DataGridColumnHeader' BasedOn='{StaticResource Column}'/>
  <Style TargetType='DataGrid' BasedOn='{StaticResource Input}'>
    <Setter Property='RowBackground' Value='{DynamicResource Field}'/>
    <Setter Property='VerticalGridLinesBrush' Value='{DynamicResource ButtonEdge}'/>
    <Setter Property='GridLinesVisibility' Value='Vertical'/>
    <Setter Property='Padding' Value='0'/>
  </Style>
  <Style TargetType='DataGridCell'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Style.Triggers>
      <Trigger Property='IsSelected' Value='True'><Setter Property='Background' Value='{DynamicResource Selected}'/></Trigger>
    </Style.Triggers>
  </Style>
  <Style x:Key='ClassicRow' TargetType='ListViewItem'>
    <Setter Property='Padding' Value='3,2'/>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ListViewItem'>
          <Border x:Name='row' Background='Transparent' Padding='{TemplateBinding Padding}'>
            <GridViewRowPresenter Content='{TemplateBinding Content}' Columns='{Binding Path=View.Columns, RelativeSource={RelativeSource AncestorType=ListView}}'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='row' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
            <Trigger Property='IsSelected' Value='True'><Setter TargetName='row' Property='Background' Value='{DynamicResource Selected}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ListViewItem' BasedOn='{StaticResource ClassicRow}'/>
</ResourceDictionary>";
    }
}
