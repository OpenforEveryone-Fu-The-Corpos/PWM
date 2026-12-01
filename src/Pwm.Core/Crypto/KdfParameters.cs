namespace Pwm.Core.Crypto;

/// <summary>Argon2id cost parameters. Stored (non-secret) in each vault header.</summary>
public sealed record KdfParameters
{
    public string Algorithm { get; init; } = "argon2id";

    /// <summary>Memory cost in KiB (default 64 MiB).</summary>
    public int MemoryKiB { get; init; } = 64 * 1024;

    public int Iterations { get; init; } = 3;

    public int Parallelism { get; init; } = 4;

    public static KdfParameters Default => new();

    /// <summary>Cheap parameters for unit tests only. Never use for real vaults.</summary>
    public static KdfParameters InsecureForTests => new() { MemoryKiB = 1024, Iterations = 1, Parallelism = 1 };

    public void Validate()
    {
        if (Algorithm != "argon2id") throw new VaultFormatException($"Unsupported KDF '{Algorithm}'.");
        if (MemoryKiB < 1024 || MemoryKiB > 4 * 1024 * 1024) throw new VaultFormatException("KDF memory cost out of range.");
        if (Iterations < 1 || Iterations > 100) throw new VaultFormatException("KDF iteration count out of range.");
        if (Parallelism < 1 || Parallelism > 64) throw new VaultFormatException("KDF parallelism out of range.");
    }
}
