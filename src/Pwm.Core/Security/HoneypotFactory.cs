using System.Security.Cryptography;
using Pwm.Core.Model;
using Pwm.Core.Passwords;

namespace Pwm.Core.Security;

/// <summary>
/// Creates decoy entries that blend in with the user's real data: same categories, a username style
/// copied from existing entries, realistic titles and generated passwords. The honeypot flag is stored
/// only inside the encrypted payload, so neither the UI nor the file reveals which entries are decoys.
/// </summary>
public static class HoneypotFactory
{
    private static readonly (string Title, string Url, string Category)[] Templates =
    {
        ("Backup NAS (admin)", "https://192.168.1.20:5001", "Work"),
        ("AWS root account", "https://console.aws.amazon.com", "Work"),
        ("Crypto wallet recovery", "", "Banking"),
        ("Online banking (old account)", "https://banking.example-bank.de", "Banking"),
        ("Router admin", "http://192.168.0.1", "General"),
        ("VPN – company", "https://vpn.corp.local", "Work"),
        ("PayPal (business)", "https://www.paypal.com", "Banking"),
        ("Server root SSH", "ssh://10.0.0.5", "Work"),
        ("Email – private (old)", "https://mail.example.org", "Email"),
        ("Tax portal", "https://www.elster.de", "General"),
    };

    public static Entry Create(VaultData vault)
    {
        var used = vault.Entries.Select(e => e.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidates = Templates.Where(t => !used.Contains(t.Title)).ToArray();
        if (candidates.Length == 0) candidates = Templates;
        var t = candidates[RandomNumberGenerator.GetInt32(candidates.Length)];

        var category = vault.Categories.FirstOrDefault(c => c.Name.Equals(t.Category, StringComparison.OrdinalIgnoreCase))
                       ?? vault.Categories.FirstOrDefault();

        // Look like a real entry: back-dated creation time, plausible password age.
        var created = DateTimeOffset.Now.AddDays(-RandomNumberGenerator.GetInt32(60, 700));
        var changed = created.AddDays(RandomNumberGenerator.GetInt32(0, 50));
        return new Entry
        {
            Title = t.Title,
            Url = t.Url,
            CategoryId = category?.Id,
            Username = GuessUsername(vault),
            Password = PasswordGenerator.Generate(new GeneratorOptions { Length = RandomNumberGenerator.GetInt32(14, 22) }),
            CreatedAt = created,
            ModifiedAt = changed,
            PasswordChangedAt = changed,
            RotationDays = vault.DefaultRotationDays,
            IsHoneypot = true,
        };
    }

    private static string GuessUsername(VaultData vault)
    {
        var emails = vault.Entries.Where(e => !e.IsHoneypot && e.Username.Contains('@')).Select(e => e.Username).ToList();
        if (emails.Count > 0)
        {
            var sample = emails[RandomNumberGenerator.GetInt32(emails.Count)];
            var local = sample[..sample.IndexOf('@')];
            var domain = sample[(sample.IndexOf('@') + 1)..];
            string[] variants = { "admin", local, local + ".backup", "root", local + RandomNumberGenerator.GetInt32(1, 99) };
            var v = variants[RandomNumberGenerator.GetInt32(variants.Length)];
            return v is "admin" or "root" ? v : $"{v}@{domain}";
        }
        string[] fallback = { "admin", "root", "administrator", "backup" };
        return fallback[RandomNumberGenerator.GetInt32(fallback.Length)];
    }
}
