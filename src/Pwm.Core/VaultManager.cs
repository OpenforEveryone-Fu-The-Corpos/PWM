// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Security.Cryptography;
using Pwm.Core.Crypto;
using Pwm.Core.Model;
using Pwm.Core.Security;
using Pwm.Core.Storage;

namespace Pwm.Core;

/// <summary>An unlocked vault: in-memory protected data plus its key. Disposed (key and secrets zeroed) on lock.</summary>
public sealed class VaultSession : IDisposable
{
    internal VaultSession(VaultInfo info, VaultFile.UnlockedKey key, VaultData data)
    {
        Info = info; Key = key; Data = data;
    }

    public VaultInfo Info { get; }
    internal VaultFile.UnlockedKey Key { get; }
    public bool KeyfileRequired => Key.Header.KeyfileRequired;
    public bool DpapiBound => Key.Header.DpapiBound;
    public VaultData Data { get; private set; }
    public bool IsDirty { get; set; }

    public void Dispose()
    {
        Key.Dispose();
        Data.Wipe();
        Data = new VaultData();
    }
}

public enum EntryAccess { RevealPassword, CopyPassword, CopyUsername, Edit, Export }

public sealed class HoneypotTriggeredEventArgs(VaultInfo vault, Entry entry, EntryAccess access) : EventArgs
{
    public VaultInfo Vault { get; } = vault;
    public Entry Entry { get; } = entry;
    public EntryAccess Access { get; } = access;
}

/// <summary>Central application service: workspace, unlock/lock, keyfile/DPAPI support, saving with re-keyed backups, honeypot handling.</summary>
public sealed class VaultManager
{
    public const string MasterKey = "master";

    private readonly Dictionary<Guid, VaultSession> _open = new();
    private readonly KdfParameters _kdf;

    public VaultManager(Workspace workspace, KdfParameters? kdf = null)
    {
        Workspace = workspace;
        _kdf = kdf ?? KdfParameters.Default;
        Backups = new BackupService(workspace.BackupFolder, () => workspace.Settings.BackupRetention);
    }

    public Workspace Workspace { get; }
    public BackupService Backups { get; }
    public IReadOnlyCollection<VaultSession> OpenVaults => _open.Values;
    public bool IsAnyUnlocked => _open.Count > 0;

    public event EventHandler<HoneypotTriggeredEventArgs>? HoneypotTriggered;
    public event EventHandler? Locked;

    public bool IsUnlocked(VaultInfo v) => _open.ContainsKey(v.Id);
    public VaultSession? SessionFor(Guid vaultId) => _open.GetValueOrDefault(vaultId);

    // ---------- Setup ----------

    public VaultSession CreateVault(string name, string password, ReadOnlySpan<byte> keyfile = default, bool? dpapiBound = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Vault name required.");
        bool bindDpapi = dpapiBound ?? Workspace.Settings.DpapiBindVaults;
        var key = VaultFile.CreateKey(password, _kdf, keyfile, bindDpapi);
        var info = new VaultInfo { Id = key.Header.VaultId, Name = name.Trim(), FileName = $"{key.Header.VaultId:N}.pwv" };
        var data = VaultData.CreateNew(info.Name);
        data.DefaultRotationDays = Workspace.Settings.DefaultRotationDays;
        data.Audit.Add(new AuditEvent { Type = AuditType.VaultCreated, Message = $"Vault '{info.Name}' created." });
        var session = new VaultSession(info, key, data);
        VaultFile.WriteAtomic(Workspace.PathOf(info), VaultFile.Serialize(key, data));
        Workspace.Settings.Vaults.Add(info);
        Workspace.Save();
        Workspace.Guard.EnsureInitialized();
        _open[info.Id] = session;
        return session;
    }

    // ---------- Unlock ----------

    public string GuardKeyFor(VaultInfo v) =>
        Workspace.Settings.Mode == VaultMode.SingleMasterPassword ? MasterKey : v.Id.ToString("N");

