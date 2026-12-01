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
using Pwm.Core.Crypto;

namespace Pwm.Core.Security;

/// <summary>
/// Ephemeral in-memory encrypted secret container. Keeps passwords and notes encrypted in RAM with a
/// per-value random 256-bit AES-GCM key so plaintext strings do not sit persistently on the managed heap,
/// and cryptographically zeroes both key and ciphertext bytes immediately upon vault lock.
/// </summary>
public sealed class SecretBuffer : IDisposable
{
    private byte[]? _ephemeralKey;
    private byte[]? _ciphertext;
    private int _charLength;

    public int CharLength => _charLength;
    public bool IsEmpty => _charLength == 0;

    public void Set(string? secret)
    {
        Wipe();
        if (string.IsNullOrEmpty(secret)) return;

        int maxBytes = Encoding.UTF8.GetMaxByteCount(secret.Length);
        var utf8 = new byte[maxBytes];
        try
        {
            int written = Encoding.UTF8.GetBytes(secret.AsSpan(), utf8);
            _ephemeralKey = CryptoPrimitives.RandomBytes(CryptoPrimitives.KeySize);
            _ciphertext = CryptoPrimitives.Encrypt(_ephemeralKey, utf8.AsSpan(0, written), ReadOnlySpan<byte>.Empty);
            _charLength = secret.Length;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(utf8);
        }
    }

    public string Reveal()
    {
        if (_ephemeralKey == null || _ciphertext == null || _charLength == 0)
            return "";

        var plain = CryptoPrimitives.Decrypt(_ephemeralKey, _ciphertext, ReadOnlySpan<byte>.Empty);
        try
        {
            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    /// <summary>Zeroes the ephemeral key and ciphertext bytes in-place.</summary>
    public void Wipe()
    {
        if (_ephemeralKey != null)
        {
            CryptographicOperations.ZeroMemory(_ephemeralKey);
            _ephemeralKey = null;
        }
        if (_ciphertext != null)
        {
            CryptographicOperations.ZeroMemory(_ciphertext);
            _ciphertext = null;
        }
        _charLength = 0;
    }

    public void Dispose() => Wipe();
}
