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

/// <summary>
/// Studio DLLusion vector emblem for PWM: Obsidian chassis with Crimson HUD corner brackets,
/// an Emerald hexagonal vault shield, shackle, and cipher keyhole. Renders crisply at any DPI
/// and generates the native WPF <see cref="ImageSource"/> for window title bars.
/// </summary>
public sealed class BrandLogo : Border
{
    private static ImageSource? _cachedWindowIcon;

    public double Size
    {
        get => Width;
        set
        {
            Width = value;
            Height = value;
        }
    }

    public BrandLogo()
    {
        Width = 38;
        Height = 38;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        Child = new Image
        {
            Source = CreateLogoDrawing(),
            Stretch = Stretch.Uniform,
        };
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    public static ImageSource CreateWindowIcon() => _cachedWindowIcon ??= CreateLogoDrawing();

    public static DrawingImage CreateLogoDrawing()
    {
        var group = new DrawingGroup();

        // 1. Obsidian rounded chassis (0..64 coordinate space)
        var chassisBrush = new LinearGradientBrush(
            Color.FromRgb(0x09, 0x0C, 0x13),
            Color.FromRgb(0x12, 0x18, 0x24),
            new Point(0, 0),
            new Point(1, 1));
        var chassisPen = new Pen(new SolidColorBrush(Color.FromRgb(0x25, 0x31, 0x46)), 2.0);
        group.Children.Add(new GeometryDrawing(
            chassisBrush,
            chassisPen,
            new RectangleGeometry(new Rect(2, 2, 60, 60), 13, 13)));

        // 2. Crimson Studio DLLusion HUD corner accents (#FF1E2D)
        var crimsonPen = new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0x1E, 0x2D)), 2.4)
        {
            StartLineCap = PenLineCap.Square,
            EndLineCap = PenLineCap.Square,
        };
        group.Children.Add(new GeometryDrawing(
            null,
            crimsonPen,
            Geometry.Parse("M 8,16 L 8,8 L 16,8 M 48,8 L 56,8 L 56,16")));

        // 3. Shackle arch above the vault shield
        var shacklePen = new Pen(new SolidColorBrush(Color.FromRgb(0x6E, 0xE7, 0xB7)), 4.4)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        group.Children.Add(new GeometryDrawing(
            null,
            shacklePen,
            Geometry.Parse("M 23,27 L 23,19.5 A 9,9 0 0 1 41,19.5 L 41,27")));

        // 4. Emerald armored vault shield body
        var shieldBrush = new LinearGradientBrush(
            Color.FromRgb(0x34, 0xD3, 0x99),
            Color.FromRgb(0x05, 0x96, 0x69),
            new Point(0, 0),
            new Point(1, 1));
        var shieldPen = new Pen(new SolidColorBrush(Color.FromRgb(0xA7, 0xF3, 0xD0)), 1.3)
        {
            LineJoin = PenLineJoin.Round,
        };
        group.Children.Add(new GeometryDrawing(
            shieldBrush,
            shieldPen,
            Geometry.Parse("M 15,25 L 49,25 A 3,3 0 0 1 52,28 L 52,39 C 52,47.5 43.5,53.5 32,56.5 C 20.5,53.5 12,47.5 12,39 L 12,28 A 3,3 0 0 1 15,25 Z")));

        // 5. Deep obsidian cipher keyhole + precision key-bit notch
        var keyholeBrush = new SolidColorBrush(Color.FromRgb(0x07, 0x12, 0x0E));
        group.Children.Add(new GeometryDrawing(
            keyholeBrush,
            null,
            Geometry.Parse("M 32,32 A 4.6,4.6 0 1 1 31.99,32 Z")));
        group.Children.Add(new GeometryDrawing(
            keyholeBrush,
            null,
            Geometry.Parse("M 29.6,39.2 L 34.4,39.2 L 35.6,48.5 L 28.4,48.5 Z")));

        // 6. Specular white core dot inside keyhole
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(Color.FromRgb(0xEC, 0xFD, 0xF5)),
            null,
            new EllipseGeometry(new Point(32, 36.6), 1.6, 1.6)));

        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }
}
