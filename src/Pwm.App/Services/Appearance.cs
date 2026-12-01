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
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;

namespace Pwm.App.Services;

/// <summary>Colour tokens of a theme. Every token is user-editable; tints/hover shades are derived.</summary>
public sealed class ThemeColors
{
    public string Bg0 { get; set; } = "#0F1114";        // grid, inputs, sidebar
    public string Bg1 { get; set; } = "#15181D";        // window background
    public string Bg2 { get; set; } = "#1B1F25";        // cards, headers
    public string Bg3 { get; set; } = "#232830";        // buttons
    public string Bg4 { get; set; } = "#2C323C";        // hover, tracks
    public string Line { get; set; } = "#2A2F37";
    public string LineStrong { get; set; } = "#3A414C";
    public string Text { get; set; } = "#E7EAEE";
    public string TextDim { get; set; } = "#9BA4AF";
    public string TextMuted { get; set; } = "#646D78";
    public string Accent { get; set; } = "#34D399";
    public string OnAccent { get; set; } = "#07140E";   // text on accent-coloured buttons
    public string Danger { get; set; } = "#FF6B6B";
    public string Warning { get; set; } = "#FFB547";

    public ThemeColors Clone() => (ThemeColors)MemberwiseClone();

    /// <summary>Token name → display label, in the order shown in the editor.</summary>
    public static readonly (string Key, string Label)[] Tokens =
    {
        ("Bg1", "Window background"), ("Bg0", "Grid / input background"), ("Bg2", "Cards and headers"),
        ("Bg3", "Buttons"), ("Bg4", "Hover and tracks"), ("Line", "Lines"), ("LineStrong", "Borders"),
        ("Text", "Text"), ("TextDim", "Secondary text"), ("TextMuted", "Muted text"),
        ("Accent", "Accent"), ("OnAccent", "Text on accent"), ("Danger", "Danger / errors"), ("Warning", "Warnings"),
    };

    public string Get(string key) => (string)typeof(ThemeColors).GetProperty(key)!.GetValue(this)!;
    public void Set(string key, string value) => typeof(ThemeColors).GetProperty(key)!.SetValue(this, value);
}

public enum GridLinesMode { All, Horizontal, Vertical, None }

/// <summary>Everything the user can customise about the look. Stored (non-secret) in appearance.json.</summary>
public sealed class AppearanceSettings
{
    public string TemplateName { get; set; } = "Emerald Dark";
    public ThemeColors Colors { get; set; } = new();
    public string UiFont { get; set; } = "Segoe UI";
    public double UiFontSize { get; set; } = 13;
    public string MonoFont { get; set; } = "Cascadia Mono, Consolas";
    public double CornerRadius { get; set; } = 0;
    public double UiScale { get; set; } = 1.0;
    public double GridRowHeight { get; set; } = 30;
    public GridLinesMode GridLines { get; set; } = GridLinesMode.All;
    public bool AlternatingRows { get; set; } = true;
    public bool BoldTitles { get; set; } = true;
    public bool ShowStatusBar { get; set; } = true;
    public bool ShowCategoryCounts { get; set; } = true;
    public bool AccentStripe { get; set; } = true;
    public double SidebarWidth { get; set; } = 270;
    public string DateFormat { get; set; } = "yyyy-MM-dd";
    public string MaskCharacters { get; set; } = "••••••••••";
    public List<string> HiddenColumns { get; set; } = new();

    public AppearanceSettings Clone()
    {
        var json = JsonSerializer.Serialize(this, ThemeService.Json);
        return JsonSerializer.Deserialize<AppearanceSettings>(json, ThemeService.Json)!;
    }
}

/// <summary>A named theme template (colours plus optional look settings).</summary>
public sealed record ThemeTemplate(string Name, bool IsDark, ThemeColors Colors, bool BuiltIn = true);

