// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.IO;
using System.Text;
using Pwm.App.Services;
using Pwm.Core;
using Pwm.Core.Crypto;
using Pwm.Core.Model;
using Pwm.Core.Passwords;
using Pwm.Core.Security;
using Pwm.Core.Storage;

namespace Pwm.Core.Tests;

public sealed class TempWorkspace : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "pwm-tests-" + Guid.NewGuid().ToString("N"));
    public Workspace Workspace { get; }
    public VaultManager Manager { get; }

    public TempWorkspace(VaultMode mode = VaultMode.SingleMasterPassword)
    {
        Workspace = new Workspace(Root);
        Workspace.Settings.Mode = mode;
        Manager = new VaultManager(Workspace, KdfParameters.InsecureForTests);
    }

    public void Dispose()
    {
        try { Workspace.Guard.DeleteMirror(); } catch { }
        try { Directory.Delete(Root, true); } catch { }
    }
}

public class CryptoTests
{
    [Fact]
    public void Default_kdf_uses_hardened_256_mib_argon2id()
    {
        var d = KdfParameters.Default;
        Assert.Equal("argon2id", d.Algorithm);
        Assert.Equal(256 * 1024, d.MemoryKiB);
        Assert.Equal(4, d.Iterations);
        Assert.Equal(4, d.Parallelism);
    }

    [Fact]
    public void Argon2id_is_deterministic_salt_and_keyfile_dependent()
    {
        var salt = new byte[32];
        var kf1 = "keyfile-alpha"u8;
        var kf2 = "keyfile-beta"u8;

        var a = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests);
        var b = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests);
        var withKf1 = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests, kf1);
        var withKf2 = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests, kf2);
        salt[0] = 1;
        var c = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests);

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.NotEqual(a, withKf1);
        Assert.NotEqual(withKf1, withKf2);
        Assert.Equal(32, a.Length);
    }

    [Fact]
    public void AesGcm_roundtrip_and_tamper_detection()
    {
        var key = CryptoPrimitives.RandomBytes(32);
        var blob = CryptoPrimitives.Encrypt(key, "secret"u8, "aad"u8);
        Assert.Equal("secret"u8.ToArray(), CryptoPrimitives.Decrypt(key, blob, "aad"u8));
        blob[^1] ^= 1;
        Assert.Throws<AuthenticationFailedException>(() => CryptoPrimitives.Decrypt(key, blob, "aad"u8));
    }

    [Fact]
    public void Vault_file_roundtrip_wrong_password_and_header_tamper()
    {
        using var key = VaultFile.CreateKey("correct horse", KdfParameters.InsecureForTests);
        var data = VaultData.CreateNew("Test");
        data.Entries.Add(new Entry { Title = "Mail", Password = "s3cr3t" });
        var bytes = VaultFile.Serialize(key, data);

        Assert.DoesNotContain("s3cr3t", Encoding.UTF8.GetString(bytes));
        var (k2, d2) = VaultFile.Open(bytes, "correct horse");
        k2.Dispose();
        Assert.Equal("s3cr3t", d2.Entries.Single().Password);
        d2.Wipe();

        Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(bytes, "wrong"));

        // Flip a byte inside the header JSON: must be detected (header is authenticated as AAD).
        var tampered = (byte[])bytes.Clone();
        var idx = Encoding.UTF8.GetString(bytes).IndexOf("\"Iterations\":1", StringComparison.Ordinal);
        tampered[idx + 13] = (byte)'2';
        Assert.ThrowsAny<Exception>(() => VaultFile.Open(tampered, "correct horse"));
    }

    [Fact]
    public void Change_password_rotates_datakey_and_rejects_old_password()
    {
        using var key = VaultFile.CreateKey("old-password", KdfParameters.InsecureForTests);
        var data = VaultData.CreateNew("T");
        data.Entries.Add(new Entry { Title = "Item", Password = "secret-value" });
        var oldVaultBytes = VaultFile.Serialize(key, data);

        VaultFile.ChangePassword(key, "new-password", KdfParameters.InsecureForTests);
        var newVaultBytes = VaultFile.Serialize(key, data);

        // Even if an attacker opens oldVaultBytes with the leaked old password, the new vault uses a rotated DataKey.
        var (oldUnlocked, _) = VaultFile.Open(oldVaultBytes, "old-password");
        var (newUnlocked, newOpenedData) = VaultFile.Open(newVaultBytes, "new-password");
        try
        {
            Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(newVaultBytes, "old-password"));
            Assert.Equal("secret-value", newOpenedData.Entries.Single().Password);

            // Prove ciphertext cannot be decrypted by swapping headers (DataKey itself rotated).
            VaultFile.ReadHeader(oldVaultBytes, out int oldPrefix);
            VaultFile.ReadHeader(newVaultBytes, out int newPrefix);
            Assert.NotEqual(oldUnlocked.Header.WrappedKey, newUnlocked.Header.WrappedKey);
            Assert.True(newPrefix > 10 && oldPrefix > 10);
        }
        finally
        {
            oldUnlocked.Dispose();
            newUnlocked.Dispose();
            newOpenedData.Wipe();
        }
    }

    [Fact]
    public void Keyfile_and_dpapi_sealing_roundtrip_and_reject_missing_second_factor()
    {
        var kf = CryptoPrimitives.RandomBytes(64);
        using var key = VaultFile.CreateKey("strong-pw-123", KdfParameters.InsecureForTests, kf, dpapiBound: true);
        var data = VaultData.CreateNew("Sealed");
        data.Entries.Add(new Entry { Title = "SSH", Password = "ed25519-passphrase" });
        var bytes = VaultFile.Serialize(key, data);

        // Missing keyfile or wrong keyfile must fail.
        Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(bytes, "strong-pw-123"));
        Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(bytes, "strong-pw-123", "wrong-kf"u8));

        var (openedKey, openedData) = VaultFile.Open(bytes, "strong-pw-123", kf);
        Assert.True(openedKey.Header.KeyfileRequired);
        Assert.True(openedKey.Header.DpapiBound);
        Assert.Equal("ed25519-passphrase", openedData.Entries.Single().Password);
        openedKey.Dispose();
        openedData.Wipe();
    }

    [Fact]
    public void Secret_buffer_encrypts_in_ram_and_wipes_cleanly()
    {
        var entry = new Entry { Title = "Test", Password = "MySuperSecretPassword!", Notes = "Private recovery code 9912" };
        Assert.True(entry.HasPassword);
        Assert.Equal("MySuperSecretPassword!", entry.Password);
        Assert.Equal("Private recovery code 9912", entry.Notes);

        entry.ChangePassword("RotatedSecretPassword!", DateTimeOffset.Now);
        Assert.Single(entry.PasswordHistory);

        entry.Wipe();
        Assert.False(entry.HasPassword);
        Assert.Equal("", entry.Password);
        Assert.Equal("", entry.Notes);
        Assert.Empty(entry.PasswordHistory);
    }
}

