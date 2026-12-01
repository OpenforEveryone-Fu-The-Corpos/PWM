// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Pwm.Core.Security;

namespace Pwm.Core.Storage;

/// <summary>
/// Persistent failed-unlock counter with exponential back-off and honeypot alert persistence.
/// Sealed with Windows DPAPI (CurrentUser) and mirrored into HKCU so deleting or tampering with
/// <c>security.json</c> cannot reset failed attempts or erase a pending honeypot alert.
/// </summary>
public sealed class BruteForceGuard
{
    public const int FreeAttempts = 3;
    public const int MaxDelaySeconds = 300;

    private const string SealedMagic = "PWMS1:";
    private const string RegistryKeyPath = @"Software\StudioDLLusion\PWM\GuardState";

    private readonly string _path;
    private readonly byte[] _entropy;
    private readonly string _regValueName;
    private readonly Dictionary<string, State> _states;
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _sync = new();

    public sealed class State
    {
        public int Failures { get; set; }
        public DateTimeOffset LastFailure { get; set; }
        public DateTimeOffset? LastHoneypotAlert { get; set; }
    }

    public BruteForceGuard(string path, Func<DateTimeOffset>? clock = null, bool hasExistingVaults = false)
    {
        _path = path;
        _clock = clock ?? (() => DateTimeOffset.Now);
        var normalized = Path.GetFullPath(path).ToUpperInvariant();
        _entropy = SHA256.HashData(Encoding.UTF8.GetBytes("PWM-Guard-v1|" + normalized));
        _regValueName = Convert.ToHexString(_entropy.AsSpan(0, 16));

        _states = LoadInitialState(hasExistingVaults);
    }

    private Dictionary<string, State> LoadInitialState(bool hasExistingVaults)
    {
        var fromFile = TryLoadFromFile(_path, out bool fileExisted, out bool fileCorrupt);
        var fromReg = TryLoadFromRegistry();

        if (fileCorrupt)
            return PenaltyState();

        if (fromFile != null && fromReg != null)
            return MergeStates(fromFile, fromReg);

        if (fromFile != null)
        {
            SaveToRegistry(SerializeSealed(fromFile));
            return fromFile;
        }

        if (fromReg != null)
        {
            // security.json was deleted while registry mirror survived -> restore immediately!
            WriteFileRaw(SerializeSealed(fromReg));
            return fromReg;
        }

        // Neither file nor registry state exists, yet vaults already exist on disk -> treat missing guard file as tampering.
        if (!fileExisted && hasExistingVaults)
        {
            var penalty = PenaltyState();
            PersistInternal(penalty);
            return penalty;
        }

        var empty = new Dictionary<string, State>();
        if (hasExistingVaults) PersistInternal(empty);
        return empty;
    }

    private Dictionary<string, State> PenaltyState() =>
        new() { ["*"] = new State { Failures = FreeAttempts + 4, LastFailure = _clock() } };

    private static Dictionary<string, State> MergeStates(Dictionary<string, State> a, Dictionary<string, State> b)
    {
        var merged = new Dictionary<string, State>(a);
        foreach (var (k, sb) in b)
        {
            if (!merged.TryGetValue(k, out var sa))
            {
                merged[k] = sb;
                continue;
            }
            if (sb.Failures > sa.Failures) sa.Failures = sb.Failures;
            if (sb.LastFailure > sa.LastFailure) sa.LastFailure = sb.LastFailure;
            if (sb.LastHoneypotAlert is { } hb && (sa.LastHoneypotAlert == null || hb > sa.LastHoneypotAlert))
                sa.LastHoneypotAlert = hb;
        }
        return merged;
    }

    private Dictionary<string, State>? TryLoadFromFile(string path, out bool existed, out bool corrupt)
    {
        existed = File.Exists(path);
        corrupt = false;
        if (!existed) return null;
        try
        {
            var text = File.ReadAllText(path).Trim();
            return DeserializeSealedOrLegacy(text);
        }
        catch
        {
            corrupt = true;
            return null;
        }
    }

