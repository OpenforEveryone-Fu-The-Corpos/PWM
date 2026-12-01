using System.Text.Json;

namespace Pwm.Core.Storage;

public enum VaultMode
{
    /// <summary>One master password unlocks every vault.</summary>
    SingleMasterPassword,
    /// <summary>Each vault has its own password and is unlocked separately.</summary>
    PasswordPerVault,
}

public sealed class VaultInfo
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string FileName { get; set; } = "";
}

/// <summary>
/// Non-secret workspace configuration (workspace.json). Contains no passwords, keys or entries.
/// </summary>
public sealed class WorkspaceSettings
{
    public VaultMode Mode { get; set; } = VaultMode.SingleMasterPassword;
    public List<VaultInfo> Vaults { get; set; } = new();
    public int AutoLockMinutes { get; set; } = 5;
    public bool LockOnMinimize { get; set; } = true;
    public bool LockOnSessionLock { get; set; } = true;
    public int ClipboardClearSeconds { get; set; } = 20;
    public int BackupRetention { get; set; } = 30;
    public int DefaultRotationDays { get; set; } = 90;
    public int ExpiryWarningDays { get; set; } = 14;
}

/// <summary>Owns the data folder layout: workspace.json, vaults/, backups/, security.json.</summary>
public sealed class Workspace
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public Workspace(string rootFolder)
    {
        Root = rootFolder;
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(VaultFolder);
        Directory.CreateDirectory(BackupFolder);
        Settings = File.Exists(SettingsPath)
            ? JsonSerializer.Deserialize<WorkspaceSettings>(File.ReadAllText(SettingsPath), JsonOpts) ?? new()
            : new WorkspaceSettings();
        Guard = new BruteForceGuard(Path.Combine(Root, "security.json"));
    }

    public static string DefaultRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PWM");

    public string Root { get; }
    public string VaultFolder => Path.Combine(Root, "vaults");
    public string BackupFolder => Path.Combine(Root, "backups");
    public string SettingsPath => Path.Combine(Root, "workspace.json");
    public WorkspaceSettings Settings { get; }
    public BruteForceGuard Guard { get; }

    public bool IsInitialized => File.Exists(SettingsPath) && Settings.Vaults.Count > 0;

    public string PathOf(VaultInfo v) => Path.Combine(VaultFolder, v.FileName);

    public void Save()
    {
        var tmp = SettingsPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Settings, JsonOpts));
        File.Move(tmp, SettingsPath, overwrite: true);
    }
}