    /// <summary>Unlocks one vault. Enforces the brute-force delay and records failures.</summary>
    public VaultSession Unlock(VaultInfo info, string password, ReadOnlySpan<byte> keyfile = default)
    {
        if (_open.TryGetValue(info.Id, out var existing)) return existing;
        var guardKey = GuardKeyFor(info);
        var wait = Workspace.Guard.RemainingLockout(guardKey);
        if (wait > TimeSpan.Zero) throw new UnlockDelayedException(wait);

        try
        {
            var (key, data) = VaultFile.Open(File.ReadAllBytes(Workspace.PathOf(info)), password, keyfile);
            Workspace.Guard.RecordSuccess(guardKey);
            if (!string.IsNullOrWhiteSpace(data.Name))
                info.Name = data.Name;
            var s = new VaultSession(info, key, data);
            data.Audit.Add(new AuditEvent { Type = AuditType.Unlocked, Message = "Vault unlocked." });
            s.IsDirty = true;
            _open[info.Id] = s;
            return s;
        }
        catch (AuthenticationFailedException)
        {
            Workspace.Guard.RecordFailure(guardKey);
            throw;
        }
    }

    /// <summary>Single-master mode: one password (and optional keyfile) unlocks all vaults. All-or-nothing.</summary>
    public IReadOnlyList<VaultSession> UnlockAll(string masterPassword, ReadOnlySpan<byte> keyfile = default)
    {
        var opened = new List<VaultSession>();
        try
        {
            foreach (var v in Workspace.Settings.Vaults) opened.Add(Unlock(v, masterPassword, keyfile));
            return opened;
        }
        catch
        {
            foreach (var s in opened) { _open.Remove(s.Info.Id); s.Dispose(); }
            throw;
        }
    }

    // ---------- Save / lock ----------

    /// <summary>Saves a vault: backs up the current file first (versioned), then writes atomically.</summary>
    public void Save(VaultSession s)
    {
        var path = Workspace.PathOf(s.Info);
        Backups.CreateBackup(s.Info.Id, path, force: false);
        VaultFile.WriteAtomic(path, VaultFile.Serialize(s.Key, s.Data));
        s.IsDirty = false;
    }

    public void SaveAll()
    {
        foreach (var s in _open.Values.Where(s => s.IsDirty).ToList()) Save(s);
    }

    public void Lock(VaultSession s, bool save = true)
    {
        if (save)
        {
            s.Data.Audit.Add(new AuditEvent { Type = AuditType.Locked, Message = "Vault locked." });
            Save(s);
        }
        _open.Remove(s.Info.Id);
        s.Dispose();
    }

