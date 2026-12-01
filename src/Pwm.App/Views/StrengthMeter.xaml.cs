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
using Pwm.Core.Passwords;

namespace Pwm.App.Views;

public partial class StrengthMeter : UserControl
{
    public StrengthMeter() => InitializeComponent();

    public StrengthResult? Result { get; private set; }

    private static readonly Color[] LevelColors =
    {
        Color.FromRgb(0xFF, 0x6B, 0x6B), // very weak
        Color.FromRgb(0xFF, 0x8F, 0x4D), // weak
        Color.FromRgb(0xFF, 0xC8, 0x47), // fair
        Color.FromRgb(0x8B, 0xD8, 0x6B), // strong
        Color.FromRgb(0x34, 0xD3, 0x99), // very strong
    };

    public void Update(string? password)
    {
        var r = PasswordStrength.Evaluate(password);
        Result = r;
        bool empty = string.IsNullOrEmpty(password);
        int level = (int)r.Level;
        var brush = new SolidColorBrush(LevelColors[level]);
        var idle = (Brush)FindResource("Bg4");
        for (int i = 0; i < Segments.Children.Count; i++)
            ((Border)Segments.Children[i]).Background = !empty && i <= level ? brush : idle;
        Bar.Value = r.Percent;

        LevelText.Text = empty ? "" : r.Label;
        LevelText.Foreground = brush;
        BitsText.Text = empty ? "" : $"~{r.EntropyBits:0} bits · rotate every {r.RecommendedRotationDays} days";
        WarningsText.Text = empty ? "" : string.Join("  ·  ", r.Warnings);
        WarningsText.Visibility = string.IsNullOrEmpty(WarningsText.Text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
