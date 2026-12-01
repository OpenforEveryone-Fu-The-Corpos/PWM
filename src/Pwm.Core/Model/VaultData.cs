namespace Pwm.Core.Model;

/// <summary>The complete decrypted content of one vault. Only ever exists in memory while unlocked.</summary>
public sealed class VaultData
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = "Vault";
    public List<Category> Categories { get; set; } = new();
    public List<Entry> Entries { get; set; } = new();
    public List<AuditEvent> Audit { get; set; } = new();

    /// <summary>Default rotation interval in days for new entries in this vault.</summary>
    public int DefaultRotationDays { get; set; } = 90;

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
}

public sealed class Category
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class Entry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CategoryId { get; set; }
    public string Title { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string Url { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset PasswordChangedAt { get; set; } = DateTimeOffset.Now;

    /// <summary>Expiry is on by default; the user can switch it off per entry.</summary>
    public bool ExpiryEnabled { get; set; } = true;
    public int RotationDays { get; set; } = 90;

    /// <summary>
    /// Decoy entry. Indistinguishable from real entries in the UI and on disk (flag lives inside the
    /// encrypted payload). Any access (reveal, copy, edit, export) triggers lock + alert + audit.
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
        if (newPassword == Password) return;
        if (!string.IsNullOrEmpty(Password))
        {
            PasswordHistory.Insert(0, new PasswordHistoryItem { Password = Password, ChangedAt = PasswordChangedAt });
            if (PasswordHistory.Count > keepHistory) PasswordHistory.RemoveRange(keepHistory, PasswordHistory.Count - keepHistory);
        }
        Password = newPassword;
        PasswordChangedAt = now;
        ModifiedAt = now;
    }
}

public sealed class PasswordHistoryItem
{
    public string Password { get; set; } = "";
    public DateTimeOffset ChangedAt { get; set; }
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