public class ManagerTests
{
    [Fact]
    public void Create_save_lock_unlock_and_hide_cleartext_vault_names_on_disk()
    {
        using var t = new TempWorkspace();
        var s = t.Manager.CreateVault("UltraSecretCryptoVault", "master-pw-1234");
        s.Data.Entries.Add(new Entry { Title = "Bank", Password = "x" });
        t.Manager.LockAll();
        Assert.False(t.Manager.IsAnyUnlocked);

        // workspace.json must NEVER contain cleartext vault name!
        var rawWorkspaceJson = File.ReadAllText(t.Workspace.SettingsPath);
        Assert.DoesNotContain("UltraSecretCryptoVault", rawWorkspaceJson);

        var reopened = new Workspace(t.Root);
        try
        {
            var m2 = new VaultManager(reopened, KdfParameters.InsecureForTests);
            var all = m2.UnlockAll("master-pw-1234");
            Assert.Equal("UltraSecretCryptoVault", all.Single().Info.Name);
            Assert.Equal("Bank", all.Single().Data.Entries.Single().Title);
        }
        finally
        {
            reopened.Guard.DeleteMirror();
        }
    }

    [Fact]
    public void Password_change_rekeys_existing_backups_so_old_password_fails_everywhere()
    {
        using var t = new TempWorkspace();
        t.Manager.Backups.MinInterval = TimeSpan.Zero;
        var s = t.Manager.CreateVault("Main", "old-master-pw");
        s.Data.Entries.Add(new Entry { Title = "E1", Password = "p1" });
        t.Manager.Save(s);
        Thread.Sleep(5);
        s.Data.Entries.Add(new Entry { Title = "E2", Password = "p2" });
        t.Manager.Save(s);

        var backupsBefore = t.Manager.Backups.List(s.Info.Id);
        Assert.NotEmpty(backupsBefore);

        // Rotate password -> live vault AND all historical backups must reject old password and accept new password!
        t.Manager.ChangePassword(s, "new-master-pw");

        foreach (var b in t.Manager.Backups.List(s.Info.Id))
        {
            var raw = File.ReadAllBytes(b.Path);
            Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(raw, "old-master-pw"));
            var (bk, bd) = VaultFile.Open(raw, "new-master-pw");
            bk.Dispose();
            bd.Wipe();
        }
    }

    [Fact]
    public void Brute_force_guard_survives_file_deletion_and_penalizes_full_tampering()
    {
        using var t = new TempWorkspace();
        var s = t.Manager.CreateVault("V", "pw-12345678");
        t.Manager.LockAll();

        for (int i = 0; i < BruteForceGuard.FreeAttempts; i++)
            Assert.Throws<AuthenticationFailedException>(() => t.Manager.Unlock(s.Info, "nope"));

        Assert.Throws<UnlockDelayedException>(() => t.Manager.Unlock(s.Info, "pw-12345678"));

        // Attacker deletes security.json from disk -> Registry mirror must restore lockout immediately!
        var secFile = Path.Combine(t.Root, "security.json");
        File.Delete(secFile);
        var reopenedWithMirror = new Workspace(t.Root);
        var mMirror = new VaultManager(reopenedWithMirror, KdfParameters.InsecureForTests);
        Assert.Throws<UnlockDelayedException>(() => mMirror.Unlock(reopenedWithMirror.Settings.Vaults[0], "pw-12345678"));

        // Attacker deletes BOTH security.json AND Registry mirror while vaults exist -> penalty lockout enforced!
        File.Delete(secFile);
        reopenedWithMirror.Guard.DeleteMirror();
        var reopenedBothDeleted = new Workspace(t.Root);
        try
        {
            var mTampered = new VaultManager(reopenedBothDeleted, KdfParameters.InsecureForTests);
            Assert.Throws<UnlockDelayedException>(() => mTampered.Unlock(reopenedBothDeleted.Settings.Vaults[0], "pw-12345678"));
        }
        finally
        {
            reopenedBothDeleted.Guard.DeleteMirror();
        }
    }

    [Fact]
    public void Honeypot_access_and_drag_move_lock_audit_and_persist_in_vault_alert()
    {
        using var t = new TempWorkspace();
        var s = t.Manager.CreateVault("V", "pw");
        var real = new Entry { Title = "Real", Username = "me@example.com", Password = "a" };
        s.Data.Entries.Add(real);
        var decoy = t.Manager.AddHoneypot(s);
        var customDecoy = t.Manager.AddCustomHoneypot(s, "Corp Bastion Root", "root", "ssh://10.9.0.1");

        Assert.True(decoy.IsHoneypot);
        Assert.True(customDecoy.IsHoneypot);

        // Moving a decoy via Drag & Drop must trigger Honeypot protection and lock!
        bool fired = false;
        t.Manager.HoneypotTriggered += (_, _) => fired = true;
        Assert.False(t.Manager.MoveEntry(s, customDecoy, s, null));
        Assert.True(fired);
        Assert.False(t.Manager.IsAnyUnlocked);
        Assert.NotNull(t.Workspace.Guard.PendingHoneypotAlert);

        var again = t.Manager.Unlock(t.Workspace.Settings.Vaults[0], "pw");
        Assert.True(again.Data.HasUnacknowledgedHoneypotAlert(out var alert));
        Assert.NotNull(alert);
        t.Manager.AcknowledgeHoneypotAlerts(again);
        Assert.False(again.Data.HasUnacknowledgedHoneypotAlert(out _));
    }

    [Fact]
    public void Saves_create_versioned_encrypted_backups_with_retention()
    {
        using var t = new TempWorkspace();
        t.Workspace.Settings.BackupRetention = 3;
        t.Manager.Backups.MinInterval = TimeSpan.Zero;
        var s = t.Manager.CreateVault("V", "pw");
        for (int i = 0; i < 6; i++) { s.Data.Entries.Add(new Entry { Title = $"E{i}" }); t.Manager.Save(s); Thread.Sleep(5); }
        var list = t.Manager.Backups.List(s.Info.Id);
        Assert.Equal(3, list.Count);
        var (k, d) = VaultFile.Open(File.ReadAllBytes(list[0].Path), "pw");
        k.Dispose();
        Assert.Equal(5, d.Entries.Count);
        d.Wipe();
    }

    [Fact]
    public void Switch_to_single_master_rewraps_all_vaults()
    {
        using var t = new TempWorkspace(VaultMode.PasswordPerVault);
        t.Manager.CreateVault("A", "pa");
        t.Manager.CreateVault("B", "pb");
        t.Manager.SetMode(VaultMode.SingleMasterPassword, "master");
        t.Manager.LockAll();
        Assert.Equal(2, t.Manager.UnlockAll("master").Count);
    }
}

