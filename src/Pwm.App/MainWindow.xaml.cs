// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Collections.ObjectModel;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Pwm.App.Services;
using Pwm.App.ViewModels;
using Pwm.App.Views;
using Pwm.Core;
using Pwm.Core.Model;
using Pwm.Core.Passwords;
using Pwm.Core.Storage;

namespace Pwm.App;

public partial class MainWindow : Window
{
    private const string EntryDragFormat = "pwm-entries";
    private const string CategoryDragFormat = "pwm-category";

    private static readonly (string Key, string LocKey)[] ColumnDefs =
    {
        ("TITLE", "Col.Title"),
        ("USERNAME", "Col.Username"),
        ("PASSWORD", "Col.Password"),
        ("URL", "Col.Url"),
        ("CATEGORY", "Col.Category"),
        ("VAULT", "Col.Vault"),
        ("MODIFIED", "Col.Modified"),
        ("EXPIRES", "Col.Expires"),
        ("STATUS", "Col.Status"),
    };

    private readonly ObservableCollection<TreeNode> _tree = new();
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _clipTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _clipRemaining;
    private (Guid Vault, Guid? Category)? _selection;
    private Point _dragStart;
    private bool _dragArmed;

    private static VaultManager M => App.Manager;
    private static WorkspaceSettings S => M.Workspace.Settings;

