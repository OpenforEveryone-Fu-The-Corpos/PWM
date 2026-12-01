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
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Pwm.App.Services;

namespace Pwm.App.Views;

/// <summary>
/// Studio DLLusion / .keng attribution card matching SaveThePlan's settings footer:
/// 100% offline copy buttons for Official Website, YouTube, and GitHub plus embedded license viewer.
/// </summary>
public sealed class CreditsCard : Border
{
    public const string StudioWebsiteUrl = "https://www.dllusion.com";
    public const string StudioYouTubeUrl = "https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg";
    public const string StudioGitHubUrl = "https://github.com/OpenforEveryone-Fu-The-Corpos/PWM";

    private readonly Button _webBtn;
    private readonly Button _ytBtn;
    private readonly Button _ghBtn;
    private readonly Button _licBtn;
    private readonly TextBlock _pledgeText;
    private readonly DispatcherTimer _resetTimer = new() { Interval = TimeSpan.FromMilliseconds(1800) };
    private string? _copiedKind;

    public CreditsCard()
    {
        SetResourceReference(BackgroundProperty, "Bg2");
        SetResourceReference(BorderBrushProperty, "Line");
        BorderThickness = new Thickness(1);
        SetResourceReference(CornerRadiusProperty, "Radius");
        Padding = new Thickness(14, 11, 14, 11);

        _resetTimer.Tick += (_, _) =>
        {
            _resetTimer.Stop();
            _copiedKind = null;
            RefreshLabels();
        };

        var stack = new StackPanel();

        // Top row: STUDIO DLLusion · .keng crest + offline copy buttons
        var topRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var crest = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x16)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x2C, 0x31, 0x40)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 10, 6),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var crestText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        crestText.Inlines.Add(new Run("STUDIO ")
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x9F, 0xA6, 0xB5)),
        });
        crestText.Inlines.Add(new Run("DLL")
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13.5,
            FontWeight = FontWeights.Black,
            Foreground = Brushes.White,
        });
        crestText.Inlines.Add(new Run("usion")
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13.5,
            FontWeight = FontWeights.Black,
            Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x2A, 0x32)),
        });
        crestText.Inlines.Add(new Run("  ·  .keng")
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xD5, 0xDA, 0xE3)),
        });
        crest.Child = crestText;
        topRow.Children.Add(crest);

        _webBtn = MakeMiniButton(StudioWebsiteUrl, () => CopyUrl("website", StudioWebsiteUrl));
        _ytBtn = MakeMiniButton(StudioYouTubeUrl, () => CopyUrl("youtube", StudioYouTubeUrl));
        _ghBtn = MakeMiniButton(StudioGitHubUrl, () => CopyUrl("github", StudioGitHubUrl));
        _licBtn = MakeMiniButton("PolyForm Noncommercial License 1.0.0", () =>
        {
            var owner = Window.GetWindow(this);
            new LicenseWindow { Owner = owner }.ShowDialog();
        });

        topRow.Children.Add(_webBtn);
        topRow.Children.Add(_ytBtn);
        topRow.Children.Add(_ghBtn);
        topRow.Children.Add(_licBtn);
        stack.Children.Add(topRow);

        _pledgeText = new TextBlock
        {
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
        };
        _pledgeText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        stack.Children.Add(_pledgeText);

        Child = stack;
        RefreshLabels();

        LocalizationService.Changed += RefreshLabels;
        Unloaded += (_, _) =>
        {
            _resetTimer.Stop();
            LocalizationService.Changed -= RefreshLabels;
        };
    }

    private static Button MakeMiniButton(string tooltip, Action onClick)
    {
        var b = new Button
        {
            Padding = new Thickness(9, 3, 9, 3),
            Margin = new Thickness(0, 0, 6, 6),
            FontSize = 11.5,
            ToolTip = tooltip,
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    private void CopyUrl(string kind, string url)
    {
        App.Clipboard.CopyPublicText(url);
        _copiedKind = kind;
        RefreshLabels();
        _resetTimer.Stop();
        _resetTimer.Start();
    }

    private void RefreshLabels()
    {
        _webBtn.Content = _copiedKind == "website" ? LocalizationService.T("Credits.CopiedWebsite") : LocalizationService.T("Credits.CopyWebsite");
        _ytBtn.Content = _copiedKind == "youtube" ? LocalizationService.T("Credits.CopiedYouTube") : LocalizationService.T("Credits.CopyYouTube");
        _ghBtn.Content = _copiedKind == "github" ? LocalizationService.T("Credits.CopiedGitHub") : LocalizationService.T("Credits.CopyGitHub");
        _licBtn.Content = LocalizationService.T("Credits.ViewLicense");

        _pledgeText.Inlines.Clear();
        _pledgeText.Inlines.Add(new Run(LocalizationService.T("Credits.PledgePrefix") + " · www.dllusion.com · PolyForm Noncommercial 1.0.0 · © 2026 "));
        var strong = new Run("DLLusion / .keng") { FontWeight = FontWeights.SemiBold };
        strong.SetResourceReference(TextElement.ForegroundProperty, "TextDim");
        _pledgeText.Inlines.Add(strong);
    }
}
