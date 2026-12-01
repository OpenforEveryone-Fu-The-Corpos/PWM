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
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pwm.Core.Security;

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
    private static readonly byte[] LabelEntropy = "PWM-VaultLabel-v1"u8.ToArray();

    public Guid Id { get; set; }

    [JsonIgnore]
    public string Name { get; set; } = "Vault";

    /// <summary>DPAPI-sealed label on disk so workspace.json never leaks sensitive vault names in cleartext.</summary>
    public string ProtectedName
    {
        get
        {
            if (string.IsNullOrEmpty(Name)) return "";
            var raw = Encoding.UTF8.GetBytes(Name);
            try
            {
                return Convert.ToBase64String(WindowsSecurity.DpapiProtect(raw, LabelEntropy));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(raw);
            }
        }
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            try
            {
                var plain = WindowsSecurity.DpapiUnprotect(Convert.FromBase64String(value), LabelEntropy);
                try { Name = Encoding.UTF8.GetString(plain); }
                finally { CryptographicOperations.ZeroMemory(plain); }
            }
            catch
            {
                Name = "Vault";
            }
        }
    }

    public string FileName { get; set; } = "";
}

/// <summary>
/// Non-secret workspace configuration (workspace.json). Contains no passwords, keys, entries or cleartext vault names.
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
    public bool AllowScreenCapture { get; set; } = false;
    public bool PrivacyVeilOnUnfocus { get; set; } = true;
    public bool DpapiBindVaults { get; set; } = false;
    public bool LicenseAccepted { get; set; } = false;
    public string Language { get; set; } = "";
}

/// <summary>Owns the data folder layout: workspace.json, vaults/, backups/, security.json.</summary>
public sealed class Workspace
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public Workspace(string rootFolder)
    {
        Root = Path.GetFullPath(rootFolder);
        Directory.CreateDirectory(Root);
        WindowsSecurity.HardenDirectoryAcl(Root);
        Directory.CreateDirectory(VaultFolder);
        Directory.CreateDirectory(BackupFolder);
        Settings = LoadSettings(SettingsPath);
        Guard = new BruteForceGuard(Path.Combine(Root, "security.json"), hasExistingVaults: Settings.Vaults.Count > 0);
    }

    private static WorkspaceSettings LoadSettings(string path)
    {
        if (!File.Exists(path)) return new WorkspaceSettings();
        try
        {
            var raw = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<WorkspaceSettings>(raw, JsonOpts) ?? new WorkspaceSettings();

            // Migrate legacy workspace.json files that stored cleartext "Name" before ProtectedName existed.
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("Vaults", out var vaultsElem) && vaultsElem.ValueKind == JsonValueKind.Array)
            {
                int idx = 0;
                foreach (var item in vaultsElem.EnumerateArray())
                {
                    if (idx < settings.Vaults.Count &&
                        !item.TryGetProperty("ProtectedName", out _) &&
                        item.TryGetProperty("Name", out var legacyName) &&
                        legacyName.GetString() is { Length: > 0 } s)
                    {
                        settings.Vaults[idx].Name = s;
                    }
                    idx++;
                }
            }
            return settings;
        }
        catch
        {
            return new WorkspaceSettings();
        }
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

    public bool VaultRequiresKeyfile(VaultInfo v)
    {
        var path = PathOf(v);
        if (!File.Exists(path)) return false;
        try
        {
            return VaultFile.ReadHeader(File.ReadAllBytes(path), out _).KeyfileRequired;
        }
        catch
        {
            return false;
        }
    }

    public void Save()
    {
        var tmp = SettingsPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Settings, JsonOpts));
        File.Move(tmp, SettingsPath, overwrite: true);
    }
}
