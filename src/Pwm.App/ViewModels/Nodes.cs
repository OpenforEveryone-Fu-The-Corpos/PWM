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
using Pwm.App.Services;
using Pwm.Core;
using Pwm.Core.Model;
using Pwm.Core.Storage;

namespace Pwm.App.ViewModels;

/// <summary>Node in the left tree: a vault (root) or a category.</summary>
public sealed class TreeNode
{
    public required VaultInfo Vault { get; init; }
    public VaultSession? Session { get; init; }
    public Category? Category { get; init; }
    public ObservableCollection<TreeNode> Children { get; } = new();
    public bool IsExpanded { get; set; } = true;

    public bool IsVault => Category == null;
    public bool IsLocked => Session == null;
    public string Icon => IsVault ? (IsLocked ? "\uE72E" : "\uE8B7") : "\uE8D5";
    public string Header => IsVault ? Vault.Name + (IsLocked ? LocalizationService.T("Nav.LockedSuffix") : "") : Category!.Name;
    public int Count { get; set; }
    public string CountText => IsLocked ? "" : Count.ToString();
    public System.Windows.Visibility CountVisibility =>
        !IsLocked && ThemeService.Current.ShowCategoryCounts ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    public static TreeNode Build(VaultInfo info, VaultSession? s)
    {
        var root = new TreeNode { Vault = info, Session = s };
        if (s == null) return root;
        var data = s.Data;
        root.Count = data.Entries.Count;
        void AddChildren(TreeNode parent, Guid? parentId)
        {
            foreach (var c in data.Categories.Where(c => c.ParentId == parentId).OrderBy(c => c.SortOrder).ThenBy(c => c.Name))
            {
                var n = new TreeNode { Vault = info, Session = s, Category = c, IsExpanded = true };
                parent.Children.Add(n);
                AddChildren(n, c.Id);
                n.Count = CategoryIdsBelow(data, c.Id).Sum(id => data.Entries.Count(e => e.CategoryId == id));
            }
        }
        AddChildren(root, null);
        return root;
    }

    /// <summary>The category itself and all its descendants.</summary>
    public static HashSet<Guid> CategoryIdsBelow(VaultData data, Guid id)
    {
        var set = new HashSet<Guid> { id };
        bool added = true;
        while (added)
        {
            added = false;
            foreach (var c in data.Categories)
                if (c.ParentId is { } p && set.Contains(p) && set.Add(c.Id)) added = true;
        }
        return set;
    }
}

/// <summary>One row in the grid. The password is never decrypted or bound to the grid, only a mask via <see cref="Entry.HasPassword"/>.</summary>
public sealed class EntryRow
{
    public EntryRow(VaultSession s, Entry e, int warnDays)
    {
        Session = s;
        Entry = e;
        var cat = s.Data.Categories.FirstOrDefault(c => c.Id == e.CategoryId);
        CategoryName = cat?.Name ?? "";
        Status = e.GetExpiryStatus(DateTimeOffset.Now, warnDays);
    }

    public VaultSession Session { get; }
    public Entry Entry { get; }

    public string Title { get => Entry.Title; set { Entry.Title = value; Touch(); } }
    public string Username { get => Entry.Username; set { Entry.Username = value; Touch(); } }
    public string Url { get => Entry.Url; set { Entry.Url = value; Touch(); } }
    public string Password => !Entry.HasPassword ? "" : ThemeService.Current.MaskCharacters;
    public string VaultName => Session.Info.Name;
    public string CategoryName { get; }
    public DateTime Modified => Entry.ModifiedAt.LocalDateTime;
    public DateTime? Expires => Entry.ExpiresAt?.LocalDateTime;
    public string ModifiedText => Format(Modified);
    public string ExpiresText => Expires is { } d ? Format(d) : "";
    private static string Format(DateTime d)
    {
        try { return d.ToString(ThemeService.Current.DateFormat); }
        catch (FormatException) { return d.ToString("yyyy-MM-dd"); }
    }
    public ExpiryStatus Status { get; }
    public string StatusText => Status switch
    {
        ExpiryStatus.Expired => LocalizationService.T("Status.Expired"),
        ExpiryStatus.ExpiringSoon => LocalizationService.T("Status.ExpiringSoon"),
        ExpiryStatus.Ok => LocalizationService.T("Status.Ok"),
        _ => LocalizationService.T("Status.NoExpiry"),
    };

    private void Touch()
    {
        Entry.ModifiedAt = DateTimeOffset.Now;
        Session.IsDirty = true;
    }
}