/// <summary>Applies appearance settings to the running app (live) and persists them.</summary>
public static class ThemeService
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private static string _root = "";
    public static AppearanceSettings Current { get; private set; } = new();
    public static ScaleTransform Scale { get; } = new(1, 1);
    public static event Action? Changed;

    public static string SettingsPath => Path.Combine(_root, "appearance.json");
    public static string TemplateFolder => Path.Combine(_root, "themes");

    public static void Load(string root)
    {
        _root = root;
        try
        {
            if (File.Exists(SettingsPath))
                Current = JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(SettingsPath), Json) ?? new();
        }
        catch (JsonException) { Current = new(); }
        Apply(Current);
    }

    public static void Save()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Current, Json));
    }

    // ---------------- templates ----------------

    public static IReadOnlyList<ThemeTemplate> BuiltInTemplates { get; } = new List<ThemeTemplate>
    {
        new("Emerald Dark", true, new ThemeColors()),
        new("Midnight Blue", true, new ThemeColors
        {
            Bg0 = "#0B1020", Bg1 = "#10172A", Bg2 = "#161F36", Bg3 = "#1D2742", Bg4 = "#26324F", Line = "#1F2A44", LineStrong = "#33415F",
            Text = "#E6EBF5", TextDim = "#98A3BD", TextMuted = "#5F6B86", Accent = "#5B9DFF", OnAccent = "#06101F", Danger = "#FF6B7A", Warning = "#FFC15E",
        }),
        new("Graphite Amber", true, new ThemeColors
        {
            Bg0 = "#121212", Bg1 = "#181818", Bg2 = "#1F1F1F", Bg3 = "#272727", Bg4 = "#323232", Line = "#2B2B2B", LineStrong = "#3D3D3D",
            Text = "#EDEDED", TextDim = "#A8A8A8", TextMuted = "#6E6E6E", Accent = "#F5A524", OnAccent = "#1A1000", Danger = "#FF6464", Warning = "#FFD166",
        }),
        new("Violet Night", true, new ThemeColors
        {
            Bg0 = "#13111C", Bg1 = "#1A1726", Bg2 = "#221E31", Bg3 = "#2A253C", Bg4 = "#352F4B", Line = "#2C2740", LineStrong = "#433B5E",
            Text = "#ECE8F7", TextDim = "#A9A1C4", TextMuted = "#6E668A", Accent = "#B48CFF", OnAccent = "#170B2E", Danger = "#FF6E91", Warning = "#FFC86B",
        }),
        new("Arctic", true, new ThemeColors
        {
            Bg0 = "#20242D", Bg1 = "#272C36", Bg2 = "#2E3440", Bg3 = "#363D4B", Bg4 = "#404858", Line = "#353C4A", LineStrong = "#4A5366",
            Text = "#ECEFF4", TextDim = "#B3BCCB", TextMuted = "#7A8499", Accent = "#88C0D0", OnAccent = "#0F1E24", Danger = "#E57B83", Warning = "#EBCB8B",
        }),
        new("Crimson", true, new ThemeColors
        {
            Bg0 = "#110D0E", Bg1 = "#171213", Bg2 = "#1F1819", Bg3 = "#281F21", Bg4 = "#33282A", Line = "#2B2224", LineStrong = "#433336",
            Text = "#F2E9EA", TextDim = "#B9A6A9", TextMuted = "#7A6669", Accent = "#F0506E", OnAccent = "#1F0409", Danger = "#FF8A5C", Warning = "#FFC857",
        }),
        new("Terminal", true, new ThemeColors
        {
            Bg0 = "#000000", Bg1 = "#050805", Bg2 = "#0A110A", Bg3 = "#0F1A0F", Bg4 = "#172617", Line = "#123012", LineStrong = "#1E4A1E",
            Text = "#C8FFC8", TextDim = "#7FD47F", TextMuted = "#4C8A4C", Accent = "#39FF14", OnAccent = "#001A00", Danger = "#FF4040", Warning = "#FFE040",
        }),
        new("High Contrast", true, new ThemeColors
        {
            Bg0 = "#000000", Bg1 = "#000000", Bg2 = "#0A0A0A", Bg3 = "#141414", Bg4 = "#262626", Line = "#5A5A5A", LineStrong = "#FFFFFF",
            Text = "#FFFFFF", TextDim = "#E0E0E0", TextMuted = "#BDBDBD", Accent = "#FFE600", OnAccent = "#000000", Danger = "#FF4D4D", Warning = "#FFA500",
        }),
        new("Paper Light", false, new ThemeColors
        {
            Bg0 = "#FFFFFF", Bg1 = "#F6F7F9", Bg2 = "#EEF0F3", Bg3 = "#E6E9ED", Bg4 = "#D9DDE3", Line = "#E1E4E8", LineStrong = "#C9CED6",
            Text = "#1B1F24", TextDim = "#57606A", TextMuted = "#8C959F", Accent = "#1F883D", OnAccent = "#FFFFFF", Danger = "#CF222E", Warning = "#9A6700",
        }),
        new("Office Light", false, new ThemeColors
        {
            Bg0 = "#FFFFFF", Bg1 = "#F3F3F3", Bg2 = "#EAEAEA", Bg3 = "#E1E1E1", Bg4 = "#D4D4D4", Line = "#DADADA", LineStrong = "#BDBDBD",
            Text = "#1E1E1E", TextDim = "#555555", TextMuted = "#8A8A8A", Accent = "#217346", OnAccent = "#FFFFFF", Danger = "#C42B1C", Warning = "#9D5D00",
        }),
        new("Sand Light", false, new ThemeColors
        {
            Bg0 = "#FFFDF8", Bg1 = "#F7F2E8", Bg2 = "#EFE8DA", Bg3 = "#E7DECC", Bg4 = "#DACFB8", Line = "#E4DCCB", LineStrong = "#CBBFA6",
            Text = "#2B2620", TextDim = "#6B6153", TextMuted = "#9A8E7C", Accent = "#B5532A", OnAccent = "#FFFFFF", Danger = "#B42318", Warning = "#8A5A00",
        }),
    };

    public static List<ThemeTemplate> CustomTemplates()
    {
        var list = new List<ThemeTemplate>();
        if (!Directory.Exists(TemplateFolder)) return list;
        foreach (var f in Directory.GetFiles(TemplateFolder, "*.json"))
        {
            try
            {
                var s = JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(f), Json);
                if (s != null) list.Add(new ThemeTemplate(Path.GetFileNameWithoutExtension(f), IsDark(s.Colors), s.Colors, BuiltIn: false));
            }
            catch (JsonException) { }
        }
        return list;
    }

    public static void SaveCustomTemplate(string name, AppearanceSettings s)
    {
        Directory.CreateDirectory(TemplateFolder);
        var safe = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim();
        if (safe.Length == 0) safe = "My theme";
        var copy = s.Clone();
        copy.TemplateName = safe;
        File.WriteAllText(Path.Combine(TemplateFolder, safe + ".json"), JsonSerializer.Serialize(copy, Json));
    }

    public static void DeleteCustomTemplate(string name)
    {
        var p = Path.Combine(TemplateFolder, name + ".json");
        if (File.Exists(p)) File.Delete(p);
    }

    public static AppearanceSettings? LoadCustomTemplate(string name)
    {
        var p = Path.Combine(TemplateFolder, name + ".json");
        return File.Exists(p) ? JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(p), Json) : null;
    }

    public static void Export(string path, AppearanceSettings s) => File.WriteAllText(path, JsonSerializer.Serialize(s, Json));

    public static AppearanceSettings Import(string path) =>
        JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("Not a PWM theme file.");

    // ---------------- apply ----------------

    public static bool IsDark(ThemeColors c) => Luminance(Parse(c.Bg1, Colors.Black)) < 0.5;

    public static void Apply(AppearanceSettings s)
    {
        Current = s;
        var r = Application.Current.Resources;
        var c = s.Colors;
        Color P(string hex, Color fallback) => Parse(hex, fallback);

        var bg0 = P(c.Bg0, Color.FromRgb(0x0F, 0x11, 0x14));
        var bg1 = P(c.Bg1, Color.FromRgb(0x15, 0x18, 0x1D));
        var text = P(c.Text, Colors.White);
        var accent = P(c.Accent, Color.FromRgb(0x34, 0xD3, 0x99));
        var danger = P(c.Danger, Colors.IndianRed);
        var warning = P(c.Warning, Colors.Orange);
        bool dark = Luminance(bg1) < 0.5;

        void B(string key, Color col) { var b = new SolidColorBrush(col); b.Freeze(); r[key] = b; }
        B("Bg0", bg0);
        B("Bg1", bg1);
        B("Bg2", P(c.Bg2, bg1));
        B("Bg3", P(c.Bg3, bg1));
        B("Bg4", P(c.Bg4, bg1));
        B("Line", P(c.Line, bg1));
        B("LineStrong", P(c.LineStrong, bg1));
        B("Text", text);
        B("TextDim", P(c.TextDim, text));
        B("TextMuted", P(c.TextMuted, text));
        B("Accent", accent);
        B("OnAccent", P(c.OnAccent, dark ? Colors.Black : Colors.White));
        B("Danger", danger);
        B("Warning", warning);
        // derived shades
        B("AccentHover", Mix(accent, dark ? Colors.White : Colors.Black, 0.18));
        B("AccentDeep", Mix(bg0, accent, 0.45));
        B("AccentTint", Mix(bg0, accent, dark ? 0.16 : 0.12));
        B("DangerTint", Mix(bg0, danger, 0.16));
        B("WarningTint", Mix(bg0, warning, 0.16));
        B("RowAlt", s.AlternatingRows ? Mix(bg0, text, dark ? 0.025 : 0.035) : bg0);
        // legacy aliases
        B("AccentLight", Mix(bg0, accent, dark ? 0.16 : 0.12));
        B("Border", P(c.Line, bg1));
        B("Header", bg1);
        // system colours used by default templates
        r[SystemColors.HighlightBrushKey] = r["AccentTint"];
        r[SystemColors.HighlightTextBrushKey] = r["Text"];
        r[SystemColors.InactiveSelectionHighlightBrushKey] = r["Bg4"];
        r[SystemColors.InactiveSelectionHighlightTextBrushKey] = r["Text"];
        r[SystemColors.ControlTextBrushKey] = r["Text"];
        r[SystemColors.WindowBrushKey] = r["Bg1"];
        r[SystemColors.ControlBrushKey] = r["Bg2"];
        r[SystemColors.GrayTextBrushKey] = r["TextMuted"];

        r["UiFont"] = SafeFont(s.UiFont, "Segoe UI");
        r["Mono"] = SafeFont(s.MonoFont, "Consolas");
        r["UiFontSize"] = Math.Clamp(s.UiFontSize, 9, 24);
        r["GridRowHeight"] = Math.Clamp(s.GridRowHeight, 18, 60);
        var rad = Math.Clamp(s.CornerRadius, 0, 16);
        r["Radius"] = new CornerRadius(rad);
        r["RadiusSmall"] = new CornerRadius(Math.Round(rad / 2));
        r["StripeHeight"] = s.AccentStripe ? 3.0 : 0.0;
        r["TitleWeight"] = s.BoldTitles ? FontWeights.SemiBold : FontWeights.Normal;
        var scale = Math.Clamp(s.UiScale, 0.7, 2.0);
        Scale.ScaleX = scale;
        Scale.ScaleY = scale;

        foreach (Window w in Application.Current.Windows) WindowTheme.Apply(w);
        Changed?.Invoke();
    }

    private static FontFamily SafeFont(string name, string fallback) =>
        string.IsNullOrWhiteSpace(name) ? new FontFamily(fallback) : new FontFamily(name + ", " + fallback);

    public static Color Parse(string? hex, Color fallback)
    {
        try { return hex != null && ColorConverter.ConvertFromString(hex.Trim()) is Color col ? col : fallback; }
        catch (FormatException) { return fallback; }
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

    public static double Luminance(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
}
