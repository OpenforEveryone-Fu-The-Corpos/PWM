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
using System.Windows.Data;
using Pwm.App.Services;
using Pwm.Core;
using Pwm.Core.Model;
using Pwm.Core.Storage;

namespace Pwm.App.Views;

/// <summary>Base for simple list windows: a DataGrid plus a button row.</summary>
public abstract class ListWindow : Window
{
    protected readonly DataGrid List = new() { IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single, ClipboardCopyMode = DataGridClipboardCopyMode.None };
    protected readonly StackPanel Buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    protected readonly TextBlock Info = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) };

    protected ListWindow(string title, double width = 720, double height = 480)
    {
        var res = Application.Current.Resources;
        Title = title;
        Width = width;
        Height = height;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Style = (Style)res["BaseWindow"];
        Info.Style = (Style)res["Hint"];

        var root = new DockPanel();
        var stripe = new Border { Background = (System.Windows.Media.Brush)res["Accent"] };
        stripe.SetResourceReference(FrameworkElement.HeightProperty, "StripeHeight");
        DockPanel.SetDock(stripe, Dock.Top);
        root.Children.Add(stripe);
        var footer = new Border
        {
            Background = (System.Windows.Media.Brush)res["Bg0"],
            BorderBrush = (System.Windows.Media.Brush)res["Line"],
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 10, 20, 10),
            Child = Buttons,
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var dock = new DockPanel { Margin = new Thickness(20, 18, 20, 16) };
        var heading = new TextBlock { Text = title, Style = (Style)res["H1"], FontSize = 19 };
        DockPanel.SetDock(heading, Dock.Top);
        DockPanel.SetDock(Info, Dock.Top);
        dock.Children.Add(heading);
        dock.Children.Add(Info);
        dock.Children.Add(List);
        root.Children.Add(dock);
        Content = root;
        AddButton(LocalizationService.T("Common.Close"), (_, _) => Close()).IsCancel = true;
    }

    protected Button AddButton(string text, RoutedEventHandler click, bool primary = false)
    {
        var b = new Button { Content = text, MinWidth = 90 };
        if (primary) b.Style = (Style)Application.Current.Resources["PrimaryButton"];
        b.Click += click;
        Buttons.Children.Add(b);
        return b;
    }

    protected void Column(string header, string path, string? format = null, double width = double.NaN)
    {
        var binding = new Binding(path) { StringFormat = format };
        List.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = binding,
            Width = double.IsNaN(width) ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width),
        });
    }
}

public sealed class AuditWindow : ListWindow
{
    public AuditWindow(VaultSession s) : base(LocalizationService.F("Audit.Title", s.Info.Name), 820)
    {
        Info.Text = LocalizationService.T("Audit.Info");
        Column("Time", "Time", "yyyy-MM-dd HH:mm:ss", 160);
        Column("Event", "Type", null, 170);
        Column("Details", "Message");
        List.ItemsSource = s.Data.Audit.OrderByDescending(a => a.Time).Select(a => new { Time = a.Time.LocalDateTime, a.Type, a.Message }).ToList();
    }
}

public sealed class BackupWindow : ListWindow
{
    private readonly VaultSession _s;

    public BackupWindow(VaultSession s) : base(LocalizationService.F("Backup.Title", s.Info.Name), 660)
    {
        _s = s;
        Info.Text = "Backups are AES-256-GCM encrypted copies of the vault file, re-keyed automatically on password rotation. " +
                    $"Folder: {App.Manager.Workspace.BackupFolder}";
        Column("Created", "Created", "yyyy-MM-dd HH:mm:ss", 200);
        Column("Size", "Size");
        AddButton(LocalizationService.T("Backup.Restore"), OnRestore);
        AddButton(LocalizationService.T("Backup.CreateNow"), OnCreate, primary: true);
        Reload();
    }

    private void Reload() =>
        List.ItemsSource = App.Manager.Backups.List(_s.Info.Id)
            .Select(b => new { Created = b.CreatedAt.LocalDateTime, Size = $"{b.SizeBytes / 1024.0:0.0} KB", Backup = b }).ToList();

    private void OnCreate(object sender, RoutedEventArgs e)
    {
        App.Manager.Save(_s);
        App.Manager.Backups.CreateBackup(_s.Info.Id, App.Manager.Workspace.PathOf(_s.Info), force: true);
        _s.Data.Audit.Add(new AuditEvent { Type = AuditType.BackupCreated, Message = "Manual backup created." });
        _s.IsDirty = true;
        Reload();
    }

    private void OnRestore(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem == null) return;
        var backup = (BackupInfo)List.SelectedItem.GetType().GetProperty("Backup")!.GetValue(List.SelectedItem)!;
        if (Msg.Show(this,
                $"Restore the backup from {backup.CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm}?\n\nThe current state is backed up first.",
                LocalizationService.T("Backup.Restore"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        var info = _s.Info;
        App.Manager.Save(_s);
        App.Manager.Lock(_s, save: false);
        App.Manager.Backups.Restore(info.Id, App.Manager.Workspace.PathOf(info), backup);
        Close();
        App.LockNow();
    }
}

/// <summary>Shows which entries are decoys (only after re-authentication) and lets the user add randomized or custom decoys.</summary>
public sealed class DecoyWindow : ListWindow
{
    private readonly VaultSession _s;

    public DecoyWindow(VaultSession s) : base(LocalizationService.F("Decoy.Title", s.Info.Name), 700, 420)
    {
        _s = s;
        Info.Text = "Decoy entries look indistinguishable from real entries. Touching, copying, moving, editing or deleting one " +
                    "locks all vaults immediately, records HoneypotTriggered in the encrypted audit log, and raises an alert.";
        Column(LocalizationService.T("Col.Title"), "Title");
        Column(LocalizationService.T("Col.Username"), "Username");
        Column(LocalizationService.T("Col.Url"), "Url");
        AddButton(LocalizationService.T("Decoy.Remove"), OnRemove);
        AddButton(LocalizationService.T("Decoy.AddCustom"), OnAddCustom);
        AddButton(LocalizationService.T("Decoy.AddRandom"), OnAddRandom, primary: true);
        Reload();
    }

    private void Reload() => List.ItemsSource = _s.Data.Entries.Where(e => e.IsHoneypot).ToList();

    private void OnAddRandom(object sender, RoutedEventArgs e)
    {
        App.Manager.AddHoneypot(_s);
        Reload();
    }

    private void OnAddCustom(object sender, RoutedEventArgs e)
    {
        var res = CustomDecoyDialog.Ask(this);
        if (res == null) return;
        App.Manager.AddCustomHoneypot(_s, res.Value.Title, res.Value.Username, res.Value.Url);
        Reload();
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is not Entry decoy) return;
        _s.Data.Entries.Remove(decoy);
        decoy.Wipe();
        _s.IsDirty = true;
        Reload();
    }
}
