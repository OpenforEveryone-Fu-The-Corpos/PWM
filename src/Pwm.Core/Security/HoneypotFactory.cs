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
using Pwm.Core.Model;
using Pwm.Core.Passwords;

namespace Pwm.Core.Security;

/// <summary>
/// Creates realistic decoy entries that blend seamlessly with real vault data without relying on a small
/// fixed list of recognizable titles. Combines randomized providers, environments, realistic local/remote
/// endpoints, user-matching username styles, and varied password lengths, and supports custom decoys.
/// </summary>
public static class HoneypotFactory
{
    private static readonly (string Prefix, string[] Variants, string UrlPattern, string Category)[] Blueprints =
    {
        ("NAS Storage", new[] { "Synology DSM", "TrueNAS Core", "Backup Array", "Home Media NAS", "Qnap Admin" }, "https://192.168.{0}.{1}:5001", "Work"),
        ("Cloud Console", new[] { "AWS Production", "Azure Tenant", "Hetzner Cloud", "Cloudflare DNS", "DigitalOcean Droplet" }, "https://console.{2}", "Work"),
        ("Primary Banking", new[] { "Direct Giro", "Savings & Depot", " Tagesgeld", "Visa Card Portal", "Main Checking" }, "https://online.{2}", "Banking"),
        ("Payment Account", new[] { "PayPal Checkout", "Stripe Dashboard", "SEPA Clearing", "Wise Multi-Currency", "Revolut Vault" }, "https://dashboard.{2}", "Banking"),
        ("Network Gateway", new[] { "Fritz!Box Router", "UniFi Controller", "OPNsense Firewall", "WireGuard Gateway", "MikroTik Core" }, "https://10.0.{0}.{1}", "General"),
        ("SSHBastion", new[] { "Prod Jumpbox", "Linux Root", "Docker Host", "Backup Node", "KVM Hypervisor" }, "ssh://10.{0}.{1}.{3}:22", "Work"),
        ("Mailbox", new[] { "Proton Mail", "Posteo Recovery", "Fastmail Account", "Domain Postmaster", "Archive IMAP" }, "https://mail.{2}", "Email"),
        ("Developer Account", new[] { "GitHub Token", "GitLab Runner", "NuGet Signing", "Container Registry", "CI Secrets" }, "https://git.{2}", "Work"),
        ("Civic & Tax", new[] { "ELSTER Portal", "eID Bund", "Health Insurance", "Pension Account", "Municipal Service" }, "https://portal.{2}", "General"),
        ("Social & Community", new[] { "Discord Main", "Signal Backup", "Matrix Homeserver", "Mastodon Instance", "Reddit Account" }, "https://app.{2}", "Social"),
    };

    private static readonly string[] Domains =
    {
        "internal.lan", "corp-net.de", "cloud-ops.eu", "secure-login.de", "home-lab.local",
        "services-eu.org", "vault-host.net", "infra-node.io", "postfach-dienst.de"
    };

    private static readonly string[] Suffixes =
    {
        "", "", "", " (2FA)", " – Main", " (Admin)", " – Backup", " [Prod]", " (Old)"
    };

    public static Entry Create(VaultData vault)
    {
        var existingTitles = vault.Entries.Select(e => e.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);

        string title = "";
        string url = "";
        string categoryName = "General";

        for (int attempt = 0; attempt < 24; attempt++)
        {
            var bp = Blueprints[RandomNumberGenerator.GetInt32(Blueprints.Length)];
            var variant = bp.Variants[RandomNumberGenerator.GetInt32(bp.Variants.Length)].Trim();
            var suffix = Suffixes[RandomNumberGenerator.GetInt32(Suffixes.Length)];
            var candidateTitle = suffix.Length > 0 ? $"{variant}{suffix}" : variant;

            if (!existingTitles.Contains(candidateTitle) || attempt == 23)
            {
                title = candidateTitle;
                var domain = ExtractVaultDomain(vault) ?? Domains[RandomNumberGenerator.GetInt32(Domains.Length)];
                url = string.Format(
                    bp.UrlPattern,
                    RandomNumberGenerator.GetInt32(1, 20),
                    RandomNumberGenerator.GetInt32(2, 240),
                    domain,
                    RandomNumberGenerator.GetInt32(10, 99));
                categoryName = bp.Category;
                break;
            }
        }

        var category = vault.Categories.FirstOrDefault(c => c.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase))
                       ?? vault.Categories[RandomNumberGenerator.GetInt32(Math.Max(1, vault.Categories.Count))];

