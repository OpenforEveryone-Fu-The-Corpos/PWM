namespace Pwm.Core.Storage;

public sealed record BackupInfo(string Path, DateTimeOffset CreatedAt, long SizeBytes);

/// <summary>
/// Versioned backups. A backup is a byte-for-byte copy of the encrypted vault file, so backups are
/// encrypted exactly like the vault (and keep the password that was valid at that time).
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
