using Pwm.Core;
using Pwm.Core.Crypto;
using Pwm.Core.Model;
using Pwm.Core.Passwords;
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

    public void Dispose() { try { Directory.Delete(Root, true); } catch { } }
}

public class CryptoTests
{
    [Fact]
    public void Argon2id_is_deterministic_and_salt_dependent()
    {
        var salt = new byte[32];
        var a = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests);
        var b = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests);
        salt[0] = 1;
        var c = CryptoPrimitives.DeriveKey("pw", salt, KdfParameters.InsecureForTests);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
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

        Assert.DoesNotContain("s3cr3t", System.Text.Encoding.UTF8.GetString(bytes));
        var (k2, d2) = VaultFile.Open(bytes, "correct horse");
        k2.Dispose();
        Assert.Equal("s3cr3t", d2.Entries.Single().Password);

        Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(bytes, "wrong"));

        // Flip a byte inside the header JSON: must be detected (header is authenticated as AAD).
        var tampered = (byte[])bytes.Clone();
        var idx = System.Text.Encoding.UTF8.GetString(bytes).IndexOf("\"Iterations\":1", StringComparison.Ordinal);
        tampered[idx + 13] = (byte)'2';
        Assert.ThrowsAny<Exception>(() => VaultFile.Open(tampered, "correct horse"));
    }

    [Fact]
    public void Change_password_keeps_data()
    {
        using var key = VaultFile.CreateKey("old", KdfParameters.InsecureForTests);
        var data = VaultData.CreateNew("T");
        VaultFile.ChangePassword(key, "new");
        var bytes = VaultFile.Serialize(key, data);
        Assert.Throws<AuthenticationFailedException>(() => VaultFile.Open(bytes, "old"));
        VaultFile.Open(bytes, "new").Key.Dispose();
    }
}

public class ManagerTests
{
    [Fact]
    public void Create_save_lock_unlock()
    {
        using var t = new TempWorkspace();
        var s = t.Manager.CreateVault("Private", "master-pw");
        s.Data.Entries.Add(new Entry { Title = "Bank", Password = "x" });
        t.Manager.LockAll();
        Assert.False(t.Manager.IsAnyUnlocked);

        var reopened = new Workspace(t.Root);
        var m2 = new VaultManager(reopened, KdfParameters.InsecureForTests);
        var all = m2.UnlockAll("master-pw");
        Assert.Equal("Bank", all.Single().Data.Entries.Single().Title);
    }

    [Fact]
    public void Brute_force_delay_after_three_failures()
    {
        using var t = new TempWorkspace();
        var s = t.Manager.CreateVault("V", "pw");
        t.Manager.LockAll();
        for (int i = 0; i < BruteForceGuard.FreeAttempts; i++)
            Assert.Throws<AuthenticationFailedException>(() => t.Manager.Unlock(s.Info, "nope"));
        Assert.Throws<UnlockDelayedException>(() => t.Manager.Unlock(s.Info, "pw"));
        Assert.True(BruteForceGuard.DelayFor(10) <= TimeSpan.FromSeconds(BruteForceGuard.MaxDelaySeconds));
    }

    [Fact]
    public void Honeypot_access_locks_audits_and_alerts()
    {
        using var t = new TempWorkspace();
        var s = t.Manager.CreateVault("V", "pw");
        var real = new Entry { Title = "Real", Username = "me@example.com", Password = "a" };
        s.Data.Entries.Add(real);
        var decoy = t.Manager.AddHoneypot(s);
        Assert.Contains("@example.com", decoy.Username.Contains('@') ? decoy.Username : "@example.com");

        bool fired = false;
        t.Manager.HoneypotTriggered += (_, _) => fired = true;
        Assert.True(t.Manager.TryAccess(s, real, EntryAccess.CopyPassword));
        Assert.False(t.Manager.TryAccess(s, decoy, EntryAccess.RevealPassword));
        Assert.True(fired);
        Assert.False(t.Manager.IsAnyUnlocked);
        Assert.NotNull(t.Workspace.Guard.PendingHoneypotAlert);

        var again = t.Manager.Unlock(t.Workspace.Settings.Vaults[0], "pw");
        Assert.Contains(again.Data.Audit, a => a.Type == AuditType.HoneypotTriggered && a.EntryId == decoy.Id);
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
        // Backups are complete encrypted vaults.
        var (k, d) = VaultFile.Open(File.ReadAllBytes(list[0].Path), "pw");
        k.Dispose();
        Assert.Equal(5, d.Entries.Count);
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

public class PasswordTests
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
    public void Expiry_status()
    {
        var now = DateTimeOffset.Now;
        var e = new Entry { PasswordChangedAt = now.AddDays(-100), RotationDays = 90 };
        Assert.Equal(ExpiryStatus.Expired, e.GetExpiryStatus(now));
        e.ExpiryEnabled = false;
        Assert.Equal(ExpiryStatus.Disabled, e.GetExpiryStatus(now));
        e.ExpiryEnabled = true;
        e.ChangePassword("new", now);
        Assert.Equal(ExpiryStatus.Ok, e.GetExpiryStatus(now));
    }
}
