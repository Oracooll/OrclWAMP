using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace OrclWAMP
{
    internal sealed partial class ClassicWindow
    {
        // Embedded constant templates use WPF control behaviour and keyboard handling.
        internal const string Styles = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='CheckBox'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <DockPanel Background='Transparent'>
            <Border Name='square' BorderBrush='#949494' BorderThickness='1' Width='13' Height='13'
                    Background='#FAFAFA' CornerRadius='2.5'>
              <Path Name='check' Visibility='Collapsed' Data='M 2 5 L 4.5 8 L 9 2'
                    Stroke='White' StrokeThickness='1.3' StrokeLineJoin='Round'/>
            </Border>
            <ContentPresenter VerticalAlignment='Center' Margin='5,0,0,0'/>
          </DockPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='square' Property='Background' Value='#0067C0'/>
              <Setter TargetName='square' Property='BorderBrush' Value='#0067C0'/>
              <Setter TargetName='check' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='square' Property='BorderBrush' Value='#439AE8'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <ControlTemplate x:Key='Filter' TargetType='ComboBox'>
    <Grid>
      <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
        <ToggleButton.Template>
          <ControlTemplate TargetType='ToggleButton'>
            <Border BorderBrush='#999999' BorderThickness='1' Background='{DynamicResource Field}'/>
          </ControlTemplate>
        </ToggleButton.Template>
      </ToggleButton>
      <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' Margin='5,3,22,3' IsHitTestVisible='False'/>
      <Path Data='M 0 0 L 4 4 L 8 0' Stroke='{TemplateBinding Foreground}' HorizontalAlignment='Right'
            VerticalAlignment='Center' Margin='6' IsHitTestVisible='False'/>
      <Popup Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True'>
        <Border Background='{DynamicResource Field}' BorderBrush='#999999' BorderThickness='1'
                MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>
          <ScrollViewer MaxHeight='260' VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer>
        </Border>
      </Popup>
    </Grid>
  </ControlTemplate>
</ResourceDictionary>";
        void SetStyles()
        {
            var styles=(ResourceDictionary)XamlReader.Parse(Styles);
            styles["Field"]=ColorOf(Theme.Surface);
            root.Resources=styles;
            view.Template=(ControlTemplate)styles["Filter"];
            view.Foreground=text;
            var itemStyle=new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(ForegroundProperty,text));
            itemStyle.Setters.Add(new Setter(PaddingProperty,new Thickness(5,4,5,4)));
            var highlight=new Trigger{Property=ComboBoxItem.IsHighlightedProperty,Value=true};
            highlight.Setters.Add(new Setter(ForegroundProperty,System.Windows.Media.Brushes.Black));
            itemStyle.Triggers.Add(highlight);view.ItemContainerStyle=itemStyle;
        }
    }
}
