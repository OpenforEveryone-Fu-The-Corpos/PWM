// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

namespace Pwm.Core.Crypto;

/// <summary>Argon2id cost parameters. Stored (non-secret, GCM-authenticated) in each vault header.</summary>
public sealed record KdfParameters
{
    public string Algorithm { get; init; } = "argon2id";

    /// <summary>Memory cost in KiB (default 256 MiB for strong GPU resistance).</summary>
    public int MemoryKiB { get; init; } = 256 * 1024;

    public int Iterations { get; init; } = 4;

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
