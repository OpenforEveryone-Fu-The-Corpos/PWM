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
using Microsoft.Win32;
using Pwm.App.Services;

namespace Pwm.App.Views;

/// <summary>Compact globe + active native language button that opens <see cref="LanguagePickerWindow"/>.</summary>
public sealed class LanguageBadgeButton : Button
{
    private readonly TextBlock _label = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };

    public LanguageBadgeButton()
    {
        Style = (Style)Application.Current.Resources["GhostButton"];
        Padding = new Thickness(9, 4, 9, 4);
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock
        {
            Text = "\uE774",
            FontFamily = (FontFamily)Application.Current.Resources["Icons"],
            FontSize = 13,
            Margin = new Thickness(0, 1, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(_label);
        Content = panel;

        UpdateText();
        Click += (_, _) =>
        {
            var owner = Window.GetWindow(this);
            new LanguagePickerWindow { Owner = owner }.ShowDialog();
        };

        LocalizationService.Changed += UpdateText;
        Unloaded += (_, _) => LocalizationService.Changed -= UpdateText;
    }

    private void UpdateText() => _label.Text = LocalizationService.CurrentLanguage.NativeName;
}

/// <summary>Searchable 46-language selector with custom JSON pack export and import.</summary>
public sealed class LanguagePickerWindow : Window
{
    private readonly TextBox _search = new() { Padding = new Thickness(10, 7, 10, 7) };
    private readonly ListBox _list = new() { BorderThickness = new Thickness(1), Margin = new Thickness(0, 10, 0, 0) };

    public LanguagePickerWindow()
    {
        var res = Application.Current.Resources;
        Title = LocalizationService.T("Common.Language");
        Width = 480;
        Height = 540;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Style = (Style)res["BaseWindow"];

        _list.SetResourceReference(BackgroundProperty, "Bg0");
        _list.SetResourceReference(BorderBrushProperty, "Line");
        _list.DisplayMemberPath = nameof(LanguageMeta.DisplayLabel);

        var root = new DockPanel();
        var stripe = new Border { Background = (Brush)res["Accent"] };
        stripe.SetResourceReference(HeightProperty, "StripeHeight");
        DockPanel.SetDock(stripe, Dock.Top);
        root.Children.Add(stripe);

        var footer = new Border
        {
            Background = (Brush)res["Bg0"],
            BorderBrush = (Brush)res["Line"],
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 10, 20, 10),
        };
        var footerDock = new DockPanel();
        var packBtns = new StackPanel { Orientation = Orientation.Horizontal };
        var exportBtn = new Button { Content = LocalizationService.T("Common.ExportLanguage"), Padding = new Thickness(10, 5, 10, 5), FontSize = 11.5 };
        exportBtn.Click += OnExport;
        var importBtn = new Button { Content = LocalizationService.T("Common.ImportLanguage"), Padding = new Thickness(10, 5, 10, 5), FontSize = 11.5 };
        importBtn.Click += OnImport;
        packBtns.Children.Add(exportBtn);
        packBtns.Children.Add(importBtn);
        DockPanel.SetDock(packBtns, Dock.Left);
        footerDock.Children.Add(packBtns);

        var closeBtn = new Button
        {
            Content = LocalizationService.T("Common.Close"),
            IsCancel = true,
            IsDefault = true,
            MinWidth = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = (Style)res["PrimaryButton"],
        };
        closeBtn.Click += (_, _) => Close();
        footerDock.Children.Add(closeBtn);
        footer.Child = footerDock;
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var body = new DockPanel { Margin = new Thickness(22, 18, 22, 16) };
        var header = new TextBlock
        {
            Text = LocalizationService.T("Common.Language") + $" ({LocalizationService.AllLanguages.Count})",
            Style = (Style)res["H1"],
            FontSize = 18,
            Margin = new Thickness(0, 0, 0, 10),
        };
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);

        var searchHint = new TextBlock
        {
            Text = LocalizationService.T("Common.SearchLanguage"),
            Style = (Style)res["Hint"],
            Margin = new Thickness(0, 0, 0, 4),
        };
        DockPanel.SetDock(searchHint, Dock.Top);
        body.Children.Add(searchHint);

        _search.TextChanged += (_, _) => RefreshList();
        DockPanel.SetDock(_search, Dock.Top);
        body.Children.Add(_search);

        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is LanguageMeta selected &&
                !selected.Code.Equals(LocalizationService.CurrentCode, StringComparison.OrdinalIgnoreCase))
            {
                LocalizationService.Apply(selected.Code, persist: true);
                Title = LocalizationService.T("Common.Language");
                header.Text = LocalizationService.T("Common.Language") + $" ({LocalizationService.AllLanguages.Count})";
                searchHint.Text = LocalizationService.T("Common.SearchLanguage");
                exportBtn.Content = LocalizationService.T("Common.ExportLanguage");
                importBtn.Content = LocalizationService.T("Common.ImportLanguage");
                closeBtn.Content = LocalizationService.T("Common.Close");
            }
        };
        _list.MouseDoubleClick += (_, _) => { if (_list.SelectedItem != null) Close(); };
        body.Children.Add(_list);

        root.Children.Add(body);
        Content = root;

        RefreshList();
        Loaded += (_, _) => _search.Focus();
    }

    private void RefreshList()
    {
        var q = _search.Text.Trim();
        var items = LocalizationService.AllLanguages
            .Where(l => q.Length == 0 ||
                        l.NativeName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        l.EnglishName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        l.Code.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
        _list.ItemsSource = items;
        _list.SelectedItem = items.FirstOrDefault(l => l.Code.Equals(LocalizationService.CurrentCode, StringComparison.OrdinalIgnoreCase));
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PWM Language Pack (*.json)|*.json",
            FileName = $"pwm-lang-{LocalizationService.CurrentCode}.json",
        };
        if (dlg.ShowDialog(this) != true) return;
        LocalizationService.ExportCurrentPack(dlg.FileName);
    }

    private void OnImport(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PWM Language Pack (*.json)|*.json" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            LocalizationService.ImportPack(dlg.FileName);
            RefreshList();
        }
        catch (Exception ex)
        {
            Msg.Show(this, ex.Message, "PWM", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