        var created = DateTimeOffset.Now.AddDays(-RandomNumberGenerator.GetInt32(35, 680));
        var changed = created.AddDays(RandomNumberGenerator.GetInt32(0, 45));
        if (changed > DateTimeOffset.Now) changed = DateTimeOffset.Now.AddDays(-RandomNumberGenerator.GetInt32(1, 15));

        return new Entry
        {
            Title = title,
            Url = url,
            CategoryId = category?.Id,
            Username = GuessUsername(vault),
            Password = PasswordGenerator.Generate(new GeneratorOptions { Length = RandomNumberGenerator.GetInt32(16, 28) }),
            Notes = RandomNote(),
            CreatedAt = created,
            ModifiedAt = changed,
            PasswordChangedAt = changed,
            RotationDays = vault.DefaultRotationDays,
            IsHoneypot = true,
        };
    }

    public static Entry CreateCustom(VaultData vault, string title, string username, string url = "", Guid? categoryId = null)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Decoy title required.");
        var created = DateTimeOffset.Now.AddDays(-RandomNumberGenerator.GetInt32(20, 300));
        return new Entry
        {
            Title = title.Trim(),
            Username = string.IsNullOrWhiteSpace(username) ? GuessUsername(vault) : username.Trim(),
            Url = url.Trim(),
            CategoryId = categoryId ?? vault.Categories.FirstOrDefault()?.Id,
            Password = PasswordGenerator.Generate(new GeneratorOptions { Length = RandomNumberGenerator.GetInt32(18, 26) }),
            CreatedAt = created,
            ModifiedAt = created,
            PasswordChangedAt = created,
            RotationDays = vault.DefaultRotationDays,
            IsHoneypot = true,
        };
    }

    private static string? ExtractVaultDomain(VaultData vault)
    {
        var emails = vault.Entries
            .Where(e => !e.IsHoneypot && e.Username.Contains('@'))
            .Select(e => e.Username[(e.Username.IndexOf('@') + 1)..].Trim())
            .Where(d => d.Length > 3)
            .ToList();
        return emails.Count > 0 && RandomNumberGenerator.GetInt32(2) == 0
            ? emails[RandomNumberGenerator.GetInt32(emails.Count)]
            : null;
    }

    private static string RandomNote()
    {
        string[] notes =
        {
            "", "", "",
            "Hardware token kept in desk drawer.",
            "Recovery codes archived offline.",
            "Primary account – do not share.",
            "Updated after annual security audit.",
        };
        return notes[RandomNumberGenerator.GetInt32(notes.Length)];
    }

    private static string GuessUsername(VaultData vault)
    {
        var emails = vault.Entries.Where(e => !e.IsHoneypot && e.Username.Contains('@')).Select(e => e.Username).ToList();
        if (emails.Count > 0)
        {
            var sample = emails[RandomNumberGenerator.GetInt32(emails.Count)];
            var local = sample[..sample.IndexOf('@')];
            var domain = sample[(sample.IndexOf('@') + 1)..];
            string[] variants = { local, local + ".sec", local + ".ops", "admin@" + domain, local + RandomNumberGenerator.GetInt32(2, 99) };
            var v = variants[RandomNumberGenerator.GetInt32(variants.Length)];
            return v.Contains('@') ? v : $"{v}@{domain}";
        }
        string[] fallback = { "admin", "sysadmin", "ops-lead", "vault.owner" };
        return fallback[RandomNumberGenerator.GetInt32(fallback.Length)];
    }
}
