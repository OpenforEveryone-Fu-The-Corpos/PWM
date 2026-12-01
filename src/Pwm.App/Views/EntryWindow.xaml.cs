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
using Pwm.App.Services;
using Pwm.Core;
using Pwm.Core.Model;

namespace Pwm.App.Views;

public partial class EntryWindow : Window
{
    private readonly VaultSession _session;
    private readonly Entry _entry;
    private readonly bool _isNew;
    private bool _syncing;

    public EntryWindow(VaultSession session, Entry entry, bool isNew)
    {
        InitializeComponent();
        _session = session;
        _entry = entry;
        _isNew = isNew;
        Title = isNew ? LocalizationService.T("Entry.NewTitle") : LocalizationService.F("Entry.EditTitle", entry.Title);
        HeaderText.Text = isNew ? LocalizationService.T("Entry.NewTitle") : entry.Title;

        TitleBox.Text = entry.Title;
        UserBox.Text = entry.Username;
        var pw = entry.Password;
        PwBox.Password = pw;
        UrlBox.Text = entry.Url;
        NotesBox.Text = entry.Notes;
        ExpiryCheck.IsChecked = entry.ExpiryEnabled;
        RotationBox.Text = entry.RotationDays.ToString();

        var cats = new List<CategoryOption> { new(null, "(none)") };
        void Add(Guid? parent, string prefix)
        {
            foreach (var c in session.Data.Categories.Where(c => c.ParentId == parent).OrderBy(c => c.SortOrder).ThenBy(c => c.Name))
            {
                cats.Add(new(c.Id, prefix + c.Name));
                Add(c.Id, prefix + c.Name + " › ");
            }
        }
        Add(null, "");
        CategoryCombo.ItemsSource = cats;
        CategoryCombo.SelectedIndex = Math.Max(0, cats.FindIndex(c => c.Id == entry.CategoryId));

        HistoryInfo.Text = entry.PasswordHistory.Count > 0
            ? $"{entry.PasswordHistory.Count} history · {entry.CreatedAt.LocalDateTime:yyyy-MM-dd}"
            : isNew ? "" : $"{entry.CreatedAt.LocalDateTime:yyyy-MM-dd}";
        Meter.Update(pw);
        UpdateExpiryInfo();
        Loaded += (_, _) => TitleBox.Focus();
        Closed += (_, _) =>
        {
            PwBox.Clear();
            PwText.Clear();
            NotesBox.Clear();
        };
    }

    private sealed record CategoryOption(Guid? Id, string Label)
    {
        public override string ToString() => Label;
    }

    private string CurrentPassword => RevealToggle.IsChecked == true ? PwText.Text : PwBox.Password;

    private void OnPwChanged(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        Meter.Update(PwBox.Password);
        UpdateExpiryInfo();
    }

    private void OnPwTextChanged(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        Meter.Update(PwText.Text);
        UpdateExpiryInfo();
    }

    private void OnReveal(object sender, RoutedEventArgs e)
    {
        if (!_isNew && !App.Manager.TryAccess(_session, _entry, EntryAccess.RevealPassword))
        {
            RevealToggle.IsChecked = false;
            return;
        }
        _syncing = true;
        PwText.Text = PwBox.Password;
        _syncing = false;
        PwBox.Visibility = Visibility.Collapsed;
        PwText.Visibility = Visibility.Visible;
        ((System.Windows.Controls.TextBlock)RevealToggle.Content).Text = "\uED1A";
    }

    private void OnHide(object sender, RoutedEventArgs e)
    {
        _syncing = true;
        PwBox.Password = PwText.Text;
        PwText.Text = "";
        _syncing = false;
        PwText.Visibility = Visibility.Collapsed;
        PwBox.Visibility = Visibility.Visible;
        ((System.Windows.Controls.TextBlock)RevealToggle.Content).Text = "\uE7B3";
    }

    private void SetPassword(string pw)
    {
        if (RevealToggle.IsChecked == true) PwText.Text = pw;
        else PwBox.Password = pw;
    }

    private void OnGenerate(object sender, RoutedEventArgs e)
    {
        var g = new GeneratorWindow(pickMode: true) { Owner = this };
        if (g.ShowDialog() == true && g.Result != null) SetPassword(g.Result);
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (!_isNew && !App.Manager.TryAccess(_session, _entry, EntryAccess.CopyPassword)) return;
        if (CurrentPassword.Length > 0) App.Clipboard.CopySecret(CurrentPassword);
    }

    private void OnExpiryChanged(object sender, RoutedEventArgs e) => UpdateExpiryInfo();

    private void OnRecommended(object sender, RoutedEventArgs e)
    {
        if (Meter.Result is { } r) RotationBox.Text = r.RecommendedRotationDays.ToString();
        ExpiryCheck.IsChecked = true;
    }

    private void UpdateExpiryInfo()
    {
        if (ExpiryInfo == null || RotationBox == null) return;
        RotationBox.IsEnabled = ExpiryCheck.IsChecked == true;
        if (ExpiryCheck.IsChecked != true) { ExpiryInfo.Text = LocalizationService.T("Entry.NeverExpires"); return; }
        if (!int.TryParse(RotationBox.Text, out var days) || days < 1) { ExpiryInfo.Text = ""; return; }
        var changedAt = !_isNew && CurrentPassword == _entry.Password ? _entry.PasswordChangedAt : DateTimeOffset.Now;
        var rec = Meter.Result?.RecommendedRotationDays;
        ExpiryInfo.Text = $"{changedAt.AddDays(days).LocalDateTime:yyyy-MM-dd}" + (rec != null ? $"  ·  rec: {rec}d" : "");
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleBox.Text)) { Msg.Show(this, "Please enter a title.", "PWM"); return; }
        if (!int.TryParse(RotationBox.Text, out var days) || days < 1 || days > 3650)
        {
            Msg.Show(this, "Rotation must be between 1 and 3650 days.", "PWM");
            return;
        }
        var now = DateTimeOffset.Now;
        _entry.Title = TitleBox.Text.Trim();
        _entry.Username = UserBox.Text.Trim();
        _entry.Url = UrlBox.Text.Trim();
        _entry.Notes = NotesBox.Text;
        _entry.CategoryId = CategoryCombo.SelectedValue as Guid?;
        _entry.ExpiryEnabled = ExpiryCheck.IsChecked == true;
        _entry.RotationDays = days;
        if (_isNew) { _entry.Password = CurrentPassword; _entry.PasswordChangedAt = now; _entry.CreatedAt = now; }
        else _entry.ChangePassword(CurrentPassword, now);
        _entry.ModifiedAt = now;
        DialogResult = true;
    }
}
