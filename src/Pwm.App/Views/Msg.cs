// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pwm.App.Views;

/// <summary>Dark, themed replacement for MessageBox.Show (same arguments and result).</summary>
public static class Msg
{
    public static MessageBoxResult Show(string text, string caption = "PWM",
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None) =>
        Show(null, text, caption, buttons, icon);

    public static MessageBoxResult Show(Window? owner, string text, string caption = "PWM",
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None)
    {
        owner ??= Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var res = Application.Current.Resources;
        var w = new Window
        {
            Title = caption,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = owner == null,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Style = (Style)res["BaseWindow"],
        };
        if (owner != null && owner.IsLoaded) w.Owner = owner;

        var (glyph, brushKey) = icon switch
        {
            MessageBoxImage.Error => ("", "Danger"),
            MessageBoxImage.Warning => ("", "Warning"),
            MessageBoxImage.Question => ("", "Accent"),
            MessageBoxImage.Information => ("", "Accent"),
            _ => ((string?)null, "Accent"),
        };

        var root = new DockPanel();
        var stripe = new Border { Background = (Brush)res[brushKey] };
        stripe.SetResourceReference(FrameworkElement.HeightProperty, "StripeHeight");
        DockPanel.SetDock(stripe, Dock.Top);
        root.Children.Add(stripe);

        var footer = new Border
        {
            Background = (Brush)res["Bg0"],
            BorderBrush = (Brush)res["Line"],
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        var buttonRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        footer.Child = buttonRow;
        root.Children.Add(footer);

        var body = new DockPanel { Margin = new Thickness(20, 18, 20, 18) };
        if (glyph != null)
        {
            var ic = new TextBlock
            {
                Text = glyph,
                FontFamily = (FontFamily)res["Icons"],
                FontSize = 22,
                Foreground = (Brush)res[brushKey],
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Top,
            };
            DockPanel.SetDock(ic, Dock.Left);
            body.Children.Add(ic);
        }
        body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 19 });
        root.Children.Add(body);
        w.Content = root;

        var result = MessageBoxResult.None;
        void Add(string label, MessageBoxResult r, bool primary = false, bool isDefault = false, bool isCancel = false)
        {
            var b = new Button { Content = label, MinWidth = 90, IsDefault = isDefault, IsCancel = isCancel };
            if (primary) b.Style = (Style)res["PrimaryButton"];
            b.Click += (_, _) => { result = r; w.Close(); };
            buttonRow.Children.Add(b);
        }
        switch (buttons)
        {
            case MessageBoxButton.YesNo:
                Add("No", MessageBoxResult.No, isCancel: true);
                Add("Yes", MessageBoxResult.Yes, primary: true, isDefault: true);
                break;
            case MessageBoxButton.YesNoCancel:
                Add("Cancel", MessageBoxResult.Cancel, isCancel: true);
                Add("No", MessageBoxResult.No);
                Add("Yes", MessageBoxResult.Yes, primary: true, isDefault: true);
                break;
            case MessageBoxButton.OKCancel:
                Add("Cancel", MessageBoxResult.Cancel, isCancel: true);
                Add("OK", MessageBoxResult.OK, primary: true, isDefault: true);
                break;
            default:
                Add("OK", MessageBoxResult.OK, primary: true, isDefault: true, isCancel: true);
                break;
        }
        w.ShowDialog();
        if (result == MessageBoxResult.None)
            result = buttons switch
            {
                MessageBoxButton.YesNo => MessageBoxResult.No,
                MessageBoxButton.OK => MessageBoxResult.OK,
                _ => MessageBoxResult.Cancel,
            };
        return result;
    }
}