    public void LockAll()
    {
        foreach (var s in _open.Values.ToList())
        {
            try { Lock(s); }
            catch { _open.Remove(s.Info.Id); s.Dispose(); }
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Locked?.Invoke(this, EventArgs.Empty);
    }

    // ---------- Entry access (honeypot check) ----------

    /// <summary>
    /// Must be called before any sensitive access to an entry. Returns false if the entry was a honeypot:
    /// in that case the event is audited, persisted, an alert is stored and every vault is locked.
    /// </summary>
    public bool TryAccess(VaultSession s, Entry entry, EntryAccess access)
    {
        if (entry.IsHoneypot)
        {
            s.Data.Audit.Add(new AuditEvent
            {
                Type = AuditType.HoneypotTriggered,
                EntryId = entry.Id,
                Message = $"Decoy entry '{entry.Title}' accessed ({access}). All vaults locked.",
            });
            try { Save(s); } catch { /* lock anyway */ }
            Workspace.Guard.RecordHoneypotAlert();
            HoneypotTriggered?.Invoke(this, new HoneypotTriggeredEventArgs(s.Info, entry, access));
            LockAll();
            return false;
        }
        var type = access switch
        {
            EntryAccess.RevealPassword => AuditType.PasswordRevealed,
            EntryAccess.CopyPassword => AuditType.PasswordCopied,
            _ => (AuditType?)null,
        };
        if (type is { } t)
        {
            s.Data.Audit.Add(new AuditEvent { Type = t, EntryId = entry.Id, Message = $"{access}: {entry.Title}" });
            s.IsDirty = true;
        }
        return true;
    }

    public Entry AddHoneypot(VaultSession s)
    {
        var e = HoneypotFactory.Create(s.Data);
        s.Data.Entries.Add(e);
        s.IsDirty = true;
        return e;
    }

    public Entry AddCustomHoneypot(VaultSession s, string title, string username, string url = "", Guid? categoryId = null)
    {
        var e = HoneypotFactory.CreateCustom(s.Data, title, username, url, categoryId);
        s.Data.Entries.Add(e);
        s.IsDirty = true;
        return e;
    }

    public void AcknowledgeHoneypotAlerts(VaultSession s)
    {
        s.Data.LastAcknowledgedHoneypotUtc = DateTimeOffset.UtcNow;
        s.IsDirty = true;
    }

    // ---------- Passwords & modes ----------

    /// <summary>Re-authentication with brute-force accounting (e.g. before showing the decoy list).</summary>
    public bool VerifyPassword(VaultSession s, string password, ReadOnlySpan<byte> keyfile = default)
    {
        var guardKey = GuardKeyFor(s.Info);
        var wait = Workspace.Guard.RemainingLockout(guardKey);
        if (wait > TimeSpan.Zero) throw new UnlockDelayedException(wait);
        var ok = VaultFile.VerifyPassword(s.Key, password, keyfile);
        if (ok) Workspace.Guard.RecordSuccess(guardKey); else Workspace.Guard.RecordFailure(guardKey);
        return ok;
    }

    /// <summary>Moves an entry between vaults/categories (both must be unlocked; triggers honeypot protection if decoy).</summary>
    public bool MoveEntry(VaultSession from, Entry entry, VaultSession to, Guid? categoryId)
    {
        if (!TryAccess(from, entry, EntryAccess.Edit)) return false;
        if (from != to)
        {
            from.Data.Entries.Remove(entry);
            to.Data.Entries.Add(entry);
            from.IsDirty = true;
        }
        entry.CategoryId = categoryId;
        entry.ModifiedAt = DateTimeOffset.Now;
        to.IsDirty = true;
        return true;
    }

    /// <summary>
    /// Rotates the vault onto a fresh 256-bit DataKey under <paramref name="newPassword"/> AND re-encrypts
    /// historical backups onto independent fresh DataKeys under the new password so a leaked old password
    /// can neither unlock old backups nor derive the current DataKey.
    /// </summary>
    public void ChangePassword(VaultSession s, string newPassword, ReadOnlySpan<byte> keyfile = default, bool? dpapiBound = null)
    {
        var oldDataKey = s.Key.DataKey.ToArray();
        try
        {
            bool targetDpapi = dpapiBound ?? s.Key.Header.DpapiBound;
            VaultFile.ChangePassword(s.Key, newPassword, _kdf, keyfile, targetDpapi);
            s.Data.Audit.Add(new AuditEvent { Type = AuditType.MasterPasswordChanged, Message = "Password changed and vault DataKey rotated." });

            // Re-key existing backups BEFORE writing the new vault so Save() does not copy an old-keyed file first.
            var path = Workspace.PathOf(s.Info);
            Backups.CreateBackup(s.Info.Id, path, force: false);
            Backups.ReKeyBackups(s.Info.Id, oldDataKey, newPassword, _kdf, keyfile, targetDpapi);

            VaultFile.WriteAtomic(path, VaultFile.Serialize(s.Key, s.Data));
            s.IsDirty = false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(oldDataKey);
        }
    }

    /// <summary>
    /// Switches the vault mode. Switching to single-master requires every vault to be unlocked;
    /// all of them (and their backups) are then rotated onto fresh DataKeys under the new master password.
    /// </summary>
    public void SetMode(VaultMode mode, string? masterPassword = null, ReadOnlySpan<byte> keyfile = default)
    {
        if (mode == VaultMode.SingleMasterPassword)
        {
            if (string.IsNullOrEmpty(masterPassword)) throw new ArgumentException("Master password required.");
            var locked = Workspace.Settings.Vaults.Where(v => !IsUnlocked(v)).ToList();
            if (locked.Count > 0)
                throw new InvalidOperationException("Unlock all vaults before switching to a single master password.");
            foreach (var s in _open.Values) ChangePassword(s, masterPassword, keyfile);
        }
        Workspace.Settings.Mode = mode;
        Workspace.Save();
    }

    public void RemoveVault(VaultInfo info)
    {
        if (_open.TryGetValue(info.Id, out var s)) Lock(s);
        var path = Workspace.PathOf(info);
        Backups.CreateBackup(info.Id, path); // keep a final encrypted copy
        if (File.Exists(path)) File.Delete(path);
        Workspace.Settings.Vaults.RemoveAll(v => v.Id == info.Id);
        Workspace.Save();
    }
}

public sealed class UnlockDelayedException(TimeSpan wait)
    : Exception($"Too many failed attempts. Try again in {Math.Ceiling(wait.TotalSeconds)} seconds.")
{
    public TimeSpan Wait { get; } = wait;
}
