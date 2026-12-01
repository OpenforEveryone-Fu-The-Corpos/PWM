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

public partial class AppearanceWindow : Window
{
    /// <summary>All grid columns the user can show or hide (TITLE is always visible).</summary>
    public static readonly string[] Columns = { "USERNAME", "PASSWORD", "URL", "CATEGORY", "VAULT", "MODIFIED", "EXPIRES", "STATUS" };

    private readonly AppearanceSettings _original;
    private AppearanceSettings _work;
    private bool _loading;
    private readonly Dictionary<string, (Border Swatch, TextBox Hex)> _colorRows = new();

    public sealed class TemplateItem
    {
        public required ThemeTemplate Template { get; init; }
        public string Name => Template.Name;
        public string Kind => (Template.IsDark ? "Dark" : "Light") + (Template.BuiltIn ? "" : " · custom");
        public Brush Bg => B(Template.Colors.Bg0);
        public Brush Side => B(Template.Colors.Bg1);
        public Brush LineBrush => B(Template.Colors.LineStrong);
        public Brush AccentBrush => B(Template.Colors.Accent);
        public Brush TextBrush => B(Template.Colors.Text);
        private static Brush B(string hex) => new SolidColorBrush(ThemeService.Parse(hex, Colors.Gray));
        public override string ToString() => Name;
    }

    public AppearanceWindow()
    {
        InitializeComponent();
        _original = ThemeService.Current.Clone();
        _work = ThemeService.Current.Clone();

        var fonts = Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(n => n).ToList();
        UiFontCombo.ItemsSource = fonts;
        var monoHints = new[] { "mono", "consolas", "courier", "code", "fixed", "lucida console" };
        var mono = fonts.Where(f => monoHints.Any(h => f.Contains(h, StringComparison.OrdinalIgnoreCase))).ToList();
        if (!mono.Contains("Cascadia Mono, Consolas")) mono.Insert(0, "Cascadia Mono, Consolas");
        MonoFontCombo.ItemsSource = mono.Count > 1 ? mono : fonts;

        BuildColorRows();
        foreach (var col in Columns)
        {
            var cb = new CheckBox { Content = char.ToUpper(col[0]) + col[1..].ToLower(), Tag = col, Margin = new Thickness(0, 6, 22, 6) };
            cb.Click += OnChanged;
            ColumnChecks.Children.Add(cb);
        }
        LoadTemplates(_work.TemplateName);
        LoadControls();
    }

    // ---------------- templates ----------------

    private void LoadTemplates(string? select)
    {
        var items = ThemeService.BuiltInTemplates.Concat(ThemeService.CustomTemplates())
            .Select(t => new TemplateItem { Template = t }).ToList();
        _loading = true;
        TemplateList.ItemsSource = items;
        TemplateList.SelectedItem = items.FirstOrDefault(i => i.Name == select);
        _loading = false;
        UpdateDeleteButton();
    }

    private void UpdateDeleteButton() =>
        DeleteTemplateBtn.IsEnabled = TemplateList.SelectedItem is TemplateItem { Template.BuiltIn: false };

    private void OnTemplateSelected(object sender, SelectionChangedEventArgs e)
    {
        UpdateDeleteButton();
        if (_loading || TemplateList.SelectedItem is not TemplateItem item) return;
        if (!item.Template.BuiltIn && ThemeService.LoadCustomTemplate(item.Name) is { } full)
        {
            _work = full; // custom templates carry the full look (fonts, density, …)
        }
        else
        {
            _work.Colors = item.Template.Colors.Clone();
        }
        _work.TemplateName = item.Name;
        LoadControls();
        Preview();
    }

