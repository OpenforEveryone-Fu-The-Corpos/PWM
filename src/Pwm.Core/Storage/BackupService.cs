// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using Pwm.Core.Crypto;

namespace Pwm.Core.Storage;

public sealed record BackupInfo(string Path, DateTimeOffset CreatedAt, long SizeBytes);

/// <summary>
/// Versioned backups. A backup is an encrypted vault snapshot. When the user rotates their password,
/// existing backups for that vault are atomically re-keyed onto fresh random 256-bit data keys under
/// the new password so a compromised old password cannot unlock historical backups.
/// </summary>
public sealed class BackupService(string backupRoot, Func<int> retention)
{
    private const string Stamp = "yyyyMMdd-HHmmss-fff";

    private string FolderFor(Guid vaultId) => Path.Combine(backupRoot, vaultId.ToString("N"));

    /// <summary>Automatic backups are skipped if the newest backup is younger than this (manual ones never are).</summary>
    public TimeSpan MinInterval { get; set; } = TimeSpan.FromMinutes(10);

    public BackupInfo? CreateBackup(Guid vaultId, string vaultPath, bool force = true)
    {
        if (!File.Exists(vaultPath)) return null;
        if (!force && List(vaultId).FirstOrDefault() is { } latest && DateTimeOffset.UtcNow - latest.CreatedAt < MinInterval)
            return null;
        var folder = FolderFor(vaultId);
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"{DateTime.UtcNow.ToString(Stamp)}.pwv");
        File.Copy(vaultPath, target, overwrite: false);
        Prune(vaultId);
        var fi = new FileInfo(target);
        return new BackupInfo(target, fi.CreationTimeUtc, fi.Length);
    }

    public IReadOnlyList<BackupInfo> List(Guid vaultId)
    {
        var folder = FolderFor(vaultId);
        if (!Directory.Exists(folder)) return Array.Empty<BackupInfo>();
        return Directory.GetFiles(folder, "*.pwv")
            .Select(f => new FileInfo(f))
            .Select(fi => new BackupInfo(fi.FullName, ParseStamp(fi.Name) ?? fi.LastWriteTimeUtc, fi.Length))
            .OrderByDescending(b => b.CreatedAt)
            .ToList();
    }

    /// <summary>Restores a backup over the vault file. The current file is backed up first, so restore is undoable.</summary>
    public void Restore(Guid vaultId, string vaultPath, BackupInfo backup)
    {
        var bytes = File.ReadAllBytes(backup.Path);
        CreateBackup(vaultId, vaultPath);
        VaultFile.WriteAtomic(vaultPath, bytes);
    }

    /// <summary>
    /// Re-encrypts all existing backups of <paramref name="vaultId"/> that were protected by <paramref name="oldDataKey"/>
    /// onto independent fresh 256-bit data keys under <paramref name="newPassword"/>.
    /// </summary>
    public int ReKeyBackups(
        Guid vaultId,
        ReadOnlySpan<byte> oldDataKey,
        string newPassword,
        KdfParameters kdf,
        ReadOnlySpan<byte> keyfile = default,
        bool dpapiBound = false)
    {
        int updated = 0;
        foreach (var b in List(vaultId))
        {
            byte[] raw;
            try { raw = File.ReadAllBytes(b.Path); }
            catch { continue; }

            var reEncrypted = VaultFile.TryReEncryptBackup(raw, oldDataKey, newPassword, kdf, keyfile, dpapiBound);
            if (reEncrypted != null)
            {
                VaultFile.WriteAtomic(b.Path, reEncrypted);
                updated++;
            }
        }
        return updated;
    }

    private void Prune(Guid vaultId)
    {
        var keep = Math.Max(1, retention());
        foreach (var old in List(vaultId).Skip(keep)) File.Delete(old.Path);
    }

    private static DateTimeOffset? ParseStamp(string fileName) =>
        DateTime.TryParseExact(Path.GetFileNameWithoutExtension(fileName), Stamp, null,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var dt)
            ? new DateTimeOffset(dt, TimeSpan.Zero)
            : null;
}