    private Dictionary<string, State>? TryLoadFromRegistry()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return null;
        try
        {
            using var rk = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, writable: false);
            if (rk?.GetValue(_regValueName) is string raw && !string.IsNullOrWhiteSpace(raw))
                return DeserializeSealedOrLegacy(raw);
        }
        catch { }
        return null;
    }

    private Dictionary<string, State> DeserializeSealedOrLegacy(string text)
    {
        if (text.StartsWith(SealedMagic, StringComparison.Ordinal))
        {
            var cipher = Convert.FromBase64String(text[SealedMagic.Length..]);
            var jsonBytes = WindowsSecurity.DpapiUnprotect(cipher, _entropy);
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, State>>(jsonBytes)
                       ?? throw new JsonException("Null guard state.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(jsonBytes);
            }
        }
        // Upgrade legacy plaintext JSON seamlessly.
        return JsonSerializer.Deserialize<Dictionary<string, State>>(text)
               ?? throw new JsonException("Null guard state.");
    }

    private string SerializeSealed(Dictionary<string, State> states)
    {
        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(states);
        try
        {
            var protectedBytes = WindowsSecurity.DpapiProtect(jsonBytes, _entropy);
            return SealedMagic + Convert.ToBase64String(protectedBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(jsonBytes);
        }
    }

    public static TimeSpan DelayFor(int failures) =>
        failures < FreeAttempts
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds(Math.Min(MaxDelaySeconds, Math.Pow(2, failures - FreeAttempts + 1)));

    private State Get(string key) => _states.TryGetValue(key, out var s) ? s : _states[key] = new State();

    /// <summary>Time remaining before another attempt is allowed for this key (vault id or "master").</summary>
    public TimeSpan RemainingLockout(string key)
    {
        lock (_sync)
        {
            var until = DateTimeOffset.MinValue;
            if (_states.TryGetValue(key, out var s)) until = s.LastFailure + DelayFor(s.Failures);
            if (_states.TryGetValue("*", out var g) && g.LastFailure + DelayFor(g.Failures) > until)
                until = g.LastFailure + DelayFor(g.Failures);
            var rest = until - _clock();
            return rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
        }
    }

    public int Failures(string key)
    {
        lock (_sync) return _states.TryGetValue(key, out var s) ? s.Failures : 0;
    }

    public void EnsureInitialized()
    {
        lock (_sync) PersistInternal(_states);
    }

    public void RecordFailure(string key)
    {
        lock (_sync)
        {
            var s = Get(key);
            s.Failures++;
            s.LastFailure = _clock();
            PersistInternal(_states);
        }
    }

    public void RecordSuccess(string key)
    {
        lock (_sync)
        {
            _states.Remove(key);
            _states.Remove("*");
            PersistInternal(_states);
        }
    }

    /// <summary>Remembers that a honeypot fired so the lock screen can warn before the next unlock.</summary>
    public void RecordHoneypotAlert()
    {
        lock (_sync)
        {
            Get("honeypot").LastHoneypotAlert = _clock();
            PersistInternal(_states);
        }
    }

    public DateTimeOffset? PendingHoneypotAlert
    {
        get { lock (_sync) return _states.TryGetValue("honeypot", out var s) ? s.LastHoneypotAlert : null; }
    }

    public void ClearHoneypotAlert()
    {
        lock (_sync)
        {
            _states.Remove("honeypot");
            PersistInternal(_states);
        }
    }

    /// <summary>Removes registry mirror (used by test cleanup and explicit workspace reset).</summary>
    public void DeleteMirror()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;
        try
        {
            using var rk = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, writable: true);
            rk?.DeleteValue(_regValueName, throwOnMissingValue: false);
        }
        catch { }
    }

    private void PersistInternal(Dictionary<string, State> states)
    {
        var sealedPayload = SerializeSealed(states);
        WriteFileRaw(sealedPayload);
        SaveToRegistry(sealedPayload);
    }

    private void WriteFileRaw(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, _path, overwrite: true);
    }

    private void SaveToRegistry(string content)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;
        try
        {
            using var rk = Registry.CurrentUser.CreateSubKey(RegistryKeyPath, writable: true);
            rk?.SetValue(_regValueName, content, RegistryValueKind.String);
        }
        catch { }
    }
}
