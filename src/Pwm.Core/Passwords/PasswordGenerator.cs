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

namespace Pwm.Core.Passwords;

public sealed record GeneratorOptions
{
    public int Length { get; init; } = 20;
    public bool Lowercase { get; init; } = true;
    public bool Uppercase { get; init; } = true;
    public bool Digits { get; init; } = true;
    public bool Symbols { get; init; } = true;
    /// <summary>Exclude look-alike characters such as I, l, 1, O, 0.</summary>
    public bool ExcludeAmbiguous { get; init; } = true;
    public string SymbolSet { get; init; } = "!@#$%^&*()-_=+[]{};:,.?/";
}

/// <summary>Cryptographically secure password generator (uniform, rejection-sampled via RandomNumberGenerator).</summary>
public static class PasswordGenerator
{
    private const string Lower = "abcdefghijklmnopqrstuvwxyz";
    private const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Digit = "0123456789";
    private const string Ambiguous = "Il1O0o|`'\"";

    public static string Generate(GeneratorOptions o)
    {
        var sets = new List<string>();
        if (o.Lowercase) sets.Add(Lower);
        if (o.Uppercase) sets.Add(Upper);
        if (o.Digits) sets.Add(Digit);
        if (o.Symbols && o.SymbolSet.Length > 0) sets.Add(o.SymbolSet);
        if (sets.Count == 0) throw new ArgumentException("Select at least one character set.");
        if (o.ExcludeAmbiguous) sets = sets.Select(s => new string(s.Where(c => !Ambiguous.Contains(c)).ToArray())).ToList();
        if (o.Length < sets.Count || o.Length > 1024) throw new ArgumentOutOfRangeException(nameof(o), "Invalid length.");

        var all = string.Concat(sets);
        var chars = new char[o.Length];
        // Guarantee at least one character from each selected set, then fill the rest uniformly.
        for (int i = 0; i < sets.Count; i++) chars[i] = sets[i][RandomNumberGenerator.GetInt32(sets[i].Length)];
        for (int i = sets.Count; i < chars.Length; i++) chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        // Fisher-Yates shuffle so the guaranteed characters are not at fixed positions.
        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        var result = new string(chars);
        Array.Clear(chars);
        return result;
    }

    /// <summary>Diceware-style passphrase from a built-in English word list.</summary>
    public static string GeneratePassphrase(int words = 5, string separator = "-", bool capitalize = true, bool addNumber = true)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < words; i++)
        {
            if (i > 0) sb.Append(separator);
            var w = WordList.Words[RandomNumberGenerator.GetInt32(WordList.Words.Length)];
            sb.Append(capitalize ? char.ToUpperInvariant(w[0]) + w[1..] : w);
        }
        if (addNumber) sb.Append(separator).Append(RandomNumberGenerator.GetInt32(10, 100));
        return sb.ToString();
    }
}
