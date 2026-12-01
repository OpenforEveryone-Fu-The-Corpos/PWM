using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace Pwm.Core.Crypto;

/// <summary>Thin, auditable wrappers around Argon2id and AES-256-GCM.</summary>
public static class CryptoPrimitives
{
    public const int KeySize = 32;     // AES-256
    public const int NonceSize = 12;   // 96-bit GCM nonce
    public const int TagSize = 16;     // 128-bit GCM tag
    public const int SaltSize = 32;

    public static byte[] RandomBytes(int count) => RandomNumberGenerator.GetBytes(count);

    /// <summary>Derives a 256-bit key from a password with Argon2id.</summary>
    public static byte[] DeriveKey(string password, byte[] salt, KdfParameters p)
    {
        p.Validate();
        byte[] pwd = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC));
        try
        {
            using var argon = new Argon2id(pwd)
            {
                Salt = salt,
                MemorySize = p.MemoryKiB,
                Iterations = p.Iterations,
                DegreeOfParallelism = p.Parallelism,
            };
            return argon.GetBytes(KeySize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pwd);
        }
    }

    /// <summary>Encrypts with AES-256-GCM. Output layout: nonce | tag | ciphertext.</summary>
    public static byte[] Encrypt(byte[] key, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        var output = new byte[NonceSize + TagSize + plaintext.Length];
        var nonce = output.AsSpan(0, NonceSize);
        var tag = output.AsSpan(NonceSize, TagSize);
        var cipher = output.AsSpan(NonceSize + TagSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, cipher, tag, associatedData);
        return output;
    }

    /// <summary>Decrypts nonce | tag | ciphertext. Throws <see cref="AuthenticationFailedException"/> on tampering or wrong key.</summary>
    public static byte[] Decrypt(byte[] key, ReadOnlySpan<byte> blob, ReadOnlySpan<byte> associatedData)
    {
        if (blob.Length < NonceSize + TagSize) throw new VaultFormatException("Encrypted blob too short.");
        var nonce = blob[..NonceSize];
        var tag = blob.Slice(NonceSize, TagSize);
        var cipher = blob[(NonceSize + TagSize)..];
        var plain = new byte[cipher.Length];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain, associatedData);
            return plain;
        }
        catch (CryptographicException)
        {
            CryptographicOperations.ZeroMemory(plain);
            throw new AuthenticationFailedException();
        }
    }
}

public class VaultFormatException(string message) : Exception(message);

public class AuthenticationFailedException()
    : Exception("Wrong password or the vault file has been tampered with.");
