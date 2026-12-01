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
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Pwm.App.Services;

namespace Pwm.App.Views;

/// <summary>Offline colour picker: HSV sliders, hex input, quick palette. Reports changes live.</summary>
public sealed class ColorPickerWindow : Window
{
    private static readonly string[] Palette =
    {
        "#34D399", "#10B981", "#22C55E", "#84CC16", "#EAB308", "#F59E0B", "#F97316", "#EF4444", "#F43F5E", "#EC4899",
        "#D946EF", "#A855F7", "#8B5CF6", "#6366F1", "#3B82F6", "#0EA5E9", "#06B6D4", "#14B8A6", "#FFFFFF", "#E5E7EB",
        "#9CA3AF", "#6B7280", "#374151", "#1F2937", "#111827", "#000000", "#F6F7F9", "#FFFDF8", "#0F1114", "#15181D",
    };

    private readonly Slider _h = new() { Minimum = 0, Maximum = 360 };
    private readonly Slider _s = new() { Minimum = 0, Maximum = 100 };
    private readonly Slider _v = new() { Minimum = 0, Maximum = 100 };
    private readonly TextBox _hex = new() { Width = 110, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Border _preview = new() { Height = 56, BorderThickness = new Thickness(1) };
    private bool _sync;

    public Color Result { get; private set; }
    public event Action<Color>? Preview;

    public ColorPickerWindow(Window owner, string title, Color initial)
    {
        Owner = owner;
        Title = title;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Style = (Style)Application.Current.Resources["BaseWindow"];
        _preview.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
        Result = initial;

        var body = new StackPanel { Margin = new Thickness(20, 18, 20, 16) };
        body.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("H1"), FontSize = 17, Margin = new Thickness(0, 0, 0, 12) });
        body.Children.Add(_preview);
        body.Children.Add(Row("Hue", _h));
        body.Children.Add(Row("Saturation", _s));
        body.Children.Add(Row("Brightness", _v));
        var hexRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        hexRow.Children.Add(new TextBlock { Text = "Hex", Width = 90, VerticalAlignment = VerticalAlignment.Center });
        hexRow.Children.Add(_hex);
        body.Children.Add(hexRow);

        var grid = new UniformGrid { Columns = 10, Margin = new Thickness(0, 14, 0, 0) };
        foreach (var hex in Palette)
        {
            var col = ThemeService.Parse(hex, Colors.Black);
            var b = new Button { Height = 24, Margin = new Thickness(2), Padding = new Thickness(0), Background = new SolidColorBrush(col), ToolTip = hex };
            b.Click += (_, _) => SetColor(col, updateHex: true);
            grid.Children.Add(b);
        }
        body.Children.Add(grid);

        var ok = new Button { Content = "OK", MinWidth = 90, IsDefault = true, Style = (Style)FindResource("PrimaryButton") };
        var cancel = new Button { Content = "Cancel", MinWidth = 90, IsCancel = true };
        ok.Click += (_, _) => DialogResult = true;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        var footer = new Border { Padding = new Thickness(20, 10, 20, 10), BorderThickness = new Thickness(0, 1, 0, 0), Child = buttons };
        footer.SetResourceReference(Border.BackgroundProperty, "Bg0");
        footer.SetResourceReference(Border.BorderBrushProperty, "Line");
        DockPanel.SetDock(footer, Dock.Bottom);
        var root = new DockPanel();
        root.Children.Add(footer);
        root.Children.Add(body);
        Content = root;

        _h.ValueChanged += (_, _) => FromSliders();
        _s.ValueChanged += (_, _) => FromSliders();
        _v.ValueChanged += (_, _) => FromSliders();
        _hex.TextChanged += (_, _) =>
        {
            if (_sync) return;
            var t = _hex.Text.Trim();
            if (!t.StartsWith('#')) t = "#" + t;
            if (t.Length == 7 && ThemeService.Parse(t, Colors.Transparent) is var c && c != Colors.Transparent) SetColor(c, updateHex: false);
        };
        SetColor(initial, updateHex: true);
    }

    private static DockPanel Row(string label, Slider slider)
    {
        var d = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        d.Children.Add(new TextBlock { Text = label, Width = 90, VerticalAlignment = VerticalAlignment.Center });
        d.Children.Add(slider);
        return d;
    }

    private void FromSliders()
    {
        if (_sync) return;
        SetColor(FromHsv(_h.Value, _s.Value / 100, _v.Value / 100), updateHex: true, updateSliders: false);
    }

    private void SetColor(Color c, bool updateHex, bool updateSliders = true)
    {
        _sync = true;
        Result = c;
        _preview.Background = new SolidColorBrush(c);
        if (updateHex) _hex.Text = ThemeService.ToHex(c);
        if (updateSliders)
        {
            ToHsv(c, out var h, out var s, out var v);
            _h.Value = h; _s.Value = s * 100; _v.Value = v * 100;
        }
        _sync = false;
        Preview?.Invoke(c);
    }

    private static Color FromHsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x),
            < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x),
        };
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    private static void ToHsv(Color c, out double h, out double s, out double v)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        h = d == 0 ? 0 : max == r ? 60 * ((g - b) / d % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        if (h < 0) h += 360;
        s = max == 0 ? 0 : d / max;
        v = max;
    }
}
