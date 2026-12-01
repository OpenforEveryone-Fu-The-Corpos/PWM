// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace Pwm.App.Services;

public sealed record LanguageMeta(string Code, string NativeName, string EnglishName, bool IsRtl = false, bool IsCustom = false)
{
    public string DisplayLabel => NativeName == EnglishName ? NativeName : $"{NativeName}  ·  {EnglishName}";
}

/// <summary>
/// Offline 46-language localization engine with live WPF DynamicResource updates, RTL flow direction,
/// and custom JSON language pack export/import.
/// </summary>
public static class LocalizationService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private static string _root = "";
    private static Dictionary<string, string> _active = new(Translations.English);
    private static readonly Dictionary<string, (LanguageMeta Meta, Dictionary<string, string> Strings)> _customPacks = new(StringComparer.OrdinalIgnoreCase);

    public static string CurrentCode { get; private set; } = "en";
    public static bool IsRtl { get; private set; }
    public static event Action? Changed;

    public static IReadOnlyList<LanguageMeta> AllLanguages =>
        Translations.BuiltInLanguages.Concat(_customPacks.Values.Select(c => c.Meta)).ToList();

    public static LanguageMeta CurrentLanguage =>
        AllLanguages.FirstOrDefault(l => l.Code.Equals(CurrentCode, StringComparison.OrdinalIgnoreCase))
        ?? Translations.BuiltInLanguages[1]; // English fallback

    public static string CustomFolder => Path.Combine(_root, "languages");

    public static void Initialize(string workspaceRoot, string? savedLanguageCode)
    {
        _root = workspaceRoot;
        LoadCustomPacks();

        var initial = string.IsNullOrWhiteSpace(savedLanguageCode)
            ? DetectSystemLanguage()
            : NormalizeCode(savedLanguageCode);

        Apply(initial, persist: false);
    }

    public static string DetectSystemLanguage()
    {
        var ui = CultureInfo.CurrentUICulture;
        return NormalizeCode(ui.Name);
    }

    public static string NormalizeCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "en";
        var trimmed = raw.Trim();
        var exact = AllLanguages.FirstOrDefault(l => l.Code.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact.Code;

        if (trimmed.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed.Contains("TW", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.Contains("HK", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.Contains("Hant", StringComparison.OrdinalIgnoreCase)
                ? "zh-TW"
                : "zh-CN";
        }

        var prefix = trimmed.Split('-', '_')[0];
        var byPrefix = AllLanguages.FirstOrDefault(l => l.Code.Equals(prefix, StringComparison.OrdinalIgnoreCase));
        return byPrefix?.Code ?? "en";
    }

    public static void Apply(string code, bool persist = true)
    {
        var normalized = NormalizeCode(code);
        CurrentCode = normalized;

        var merged = new Dictionary<string, string>(Translations.English);
        if (_customPacks.TryGetValue(normalized, out var custom))
        {
            foreach (var (k, v) in custom.Strings)
                if (!string.IsNullOrEmpty(v)) merged[k] = v;
            IsRtl = custom.Meta.IsRtl;
        }
        else
        {
            if (Translations.GetLanguageOverlay(normalized) is { } overlay)
            {
                foreach (var (k, v) in overlay)
                    if (!string.IsNullOrEmpty(v)) merged[k] = v;
            }
            IsRtl = Translations.BuiltInLanguages.FirstOrDefault(l => l.Code == normalized)?.IsRtl ?? false;
        }

        _active = merged;

        if (Application.Current != null)
        {
            var res = Application.Current.Resources;
            foreach (var (k, v) in _active)
                res["Loc." + k] = v;
        }

        if (persist && App.Manager != null)
        {
            App.Manager.Workspace.Settings.Language = normalized;
            App.Manager.Workspace.Save();
        }

        WindowTheme.RefreshAllWindows();
        Changed?.Invoke();
    }

    public static string T(string key) =>
        _active.TryGetValue(key, out var val) ? val :
        Translations.English.TryGetValue(key, out var fallback) ? fallback : key;

    public static string F(string key, params object[] args)
    {
        var pattern = T(key);
        try { return string.Format(pattern, args); }
        catch { return pattern; }
    }

    public static void ExportCurrentPack(string filePath)
    {
        var meta = CurrentLanguage;
        var payload = new CustomLanguageFile
        {
            Code = meta.Code,
            NativeName = meta.NativeName,
            EnglishName = meta.EnglishName,
            IsRtl = meta.IsRtl,
            Strings = new Dictionary<string, string>(_active),
        };
        File.WriteAllText(filePath, JsonSerializer.Serialize(payload, JsonOpts));
    }

    public static LanguageMeta ImportPack(string filePath)
    {
        var raw = File.ReadAllText(filePath);
        var pack = JsonSerializer.Deserialize<CustomLanguageFile>(raw, JsonOpts)
                   ?? throw new InvalidDataException("Invalid language JSON.");
        if (string.IsNullOrWhiteSpace(pack.Code) || string.IsNullOrWhiteSpace(pack.NativeName))
            throw new InvalidDataException("Language pack must specify Code and NativeName.");

        Directory.CreateDirectory(CustomFolder);
        var safeFile = string.Concat(pack.Code.Where(c => char.IsLetterOrDigit(c) || c == '-'));
        if (string.IsNullOrEmpty(safeFile)) safeFile = "custom";
        var dest = Path.Combine(CustomFolder, safeFile + ".json");
        File.WriteAllText(dest, JsonSerializer.Serialize(pack, JsonOpts));

        var meta = new LanguageMeta(pack.Code.Trim(), pack.NativeName.Trim(),
            string.IsNullOrWhiteSpace(pack.EnglishName) ? pack.NativeName.Trim() : pack.EnglishName.Trim(),
            pack.IsRtl, IsCustom: true);
        _customPacks[meta.Code] = (meta, pack.Strings ?? new());
        Apply(meta.Code, persist: true);
        return meta;
    }

    private static void LoadCustomPacks()
    {
        _customPacks.Clear();
        if (string.IsNullOrEmpty(_root) || !Directory.Exists(CustomFolder)) return;
        foreach (var file in Directory.GetFiles(CustomFolder, "*.json"))
        {
            try
            {
                var pack = JsonSerializer.Deserialize<CustomLanguageFile>(File.ReadAllText(file), JsonOpts);
                if (pack == null || string.IsNullOrWhiteSpace(pack.Code) || string.IsNullOrWhiteSpace(pack.NativeName))
                    continue;
                var meta = new LanguageMeta(pack.Code.Trim(), pack.NativeName.Trim(),
                    string.IsNullOrWhiteSpace(pack.EnglishName) ? pack.NativeName.Trim() : pack.EnglishName.Trim(),
                    pack.IsRtl, IsCustom: true);
                _customPacks[meta.Code] = (meta, pack.Strings ?? new());
            }
            catch { }
        }
    }

    private sealed class CustomLanguageFile
    {
        public string Code { get; set; } = "custom";
        public string NativeName { get; set; } = "Custom";
        public string EnglishName { get; set; } = "Custom";
        public bool IsRtl { get; set; }
        public Dictionary<string, string> Strings { get; set; } = new();
    }
}