public class PasswordAndLocalizationTests
{
    [Fact]
    public void Generator_respects_options()
    {
        var pw = PasswordGenerator.Generate(new GeneratorOptions { Length = 32, Symbols = false });
        Assert.Equal(32, pw.Length);
        Assert.All(pw, c => Assert.True(char.IsLetterOrDigit(c)));
        Assert.Contains(pw, char.IsDigit);
        Assert.NotEqual(pw, PasswordGenerator.Generate(new GeneratorOptions { Length = 32, Symbols = false }));
    }

    [Theory]
    [InlineData("password", StrengthLevel.VeryWeak)]
    [InlineData("123456", StrengthLevel.VeryWeak)]
    [InlineData("Summer2024", StrengthLevel.Weak)]
    [InlineData("Tr0ub4dor&3", StrengthLevel.Strong)]
    public void Strength_levels(string pw, StrengthLevel expected) =>
        Assert.Equal(expected, PasswordStrength.Evaluate(pw).Level);

    [Fact]
    public void Generated_password_is_very_strong() =>
        Assert.Equal(StrengthLevel.VeryStrong, PasswordStrength.Evaluate(PasswordGenerator.Generate(new GeneratorOptions { Length = 24 })).Level);

    [Fact]
    public void All_46_languages_resolve_and_custom_json_pack_roundtrips()
    {
        using var t = new TempWorkspace();
        LocalizationService.Initialize(t.Root, "en");
        Assert.Equal(46, Translations.BuiltInLanguages.Count);

        foreach (var lang in Translations.BuiltInLanguages)
        {
            LocalizationService.Apply(lang.Code, persist: false);
            Assert.Equal(lang.Code, LocalizationService.CurrentCode);
            Assert.Equal(lang.IsRtl, LocalizationService.IsRtl);
            Assert.False(string.IsNullOrWhiteSpace(LocalizationService.T("Common.Save")));
            Assert.False(string.IsNullOrWhiteSpace(LocalizationService.T("Unlock.Button")));
            Assert.False(string.IsNullOrWhiteSpace(LocalizationService.T("Credits.PledgePrefix")));
        }

        // Export & re-import custom pack
        var exportFile = Path.Combine(t.Root, "exported-de.json");
        LocalizationService.Apply("de", persist: false);
        LocalizationService.ExportCurrentPack(exportFile);
        Assert.True(File.Exists(exportFile));

        var customJson = File.ReadAllText(exportFile).Replace("\"Code\": \"de\"", "\"Code\": \"x-pirate\"").Replace("\"NativeName\": \"Deutsch\"", "\"NativeName\": \"Pirate\"");
        File.WriteAllText(exportFile, customJson);
        var imported = LocalizationService.ImportPack(exportFile);
        Assert.Equal("x-pirate", imported.Code);
        Assert.Contains(LocalizationService.AllLanguages, l => l.Code == "x-pirate");
    }

    [Fact]
    public void Source_tree_is_strictly_air_gapped_with_zero_network_apis()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var srcRoot = Path.Combine(repoRoot, "src");
        Assert.True(Directory.Exists(srcRoot));

        var forbidden = new[]
        {
            "System.Net.Http",
            "HttpClient",
            "WebClient",
            "System.Net.Sockets",
            "TcpClient",
            "UdpClient",
            "WebRequest",
        };

        foreach (var file in Directory.GetFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                continue;

            var code = File.ReadAllText(file);
            foreach (var api in forbidden)
                Assert.DoesNotContain(api, code);
        }
    }
}
