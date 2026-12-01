// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

namespace Pwm.Core.Passwords;

public enum StrengthLevel { VeryWeak, Weak, Fair, Strong, VeryStrong }

public sealed record StrengthResult(double EntropyBits, StrengthLevel Level, IReadOnlyList<string> Warnings)
{
    /// <summary>0..100 for a progress bar.</summary>
    public int Percent => (int)Math.Clamp(EntropyBits / 128.0 * 100.0, 0, 100);

    public string Label => Level switch
    {
        StrengthLevel.VeryWeak => "Very weak",
        StrengthLevel.Weak => "Weak",
        StrengthLevel.Fair => "Fair",
        StrengthLevel.Strong => "Strong",
        _ => "Very strong",
    };

    /// <summary>Recommended rotation interval: weaker passwords should be rotated sooner.</summary>
    public int RecommendedRotationDays => Level switch
    {
        StrengthLevel.VeryWeak or StrengthLevel.Weak => 30,
        StrengthLevel.Fair => 60,
        StrengthLevel.Strong => 90,
        _ => 180,
    };
}

/// <summary>
/// Offline strength estimator: character-pool entropy, reduced for common passwords,
/// repeated characters, keyboard/alphabet sequences and dates.
/// </summary>
public static class PasswordStrength
{
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "passwort", "123456", "12345678", "123456789", "qwerty", "qwertz", "abc123", "111111", "letmein",
        "welcome", "willkommen", "admin", "iloveyou", "monkey", "dragon", "football", "master", "hallo", "sommer",
        "winter", "geheim", "login", "princess", "sunshine", "shadow", "superman", "trustno1", "baseball", "starwars",
    };

    private static readonly string[] Sequences =
    {
        "abcdefghijklmnopqrstuvwxyz", "0123456789", "qwertyuiop", "asdfghjkl", "yxcvbnm", "zxcvbnm", "qwertzuiop",
    };

    public static StrengthResult Evaluate(string? password)
    {
        var warnings = new List<string>();
        if (string.IsNullOrEmpty(password)) return new StrengthResult(0, StrengthLevel.VeryWeak, new[] { "Password is empty." });

        int pool = 0;
        if (password.Any(char.IsLower)) pool += 26;
        if (password.Any(char.IsUpper)) pool += 26;
        if (password.Any(char.IsDigit)) pool += 10;
        if (password.Any(c => !char.IsLetterOrDigit(c) && c < 128)) pool += 33;
        if (password.Any(c => c >= 128)) pool += 100;

        double bitsPerChar = Math.Log2(Math.Max(pool, 1));
        double effectiveLength = password.Length;

        // Penalize repeated characters (aaaa) and sequences (abcd, 1234, qwer).
        int penalty = 0;
        // Only runs of 3+ identical characters ("aaa") count; a single double letter is normal.
        for (int i = 2; i < password.Length; i++)
            if (password[i] == password[i - 1] && password[i] == password[i - 2]) penalty++;
        var lower = password.ToLowerInvariant();
        foreach (var seq in Sequences)
        {
            int len = LongestSequenceMatch(lower, seq);
            if (len >= 3)
            {
                penalty += len - 1;
                warnings.Add("Contains a keyboard or alphabet sequence.");
            }
        }
        if (penalty > 0 && password.Length > 1 && !warnings.Contains("Contains a keyboard or alphabet sequence."))
            warnings.Add("Contains repeated characters.");
        // A year is easy to guess: count it as roughly one token instead of four characters.
        if (System.Text.RegularExpressions.Regex.IsMatch(password, @"(19|20)\d{2}")) penalty += 4;
        effectiveLength = Math.Max(1, effectiveLength - penalty * 0.75);

        double bits = bitsPerChar * effectiveLength;

        if (Common.Contains(password) || Common.Any(c => lower.Contains(c) && c.Length >= Math.Max(4, password.Length - 3)))
        {
            bits = Math.Min(bits, 10);
            warnings.Add("Very common password.");
        }
        if (System.Text.RegularExpressions.Regex.IsMatch(password, @"(19|20)\d{2}"))
            warnings.Add("Contains what looks like a year.");
        if (password.Length < 12) warnings.Add("Use at least 12 characters.");

        var level = bits switch
        {
            < 28 => StrengthLevel.VeryWeak,
            < 45 => StrengthLevel.Weak,
            < 64 => StrengthLevel.Fair,
            < 90 => StrengthLevel.Strong,
            _ => StrengthLevel.VeryStrong,
        };
        return new StrengthResult(Math.Round(bits, 1), level, warnings.Distinct().ToList());
    }

    private static int LongestSequenceMatch(string text, string seq)
    {
        var reversed = new string(seq.Reverse().ToArray());
        for (int len = seq.Length; len >= 3; len--)
            for (int s = 0; s + len <= seq.Length; s++)
                if (text.Contains(seq.Substring(s, len)) || text.Contains(reversed.Substring(s, len)))
                    return len;
        return 0;
    }
}
