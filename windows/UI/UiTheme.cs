using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace ZeroBox.UI
{
    internal static class UiTheme
    {
        public static readonly SolidColorBrush BgBase = BrushFromHex("#0B0F19");
        public static readonly SolidColorBrush BgSidebar = BrushFromHex("#0F1524");
        public static readonly SolidColorBrush BgCard = BrushFromHex("#151D30");
        public static readonly SolidColorBrush BgCardHover = BrushFromHex("#1C2740");
        public static readonly SolidColorBrush BgInput = BrushFromHex("#0D1322");
        public static readonly SolidColorBrush BorderSubtle = BrushFromHex("#24304B");
        public static readonly SolidColorBrush BorderAccent = BrushFromHex("#00E5FF");

        public static readonly SolidColorBrush TextPrimary = BrushFromHex("#F1F5F9");
        public static readonly SolidColorBrush TextSecondary = BrushFromHex("#94A3B8");
        public static readonly SolidColorBrush TextMuted = BrushFromHex("#64748B");

        public static readonly SolidColorBrush AccentCyan = BrushFromHex("#00E5FF");
        public static readonly SolidColorBrush AccentEmerald = BrushFromHex("#10B981");
        public static readonly SolidColorBrush AccentAmber = BrushFromHex("#F59E0B");
        public static readonly SolidColorBrush AccentCrimson = BrushFromHex("#EF4444");
        public static readonly SolidColorBrush AccentPurple = BrushFromHex("#8B5CF6");

        public static SolidColorBrush BrushFromHex(string hex)
        {
            SolidColorBrush b = (SolidColorBrush)(new BrushConverter().ConvertFrom(hex));
            b.Freeze();
            return b;
        }

        public static Border CreateCard(UIElement child, Thickness? margin = null, SolidColorBrush borderBrush = null)
        {
            Border b = new Border();
            b.Background = BgCard;
            b.BorderBrush = borderBrush ?? BorderSubtle;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(12);
            b.Padding = new Thickness(16);
            b.Margin = margin ?? new Thickness(0, 0, 0, 12);
            b.Child = child;
            return b;
        }

        public static Border CreateBadge(string text, SolidColorBrush color)
        {
            Border b = new Border();
            Color c = color.Color;
            b.Background = new SolidColorBrush(Color.FromArgb(38, c.R, c.G, c.B));
            b.BorderBrush = new SolidColorBrush(Color.FromArgb(120, c.R, c.G, c.B));
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(6);
            b.Padding = new Thickness(8, 3, 8, 3);
            b.VerticalAlignment = VerticalAlignment.Center;

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Foreground = color;
            tb.FontSize = 11;
            tb.FontWeight = FontWeights.SemiBold;
            b.Child = tb;
            return b;
        }

        public static Button CreateActionButton(string text, SolidColorBrush accent, bool primary)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Cursor = System.Windows.Input.Cursors.Hand;
            btn.FontSize = 13;
            btn.FontWeight = FontWeights.SemiBold;
            btn.Padding = new Thickness(16, 9, 16, 9);
            btn.Foreground = primary ? BrushFromHex("#071018") : TextPrimary;

            Color c = accent.Color;
            string bgHex = primary
                ? string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B)
                : "#1B253D";
            string hoverHex = primary
                ? string.Format("#{0:X2}{1:X2}{2:X2}", Math.Min(255, c.R + 25), Math.Min(255, c.G + 25), Math.Min(255, c.B + 25))
                : "#263556";
            string borderHex = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Border x:Name='bd' Background='" + bgHex + "' BorderBrush='" + borderHex + "' BorderThickness='1' CornerRadius='8' Padding='{TemplateBinding Padding}'>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter TargetName='bd' Property='Background' Value='" + hoverHex + "'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsEnabled' Value='False'>" +
                "      <Setter TargetName='bd' Property='Opacity' Value='0.45'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";

            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return btn;
        }

        /// <summary>
        /// Modern iOS/Material-style sliding pill ToggleSwitch for independent ZeroBox security policies.
        /// </summary>
        public static ToggleButton CreatePillSwitch(bool initialValue, string activeHexColor)
        {
            ToggleButton toggle = new ToggleButton();
            toggle.IsChecked = initialValue;
            toggle.Width = 50;
            toggle.Height = 26;
            toggle.Cursor = System.Windows.Input.Cursors.Hand;
            toggle.VerticalAlignment = VerticalAlignment.Center;

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ToggleButton'>" +
                "  <Border x:Name='track' Width='50' Height='26' CornerRadius='13' Background='#2A3652' BorderBrush='#3B4C70' BorderThickness='1'>" +
                "    <Ellipse x:Name='thumb' Width='20' Height='20' Fill='#E2E8F0' HorizontalAlignment='Left' Margin='2,0,0,0'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsChecked' Value='True'>" +
                "      <Setter TargetName='track' Property='Background' Value='" + activeHexColor + "'/>" +
                "      <Setter TargetName='track' Property='BorderBrush' Value='" + activeHexColor + "'/>" +
                "      <Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/>" +
                "      <Setter TargetName='thumb' Property='Margin' Value='0,0,2,0'/>" +
                "      <Setter TargetName='thumb' Property='Fill' Value='#081018'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";

            toggle.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return toggle;
        }

        public static TextBox CreateDarkTextBox(string placeholderOrText, bool isMultiline)
        {
            TextBox tb = new TextBox();
            tb.Text = placeholderOrText ?? string.Empty;
            tb.Background = BgInput;
            tb.Foreground = TextPrimary;
            tb.CaretBrush = AccentCyan;
            tb.BorderBrush = BorderSubtle;
            tb.BorderThickness = new Thickness(1);
            tb.Padding = new Thickness(10, 8, 10, 8);
            tb.FontSize = 13;
            if (isMultiline)
            {
                tb.AcceptsReturn = true;
                tb.TextWrapping = TextWrapping.Wrap;
                tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            }
            return tb;
        }

        public static TextBlock CreateSectionTitle(string title, string subtitle)
        {
            TextBlock tb = new TextBlock();
            tb.Text = title;
            tb.Foreground = TextPrimary;
            tb.FontSize = 17;
            tb.FontWeight = FontWeights.Bold;
            tb.Margin = new Thickness(0, 0, 0, string.IsNullOrEmpty(subtitle) ? 8 : 2);
            return tb;
        }
    }
}