    public MainWindow()
    {
        InitializeComponent();
        Tree.ItemsSource = _tree;

        for (int i = 0; i < Grid.Columns.Count && i < ColumnDefs.Length; i++)
            Grid.Columns[i].SetValue(FrameworkElement.TagProperty, ColumnDefs[i].Key);

        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
        _clipTimer.Tick += (_, _) =>
        {
            _clipRemaining--;
            ClipboardText.Text = _clipRemaining > 0 ? LocalizationService.F("Status.ClipboardCountdown", _clipRemaining) : "";
            if (_clipRemaining <= 0) { _clipTimer.Stop(); ClipboardIcon.Visibility = Visibility.Collapsed; }
        };
        App.Clipboard.Copied += OnClipboardCopied;
        Closed += (_, _) => { App.Clipboard.Copied -= OnClipboardCopied; SaveNow(); };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized && S.LockOnMinimize) App.LockNow();
        };
        Activated += (_, _) => PrivacyVeilOverlay.Visibility = Visibility.Collapsed;
        Deactivated += (_, _) =>
        {
            // Keep visible when an owned PWM dialog is open on top of MainWindow.
            bool ownedDialogOpen = OwnedWindows.OfType<Window>().Any(w => w.IsVisible);
            if (!ownedDialogOpen && S.PrivacyVeilOnUnfocus && M.IsAnyUnlocked)
                PrivacyVeilOverlay.Visibility = Visibility.Visible;
        };
        KeyDown += OnWindowKeyDown;
        Loaded += (_, _) =>
        {
            ApplyColumnHeaders();
            ApplyAppearance();
            RefreshAll();
            ShowExpiryReminder();
            CheckInVaultHoneypotAlerts();
        };
        ThemeService.Changed += OnThemeChanged;
        LocalizationService.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            ThemeService.Changed -= OnThemeChanged;
            LocalizationService.Changed -= OnLanguageChanged;
        };
    }

    private void OnThemeChanged()
    {
        if (!IsLoaded) return;
        ApplyAppearance();
        RefreshAll();
    }

    private void OnLanguageChanged()
    {
        if (!IsLoaded) return;
        ApplyColumnHeaders();
        RefreshAll();
        CheckInVaultHoneypotAlerts();
    }

    private void ApplyColumnHeaders()
    {
        for (int i = 0; i < Grid.Columns.Count && i < ColumnDefs.Length; i++)
            Grid.Columns[i].Header = LocalizationService.T(ColumnDefs[i].LocKey);
    }

    /// <summary>Applies the non-resource parts of the appearance settings (grid lines, columns, layout).</summary>
    public void ApplyAppearance()
    {
        var a = ThemeService.Current;
        Grid.GridLinesVisibility = a.GridLines switch
        {
            GridLinesMode.Horizontal => DataGridGridLinesVisibility.Horizontal,
            GridLinesMode.Vertical => DataGridGridLinesVisibility.Vertical,
            GridLinesMode.None => DataGridGridLinesVisibility.None,
            _ => DataGridGridLinesVisibility.All,
        };
        for (int i = 0; i < Grid.Columns.Count && i < ColumnDefs.Length; i++)
        {
            var canonical = ColumnDefs[i].Key;
            if (canonical != "TITLE")
                Grid.Columns[i].Visibility = a.HiddenColumns.Contains(canonical) ? Visibility.Collapsed : Visibility.Visible;
        }
        SidebarColumn.Width = new GridLength(Math.Clamp(a.SidebarWidth, 180, 480));
        StatusBarBorder.Visibility = a.ShowStatusBar ? Visibility.Visible : Visibility.Collapsed;
        Application.Current.Resources["TitleWeight"] = a.BoldTitles ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private void CheckInVaultHoneypotAlerts()
    {
        foreach (var s in M.OpenVaults)
        {
            if (s.Data.HasUnacknowledgedHoneypotAlert(out var ev) && ev != null)
            {
                HoneypotBannerText.Text = LocalizationService.F("Unlock.HoneypotBanner", ev.Time.LocalDateTime.ToString("yyyy-MM-dd HH:mm"));
                HoneypotBanner.Visibility = Visibility.Visible;
                return;
            }
        }
        HoneypotBanner.Visibility = Visibility.Collapsed;
    }

    private void OnAcknowledgeHoneypot(object sender, RoutedEventArgs e)
    {
        foreach (var s in M.OpenVaults)
        {
            M.AcknowledgeHoneypotAlerts(s);
            Changed(s);
        }
        HoneypotBanner.Visibility = Visibility.Collapsed;
    }

    private void OnAppearance(object sender, RoutedEventArgs e) => new AppearanceWindow { Owner = this }.ShowDialog();

    // ================= Data refresh =================

    public void RefreshAll()
    {
        if (!M.IsAnyUnlocked) return;
        _tree.Clear();
        foreach (var v in S.Vaults) _tree.Add(TreeNode.Build(v, M.SessionFor(v.Id)));
        var target = _selection is { } sel ? FindNode(sel.Vault, sel.Category) : null;
        target ??= _tree.FirstOrDefault(n => !n.IsLocked);
        if (target != null) Dispatcher.BeginInvoke(() => SelectNode(target), DispatcherPriority.Loaded);
        RefreshGrid();
    }

    private TreeNode? FindNode(Guid vault, Guid? category)
    {
        IEnumerable<TreeNode> All(IEnumerable<TreeNode> nodes) => nodes.SelectMany(n => new[] { n }.Concat(All(n.Children)));
        return All(_tree).FirstOrDefault(n => n.Vault.Id == vault && n.Category?.Id == category);
    }

    private void SelectNode(TreeNode node)
    {
        var container = FindContainer(Tree, node);
        if (container != null) container.IsSelected = true;
    }

    private static TreeViewItem? FindContainer(ItemsControl parent, object item)
    {
        if (parent.ItemContainerGenerator.ContainerFromItem(item) is TreeViewItem direct) return direct;
        foreach (var child in parent.Items)
            if (parent.ItemContainerGenerator.ContainerFromItem(child) is TreeViewItem tvi && FindContainer(tvi, item) is { } found)
                return found;
        return null;
    }

    private TreeNode? SelectedNode => Tree.SelectedItem as TreeNode;

    public void RefreshGrid()
    {
        var search = SearchBox.Text.Trim();
        IEnumerable<EntryRow> rows;
        if (search.Length > 0)
        {
            // Do not probe encrypted Notes on honeypots during passive typing so decoys cannot be fingerprinted via search.
            rows = M.OpenVaults.SelectMany(s => s.Data.Entries.Select(e => new EntryRow(s, e, S.ExpiryWarningDays)))
                .Where(r => Contains(r.Entry.Title, search) || Contains(r.Entry.Username, search)
                            || Contains(r.Entry.Url, search) || (!r.Entry.IsHoneypot && Contains(r.Entry.Notes, search)));
        }
        else if (SelectedNode is { Session: { } s } node)
        {
            var entries = node.Category == null
                ? s.Data.Entries
                : s.Data.Entries.Where(e => e.CategoryId is { } c && TreeNode.CategoryIdsBelow(s.Data, node.Category.Id).Contains(c));
            rows = entries.Select(e => new EntryRow(s, e, S.ExpiryWarningDays));
        }
        else if (M.OpenVaults.FirstOrDefault() is { } fallbackSession)
        {
            rows = fallbackSession.Data.Entries.Select(e => new EntryRow(fallbackSession, e, S.ExpiryWarningDays));
        }
        else rows = Enumerable.Empty<EntryRow>();

        rows = FilterCombo.SelectedIndex switch
        {
            1 => rows.Where(r => r.Status is ExpiryStatus.Expired or ExpiryStatus.ExpiringSoon),
            2 => rows.Where(r => r.Status == ExpiryStatus.Expired),
            3 => rows.Where(r => !r.Entry.IsHoneypot && PasswordStrength.Evaluate(r.Entry.Password).Level <= StrengthLevel.Weak),
            _ => rows,
        };

        var list = rows.OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        Grid.ItemsSource = list;

        SearchPlaceholder.Visibility = search.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (search.Length > 0)
        {
            LocationTitle.Text = $"“{search}”";
            LocationSub.Text = $"{list.Count}";
        }
        else if (SelectedNode is { } sel)
        {
            var path = new List<string>();
            if (sel.Session != null)
                for (var c = sel.Category; c != null; c = sel.Session.Data.Categories.FirstOrDefault(x => x.Id == c.ParentId))
                    path.Insert(0, c.Name);
            path.Insert(0, sel.Vault.Name);
            LocationTitle.Text = string.Join("  ›  ", path);
            LocationSub.Text = sel.IsLocked ? LocalizationService.T("Status.LockedVaultSub") : $"{list.Count}";
        }
        else if (M.OpenVaults.FirstOrDefault() is { } openFirst)
        {
            LocationTitle.Text = openFirst.Info.Name;
            LocationSub.Text = $"{list.Count}";
        }
        else { LocationTitle.Text = "PWM"; LocationSub.Text = ""; }

        EmptyText.Text = search.Length > 0 || FilterCombo.SelectedIndex > 0
            ? LocalizationService.T("Status.EmptySearch")
            : LocalizationService.T("Status.EmptyVault");
        EmptyState.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var all = M.OpenVaults.SelectMany(s => s.Data.Entries).ToList();
        StatusText.Text = LocalizationService.F("Status.SummaryBar", list.Count, all.Count, M.OpenVaults.Count, S.AutoLockMinutes);
    }

    private static bool Contains(string hay, string needle) => hay.Contains(needle, StringComparison.CurrentCultureIgnoreCase);

    private void ShowExpiryReminder()
    {
        var expired = M.OpenVaults.SelectMany(s => s.Data.Entries)
            .Count(e => e.GetExpiryStatus(DateTimeOffset.Now) == ExpiryStatus.Expired);
        if (expired > 0)
            StatusText.Text = LocalizationService.F("Status.ExpiredAlert", expired);
    }

    /// <summary>Marks a vault as changed and saves shortly after (debounced).</summary>
    private void Changed(VaultSession s)
    {
        s.IsDirty = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveNow()
    {
        try { M.SaveAll(); }
        catch (Exception ex) { Msg.Show(this, "Saving failed: " + ex.Message, "PWM", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    // ================= Selection helpers =================

    private EntryRow? SelectedRow => Grid.SelectedItem as EntryRow;
    private List<EntryRow> SelectedRows => Grid.SelectedItems.OfType<EntryRow>().ToList();

    private VaultSession? TargetSession =>
        SelectedNode?.Session ?? SelectedRow?.Session ?? M.OpenVaults.FirstOrDefault();

    /// <summary>All sensitive actions go through here so decoy entries are detected.</summary>
    private bool Access(EntryRow row, EntryAccess access) => M.TryAccess(row.Session, row.Entry, access);

    // ================= Entry commands =================

    private void OnNewEntry(object sender, RoutedEventArgs e)
    {
        var s = TargetSession;
        if (s == null) { Msg.Show(this, "Unlock a vault first.", "PWM"); return; }
        var entry = new Entry
        {
            CategoryId = SelectedNode?.Session == s ? SelectedNode.Category?.Id : null,
            RotationDays = s.Data.DefaultRotationDays,
        };
        var dlg = new EntryWindow(s, entry, isNew: true) { Owner = this };
        if (dlg.ShowDialog() != true || !M.IsAnyUnlocked) return;
        s.Data.Entries.Add(entry);
        s.Data.Audit.Add(new AuditEvent { Type = AuditType.EntryCreated, EntryId = entry.Id, Message = entry.Title });
        Changed(s);
        RefreshAll();
    }

    private void OnEditEntry(object sender, RoutedEventArgs e)
    {
        if (SelectedRow is not { } row) return;
        if (!Access(row, EntryAccess.Edit)) return;
        var dlg = new EntryWindow(row.Session, row.Entry, isNew: false) { Owner = this };
        if (dlg.ShowDialog() != true || !M.IsAnyUnlocked) return;
        row.Session.Data.Audit.Add(new AuditEvent { Type = AuditType.EntryChanged, EntryId = row.Entry.Id, Message = row.Entry.Title });
        Changed(row.Session);
        RefreshAll();
    }

    private void OnDeleteEntry(object sender, RoutedEventArgs e)
    {
        var rows = SelectedRows;
        if (rows.Count == 0) return;
        if (Msg.Show(this, $"Delete {rows.Count} entr{(rows.Count == 1 ? "y" : "ies")}? A backup of the previous state is kept.",
                LocalizationService.T("Common.Delete"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var r in rows)
        {
            if (!Access(r, EntryAccess.Edit)) return; // decoy touched -> app is locked now
            r.Session.Data.Entries.Remove(r.Entry);
            r.Entry.Wipe();
            r.Session.Data.Audit.Add(new AuditEvent { Type = AuditType.EntryDeleted, EntryId = r.Entry.Id, Message = r.Entry.Title });
            Changed(r.Session);
        }
        RefreshAll();
    }

    private void OnCopyUser(object sender, RoutedEventArgs e)
    {
        if (SelectedRow is not { } row || !Access(row, EntryAccess.CopyUsername)) return;
        App.Clipboard.CopySecret(row.Entry.Username);
    }

    private void OnCopyPassword(object sender, RoutedEventArgs e)
    {
        if (SelectedRow is not { } row || !Access(row, EntryAccess.CopyPassword)) return;
        App.Clipboard.CopySecret(row.Entry.Password);
        Changed(row.Session);
    }

    private void OnClipboardCopied(int seconds)
    {
        _clipRemaining = seconds;
        ClipboardText.Text = LocalizationService.F("Status.ClipboardCopied", seconds);
        ClipboardIcon.Visibility = Visibility.Visible;
        _clipTimer.Stop();
        _clipTimer.Start();
    }

    private void OnGridDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<DataGridRow>(d) != null) OnEditEntry(sender, e);
    }

    private void OnGridKeyDown(object sender, KeyEventArgs e)
    {
        if (Grid.CurrentCell.Column != null && IsEditing()) return;
        if (e.Key == Key.Enter) { OnEditEntry(sender, e); e.Handled = true; }
        else if (e.Key == Key.Delete) { OnDeleteEntry(sender, e); e.Handled = true; }
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { OnCopyPassword(sender, e); e.Handled = true; }
        else if (e.Key == Key.B && Keyboard.Modifiers == ModifierKeys.Control) { OnCopyUser(sender, e); e.Handled = true; }
    }

    private bool IsEditing() => Keyboard.FocusedElement is TextBox tb && FindParent<DataGrid>(tb) == Grid;

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
    }

    private void OnGridBeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Row.Item is EntryRow row && !Access(row, EntryAccess.Edit)) e.Cancel = true;
    }

    private void OnGridCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction == DataGridEditAction.Commit && e.Row.Item is EntryRow row) Changed(row.Session);
    }

    // ================= Search & filter =================

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => RefreshGrid();

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshGrid();
    }

    private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (SelectedNode is { } n) _selection = (n.Vault.Id, n.Category?.Id);
        if (SearchBox.Text.Length > 0) SearchBox.Text = "";
        else RefreshGrid();
    }

    // ================= Categories =================

    private void OnNewCategory(object sender, RoutedEventArgs e) => AddCategory(parent: SelectedNode?.Category?.ParentId);
    private void OnNewSubcategory(object sender, RoutedEventArgs e) => AddCategory(parent: SelectedNode?.Category?.Id);

    private void AddCategory(Guid? parent)
    {
        if (SelectedNode?.Session is not { } s) { Msg.Show(this, "Select an unlocked vault first.", "PWM"); return; }
        var name = InputDialog.Ask(this, LocalizationService.T("Menu.NewCategory"), LocalizationService.T("Entry.Category") + ":");
        if (string.IsNullOrWhiteSpace(name)) return;
        var c = new Category { Name = name.Trim(), ParentId = parent };
        s.Data.Categories.Add(c);
        _selection = (s.Info.Id, c.Id);
        Changed(s);
        RefreshAll();
    }

    private void OnRenameNode(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { } n) return;
        if (n.IsVault)
        {
            var name = InputDialog.Ask(this, LocalizationService.T("Menu.Rename"), "Vault:", n.Vault.Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            n.Vault.Name = name.Trim();
            if (n.Session != null) { n.Session.Data.Name = n.Vault.Name; Changed(n.Session); }
            M.Workspace.Save();
        }
        else
        {
            var name = InputDialog.Ask(this, LocalizationService.T("Menu.Rename"), LocalizationService.T("Entry.Category") + ":", n.Category!.Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            n.Category.Name = name.Trim();
            Changed(n.Session!);
        }
        RefreshAll();
    }

    private void OnDeleteCategory(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { Category: { } c, Session: { } s }) return;
        var ids = TreeNode.CategoryIdsBelow(s.Data, c.Id);
        int count = s.Data.Entries.Count(en => en.CategoryId is { } id && ids.Contains(id));
        if (Msg.Show(this, $"Delete category '{c.Name}' and its subcategories?\n{count} entries will be moved to the vault root (not deleted).",
                LocalizationService.T("Menu.DeleteCategory"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var en in s.Data.Entries.Where(en => en.CategoryId is { } id && ids.Contains(id))) en.CategoryId = null;
        s.Data.Categories.RemoveAll(x => ids.Contains(x.Id));
        _selection = (s.Info.Id, null);
        Changed(s);
        RefreshAll();
    }

    // ================= Drag & drop =================

    private void OnGridMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _dragArmed = e.OriginalSource is DependencyObject d && FindParent<DataGridRow>(d) != null && !IsEditing();
    }

    private void OnGridMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragArmed || e.LeftButton != MouseButtonState.Pressed || !MovedEnough(e)) return;
        _dragArmed = false;
        var rows = SelectedRows;
        if (rows.Count == 0) return;
        DragDrop.DoDragDrop(Grid, new DataObject(EntryDragFormat, rows), DragDropEffects.Move);
    }

    private void OnTreeMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _dragArmed = NodeAt(e.OriginalSource) is { Category: not null };
    }

    private void OnTreeMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragArmed || e.LeftButton != MouseButtonState.Pressed || !MovedEnough(e)) return;
        _dragArmed = false;
        if (NodeAt(e.OriginalSource) is { Category: not null } node)
            DragDrop.DoDragDrop(Tree, new DataObject(CategoryDragFormat, node), DragDropEffects.Move);
    }

    private bool MovedEnough(MouseEventArgs e)
    {
        var d = e.GetPosition(null) - _dragStart;
        return Math.Abs(d.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(d.Y) > SystemParameters.MinimumVerticalDragDistance;
    }

    private void OnTreeDragOver(object sender, DragEventArgs e)
    {
        e.Effects = CanDrop(e) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private bool CanDrop(DragEventArgs e)
    {
        if (NodeAt(e.OriginalSource) is not { Session: not null } target) return false;
        if (e.Data.GetDataPresent(EntryDragFormat)) return true;
        if (e.Data.GetData(CategoryDragFormat) is TreeNode src)
        {
            if (src.Session != target.Session || src == target) return false;
            return target.Category == null || !TreeNode.CategoryIdsBelow(src.Session!.Data, src.Category!.Id).Contains(target.Category.Id);
        }
        return false;
    }

    private void OnTreeDrop(object sender, DragEventArgs e)
    {
        if (!CanDrop(e) || NodeAt(e.OriginalSource) is not { Session: { } ts } target) return;
        if (e.Data.GetData(EntryDragFormat) is List<EntryRow> rows)
        {
            foreach (var r in rows)
            {
                if (!M.MoveEntry(r.Session, r.Entry, ts, target.Category?.Id))
                    return; // Honeypot touched -> vaults locked immediately
                Changed(r.Session);
            }
            Changed(ts);
        }
        else if (e.Data.GetData(CategoryDragFormat) is TreeNode src)
        {
            src.Category!.ParentId = target.Category?.Id;
            Changed(ts);
        }
        RefreshAll();
    }

    private static TreeNode? NodeAt(object source) =>
        source is DependencyObject d ? (FindParent<TreeViewItem>(d)?.DataContext as TreeNode) : null;

    private static T? FindParent<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null && d is not T)
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as T;
    }

    // ================= Vaults =================

    private void OnTreeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (NodeAt(e.OriginalSource) is { IsVault: true, IsLocked: true } n) UnlockVault(n.Vault);
    }

    private void OnUnlockVault(object sender, RoutedEventArgs e)
    {
        var target = SelectedNode is { IsLocked: true } n ? n.Vault : S.Vaults.FirstOrDefault(v => !M.IsUnlocked(v));
        if (target == null) { Msg.Show(this, "All vaults are already unlocked.", "PWM"); return; }
        UnlockVault(target);
    }

    private void UnlockVault(VaultInfo v)
    {
        var dlg = new UnlockWindow(v) { Owner = this };
        if (dlg.ShowDialog() == true) { _selection = (v.Id, null); RefreshAll(); }
    }

    private void OnLockVault(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { Session: { } s }) return;
        if (S.Mode == VaultMode.SingleMasterPassword || M.OpenVaults.Count == 1) { App.LockNow(); return; }
        M.Lock(s);
        RefreshAll();
    }

    private void OnNewVault(object sender, RoutedEventArgs e)
    {
        var name = InputDialog.Ask(this, LocalizationService.T("Nav.NewVault"), "Vault name:");
        if (string.IsNullOrWhiteSpace(name)) return;

        string? pw;
        byte[]? kf = null;
        try
        {
            if (S.Mode == VaultMode.SingleMasterPassword)
            {
                var any = M.OpenVaults.First();
                var res = PasswordPrompt.AskWithKeyfile(this, "Confirm master password", "Enter your master password to create the new vault:", any.KeyfileRequired);
                if (res == null) return;
                (pw, kf) = res.Value;
                if (!M.VerifyPassword(any, pw, kf ?? ReadOnlySpan<byte>.Empty))
                {
                    Msg.Show(this, LocalizationService.T("Unlock.WrongPassword"), "PWM");
                    return;
                }
            }
            else
            {
                var res = NewPasswordDialog.AskWithKeyfile(this, $"Password for '{name}'");
                if (res == null) return;
                (pw, kf) = res.Value;
            }

            Cursor = Cursors.Wait;
            try
            {
                var s = M.CreateVault(name, pw, kf ?? ReadOnlySpan<byte>.Empty);
                _selection = (s.Info.Id, null);
            }
            finally { Cursor = null; }
            RefreshAll();
        }
        finally
        {
            if (kf != null) CryptographicOperations.ZeroMemory(kf);
        }
    }

    // ================= Tools =================

    private void OnGenerator(object sender, RoutedEventArgs e) => new GeneratorWindow { Owner = this }.ShowDialog();

    private void OnAddDecoy(object sender, RoutedEventArgs e)
    {
        if (TargetSession is not { } s) return;
        M.AddHoneypot(s);
        Changed(s);
        RefreshAll();
        Msg.Show(this,
            $"A realistic decoy entry was added to '{s.Info.Name}'.\n\n" +
            "Opening, copying, moving, editing or deleting it locks PWM immediately and writes a HoneypotTriggered security event to the encrypted audit log.",
            "Decoy added", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnManageDecoys(object sender, RoutedEventArgs e)
    {
        if (TargetSession is not { } s) return;
        var prompt = PasswordPrompt.AskWithKeyfile(
            this,
            "Confirm password",
            $"Re-enter the password of '{s.Info.Name}' to view its decoy entries:",
            s.KeyfileRequired);
        if (prompt == null) return;
        var (pw, kf) = prompt.Value;
        try
        {
            if (!M.VerifyPassword(s, pw, kf ?? ReadOnlySpan<byte>.Empty))
            {
                Msg.Show(this, LocalizationService.T("Unlock.WrongPassword"), "PWM");
                return;
            }
        }
        catch (UnlockDelayedException ex) { Msg.Show(this, ex.Message, "PWM"); return; }
        finally { if (kf != null) CryptographicOperations.ZeroMemory(kf); }

        new DecoyWindow(s) { Owner = this }.ShowDialog();
        if (!M.IsAnyUnlocked) return;
        Changed(s);
        RefreshAll();
    }

    private void OnAudit(object sender, RoutedEventArgs e)
    {
        if (TargetSession is { } s) new AuditWindow(s) { Owner = this }.ShowDialog();
    }

    private void OnBackups(object sender, RoutedEventArgs e)
    {
        if (TargetSession is not { } s) return;
        SaveNow();
        new BackupWindow(s) { Owner = this }.ShowDialog();
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        SaveNow();
        new SettingsWindow(TargetSession) { Owner = this }.ShowDialog();
        if (M.IsAnyUnlocked && IsLoaded) RefreshAll();
    }

    private void OnLock(object sender, RoutedEventArgs e) => App.LockNow();

    private void OnMore(object sender, RoutedEventArgs e)
    {
        MoreBtn.ContextMenu.PlacementTarget = MoreBtn;
        MoreBtn.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        MoreBtn.ContextMenu.IsOpen = true;
    }

    private void OnExit(object sender, RoutedEventArgs e) => Close();
}
