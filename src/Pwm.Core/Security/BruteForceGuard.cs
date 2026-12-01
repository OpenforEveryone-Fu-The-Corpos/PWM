using System.Text.Json;

namespace Pwm.Core.Storage;

/// <summary>
/// Persistent failed-unlock counter with exponential back-off. This slows down guessing through the UI;
/// offline attacks against the file itself are slowed by the Argon2id cost instead. Thread-safe.
/// </summary>
public sealed class BruteForceGuard
{
    public const int FreeAttempts = 3;
    public const int MaxDelaySeconds = 300;

    private readonly string _path;
    private readonly Dictionary<string, State> _states;
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _sync = new();

    public sealed class State
    {
        public int Failures { get; set; }
        public DateTimeOffset LastFailure { get; set; }
        public DateTimeOffset? LastHoneypotAlert { get; set; }
    }

    public BruteForceGuard(string path, Func<DateTimeOffset>? clock = null)
    {
        _path = path;
        _clock = clock ?? (() => DateTimeOffset.Now);
        try
        {
            _states = File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<string, State>>(File.ReadAllText(path)) ?? new()
                : new();
        }
        catch (JsonException)
        {
            // A corrupted/tampered file must not reset to "no failures": start with a full delay.
            _states = new() { ["*"] = new State { Failures = FreeAttempts + 4, LastFailure = _clock() } };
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

    public void RecordFailure(string key)
    {
        lock (_sync)
        {
            var s = Get(key);
            s.Failures++;
            s.LastFailure = _clock();
            Persist();
        }
    }

    public void RecordSuccess(string key)
    {
        lock (_sync)
        {
            _states.Remove(key);
            _states.Remove("*");
            Persist();
        }
    }

    /// <summary>Remembers that a honeypot fired so the lock screen can warn before the next unlock.</summary>
    public void RecordHoneypotAlert()
    {
        lock (_sync)
        {
            Get("honeypot").LastHoneypotAlert = _clock();
            Persist();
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
            Persist();
        }
    }

    private void Persist()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_states));
        File.Move(tmp, _path, overwrite: true);
    }
}