    private void OnSaveTemplate(object sender, RoutedEventArgs e)
    {
        var name = InputDialog.Ask(this, "Save as template", "Template name:", _work.TemplateName.EndsWith("(custom)") ? _work.TemplateName : _work.TemplateName + " (custom)");
        if (string.IsNullOrWhiteSpace(name)) return;
        if (ThemeService.BuiltInTemplates.Any(t => t.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            Msg.Show(this, "That name belongs to a built-in template. Please choose another name.", "Appearance");
            return;
        }
        ThemeService.SaveCustomTemplate(name, _work);
        _work.TemplateName = name.Trim();
        LoadTemplates(_work.TemplateName);
    }

    private void OnDeleteTemplate(object sender, RoutedEventArgs e)
    {
        if (TemplateList.SelectedItem is not TemplateItem { Template.BuiltIn: false } item) return;
        if (Msg.Show(this, $"Delete the template '{item.Name}'?", "Appearance", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        ThemeService.DeleteCustomTemplate(item.Name);
        LoadTemplates(null);
    }

    private void OnImport(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PWM theme (*.json)|*.json", Title = "Import theme" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var imported = ThemeService.Import(dlg.FileName);
            var name = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            if (ThemeService.BuiltInTemplates.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) name += " (imported)";
            ThemeService.SaveCustomTemplate(name, imported);
            _work = imported;
            _work.TemplateName = name;
            LoadTemplates(name);
            LoadControls();
            Preview();
        }
        catch (Exception ex) { Msg.Show(this, "This file could not be imported: " + ex.Message, "Appearance", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PWM theme (*.json)|*.json", FileName = _work.TemplateName + ".json", Title = "Export theme" };
        if (dlg.ShowDialog(this) != true) return;
        ThemeService.Export(dlg.FileName, _work);
    }

    // ---------------- colours ----------------

    private void BuildColorRows()
    {
        foreach (var (key, label) in ThemeColors.Tokens)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var swatchBtn = new Button { Width = 44, Height = 26, Padding = new Thickness(0), Margin = new Thickness(0, 0, 12, 0), ToolTip = "Pick colour" };
            var swatch = new Border { Width = 40, Height = 22, BorderThickness = new Thickness(1) };
            swatch.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
            swatchBtn.Content = swatch;
            var hex = new TextBox { Width = 110, HorizontalContentAlignment = HorizontalAlignment.Center, FontFamily = (FontFamily)FindResource("Mono") };
            DockPanel.SetDock(swatchBtn, Dock.Left);
            DockPanel.SetDock(hex, Dock.Right);
            row.Children.Add(swatchBtn);
            row.Children.Add(hex);
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            ColorRows.Items.Add(row);
            _colorRows[key] = (swatch, hex);

            var k = key;
            hex.TextChanged += (_, _) =>
            {
                if (_loading) return;
                var t = hex.Text.Trim();
                if (!t.StartsWith('#')) t = "#" + t;
                if (t.Length is 7 or 9 && ThemeService.Parse(t, Colors.Transparent) is var c && c != Colors.Transparent)
                {
                    _work.Colors.Set(k, t.ToUpperInvariant());
                    swatch.Background = new SolidColorBrush(c);
                    MarkCustom();
                    Preview();
                }
            };
            swatchBtn.Click += (_, _) =>
            {
                var before = _work.Colors.Get(k);
                var picker = new ColorPickerWindow(this, label, ThemeService.Parse(before, Colors.Gray));
                picker.Preview += c => { _work.Colors.Set(k, ThemeService.ToHex(c)); ThemeService.Apply(_work); };
                if (picker.ShowDialog() == true) _work.Colors.Set(k, ThemeService.ToHex(picker.Result));
                else _work.Colors.Set(k, before);
                MarkCustom();
                LoadControls();
                Preview();
            };
        }
    }

    private void MarkCustom()
    {
        if (TemplateList.SelectedItem is TemplateItem { Template.BuiltIn: true } item &&
            !SameColors(item.Template.Colors, _work.Colors))
        {
            _loading = true;
            TemplateList.SelectedItem = null;
            _loading = false;
            _work.TemplateName = item.Name + " (custom)";
        }
    }

    private static bool SameColors(ThemeColors a, ThemeColors b) =>
        ThemeColors.Tokens.All(t => string.Equals(a.Get(t.Key), b.Get(t.Key), StringComparison.OrdinalIgnoreCase));

    // ---------------- controls <-> settings ----------------

    private void LoadControls()
    {
        _loading = true;
        foreach (var (key, (swatch, hex)) in _colorRows)
        {
            var v = _work.Colors.Get(key);
            hex.Text = v;
            swatch.Background = new SolidColorBrush(ThemeService.Parse(v, Colors.Gray));
        }
        UiFontCombo.SelectedItem = (UiFontCombo.ItemsSource as List<string>)?.FirstOrDefault(f => f == _work.UiFont) ?? "Segoe UI";
        var monoList = (List<string>)MonoFontCombo.ItemsSource;
        if (!monoList.Contains(_work.MonoFont)) monoList.Insert(0, _work.MonoFont);
        MonoFontCombo.Items.Refresh();
        MonoFontCombo.SelectedItem = _work.MonoFont;
        FontSizeSlider.Value = _work.UiFontSize;
        RadiusSlider.Value = _work.CornerRadius;
        ScaleSlider.Value = _work.UiScale * 100;
        SidebarSlider.Value = _work.SidebarWidth;
        StripeCheck.IsChecked = _work.AccentStripe;
        StatusBarCheck.IsChecked = _work.ShowStatusBar;
        CountsCheck.IsChecked = _work.ShowCategoryCounts;
        RowHeightSlider.Value = _work.GridRowHeight;
        GridLinesCombo.SelectedIndex = (int)_work.GridLines;
        DateBox.Text = _work.DateFormat;
        MaskBox.Text = _work.MaskCharacters;
        AltRowsCheck.IsChecked = _work.AlternatingRows;
        BoldTitlesCheck.IsChecked = _work.BoldTitles;
        foreach (CheckBox cb in ColumnChecks.Children) cb.IsChecked = !_work.HiddenColumns.Contains((string)cb.Tag);
        UpdateDatePreview();
        _loading = false;
    }

    private void ReadControls()
    {
        _work.UiFont = UiFontCombo.SelectedItem as string ?? "Segoe UI";
        _work.MonoFont = MonoFontCombo.SelectedItem as string ?? "Consolas";
        _work.UiFontSize = FontSizeSlider.Value;
        _work.CornerRadius = RadiusSlider.Value;
        _work.UiScale = ScaleSlider.Value / 100.0;
        _work.SidebarWidth = SidebarSlider.Value;
        _work.AccentStripe = StripeCheck.IsChecked == true;
        _work.ShowStatusBar = StatusBarCheck.IsChecked == true;
        _work.ShowCategoryCounts = CountsCheck.IsChecked == true;
        _work.GridRowHeight = RowHeightSlider.Value;
        _work.GridLines = (GridLinesMode)Math.Max(0, GridLinesCombo.SelectedIndex);
        _work.DateFormat = IsValidDateFormat(DateBox.Text) ? DateBox.Text : _work.DateFormat;
        _work.MaskCharacters = MaskBox.Text;
        _work.AlternatingRows = AltRowsCheck.IsChecked == true;
        _work.BoldTitles = BoldTitlesCheck.IsChecked == true;
        _work.HiddenColumns = ColumnChecks.Children.OfType<CheckBox>().Where(c => c.IsChecked != true).Select(c => (string)c.Tag).ToList();
    }

    private static bool IsValidDateFormat(string f)
    {
        if (string.IsNullOrWhiteSpace(f)) return false;
        try { _ = DateTime.Now.ToString(f); return true; } catch (FormatException) { return false; }
    }

    private void UpdateDatePreview() =>
        DatePreview.Text = IsValidDateFormat(DateBox.Text) ? DateTime.Now.ToString(DateBox.Text) : "invalid format";

    private void OnDatePreset(object sender, SelectionChangedEventArgs e)
    {
        if (DateCombo.SelectedItem is ComboBoxItem { Content: string f }) DateBox.Text = f;
    }

    private void OnChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || !IsLoaded) return;
        UpdateDatePreview();
        ReadControls();
        Preview();
    }

    private void Preview() => ThemeService.Apply(_work);

    // ---------------- footer ----------------

    private void OnReset(object sender, RoutedEventArgs e)
    {
        _work = new AppearanceSettings();
        LoadTemplates(_work.TemplateName);
        LoadControls();
        Preview();
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private void OnSave(object sender, RoutedEventArgs e)
    {
        ReadControls();
        ThemeService.Apply(_work);
        ThemeService.Save();
        _saved = true;
        Close();
    }

    private bool _saved;

    protected override void OnClosed(EventArgs e)
    {
        if (!_saved) ThemeService.Apply(_original); // cancel → revert the live preview
        base.OnClosed(e);
    }
}
