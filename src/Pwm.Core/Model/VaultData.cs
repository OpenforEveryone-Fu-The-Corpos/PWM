// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Text.Json.Serialization;
using Pwm.Core.Security;

namespace Pwm.Core.Model;

/// <summary>The complete content of one vault. Sensitive fields stay encrypted in RAM via <see cref="SecretBuffer"/>.</summary>
public sealed class VaultData : IDisposable
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = "Vault";
    public List<Category> Categories { get; set; } = new();
    public List<Entry> Entries { get; set; } = new();
    public List<AuditEvent> Audit { get; set; } = new();

    /// <summary>Default rotation interval in days for new entries in this vault.</summary>
    public int DefaultRotationDays { get; set; } = 90;

    /// <summary>Tracks the last honeypot event seen by the owner inside the encrypted payload so deleting outside files cannot hide alerts.</summary>
    public DateTimeOffset? LastAcknowledgedHoneypotUtc { get; set; }

    public static VaultData CreateNew(string name)
    {
        var data = new VaultData { Name = name };
        var root = new Category { Name = "General" };
        data.Categories.Add(root);
        data.Categories.Add(new Category { Name = "Email" });
        data.Categories.Add(new Category { Name = "Banking" });
        data.Categories.Add(new Category { Name = "Work" });
        data.Categories.Add(new Category { Name = "Social" });
        return data;
    }

    public bool HasUnacknowledgedHoneypotAlert(out AuditEvent? latestAlert)
    {
        latestAlert = Audit
            .Where(a => a.Type == AuditType.HoneypotTriggered)
            .OrderByDescending(a => a.Time)
            .FirstOrDefault();

        if (latestAlert == null) return false;
        return LastAcknowledgedHoneypotUtc == null || latestAlert.Time > LastAcknowledgedHoneypotUtc.Value;
    }

    public void Wipe()
    {
        foreach (var e in Entries) e.Wipe();
        Entries.Clear();
        Categories.Clear();
        Audit.Clear();
    }

    public void Dispose() => Wipe();
}

public sealed class Category
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class Entry : IDisposable
{
    private readonly SecretBuffer _password = new();
    private readonly SecretBuffer _notes = new();

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CategoryId { get; set; }
    public string Title { get; set; } = "";
    public string Username { get; set; } = "";

    public string Password
    {
        get => _password.Reveal();
        set => _password.Set(value);
    }

    [JsonIgnore]
    public bool HasPassword => !_password.IsEmpty;

    public string Url { get; set; } = "";

    public string Notes
    {
        get => _notes.Reveal();
        set => _notes.Set(value);
    }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset PasswordChangedAt { get; set; } = DateTimeOffset.Now;

    /// <summary>Expiry is on by default; the user can switch it off per entry.</summary>
    public bool ExpiryEnabled { get; set; } = true;
    public int RotationDays { get; set; } = 90;

    /// <summary>
    /// Decoy entry. Indistinguishable from real entries in the UI and on disk (flag lives inside the
    /// encrypted payload). Any access (reveal, copy, edit, move, export) triggers lock + alert + audit.
    /// </summary>
    public bool IsHoneypot { get; set; }

    public List<PasswordHistoryItem> PasswordHistory { get; set; } = new();

    public DateTimeOffset? ExpiresAt => ExpiryEnabled ? PasswordChangedAt.AddDays(RotationDays) : null;

    public ExpiryStatus GetExpiryStatus(DateTimeOffset now, int warnDays = 14)
    {
        if (ExpiresAt is not { } exp) return ExpiryStatus.Disabled;
        if (now >= exp) return ExpiryStatus.Expired;
        if (now >= exp.AddDays(-warnDays)) return ExpiryStatus.ExpiringSoon;
        return ExpiryStatus.Ok;
    }

    /// <summary>Sets a new password, archiving the old one.</summary>
    public void ChangePassword(string newPassword, DateTimeOffset now, int keepHistory = 10)
    {
        var current = Password;
        if (newPassword == current) return;
        if (!string.IsNullOrEmpty(current))
        {
            PasswordHistory.Insert(0, new PasswordHistoryItem { Password = current, ChangedAt = PasswordChangedAt });
            while (PasswordHistory.Count > keepHistory)
            {
                PasswordHistory[^1].Wipe();
                PasswordHistory.RemoveAt(PasswordHistory.Count - 1);
            }
        }
        Password = newPassword;
        PasswordChangedAt = now;
        ModifiedAt = now;
    }

    public void Wipe()
    {
        _password.Wipe();
        _notes.Wipe();
        foreach (var h in PasswordHistory) h.Wipe();
        PasswordHistory.Clear();
    }

    public void Dispose() => Wipe();
}

public sealed class PasswordHistoryItem : IDisposable
{
    private readonly SecretBuffer _password = new();

    public string Password
    {
        get => _password.Reveal();
        set => _password.Set(value);
    }

    public DateTimeOffset ChangedAt { get; set; }

    public void Wipe() => _password.Wipe();
    public void Dispose() => Wipe();
}

public enum ExpiryStatus { Disabled, Ok, ExpiringSoon, Expired }

public sealed class AuditEvent
{
    public DateTimeOffset Time { get; set; } = DateTimeOffset.Now;
    public AuditType Type { get; set; }
    public Guid? EntryId { get; set; }
    public string Message { get; set; } = "";
}

public enum AuditType
{
    VaultCreated,
    Unlocked,
    Locked,
    EntryCreated,
    EntryChanged,
    EntryDeleted,
    PasswordRevealed,
    PasswordCopied,
    HoneypotTriggered,
    BackupCreated,
    MasterPasswordChanged,
}
