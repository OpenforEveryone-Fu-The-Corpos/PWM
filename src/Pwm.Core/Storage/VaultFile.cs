using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pwm.Core.Crypto;
using Pwm.Core.Model;

namespace Pwm.Core.Storage;

/// <summary>
/// On-disk vault format (.pwv):
/// <code>
///   "PWMV" | u16 format version | u32 header length | header JSON | payload
///   header  = { vaultId, kdf params, salt, wrappedKey }   (plaintext, authenticated)
///   payload = AES-256-GCM(dataKey, vault JSON, AAD = everything before the payload)
///   wrappedKey = AES-256-GCM(Argon2id(password, salt), dataKey, AAD = vaultId)
/// </code>
/// A random 256-bit data key encrypts the content; the password only wraps that key, so changing
/// the password does not require re-encrypting entries, and tampering with any header byte
/// (including KDF parameters) is detected.
/// </summary>
public static class VaultFile
{
    private static readonly byte[] Magic = "PWMV"u8.ToArray();
    public const ushort FormatVersion = 1;

    internal static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public sealed class Header
    {
        public Guid VaultId { get; set; }
        public KdfParameters Kdf { get; set; } = KdfParameters.Default;
        public string Salt { get; set; } = "";
        public string WrappedKey { get; set; } = "";
    }

    /// <summary>Key material for an unlocked vault. Zero it with <see cref="Dispose"/> on lock.</summary>
    public sealed class UnlockedKey : IDisposable
    {
        internal UnlockedKey(Header header, byte[] dataKey) { Header = header; DataKey = dataKey; }
        public Header Header { get; private set; }
        internal byte[] DataKey { get; }
        internal void ReplaceHeader(Header h) => Header = h;
        public void Dispose() => CryptographicOperations.ZeroMemory(DataKey);
    }

    public static UnlockedKey CreateKey(string password, KdfParameters? kdf = null)
    {
        var header = new Header { VaultId = Guid.NewGuid(), Kdf = kdf ?? KdfParameters.Default };
        var dataKey = CryptoPrimitives.RandomBytes(CryptoPrimitives.KeySize);
        WrapKey(header, password, dataKey);
        return new UnlockedKey(header, dataKey);
    }

    /// <summary>Re-wraps the existing data key under a new password (new salt).</summary>
    public static void ChangePassword(UnlockedKey key, string newPassword, KdfParameters? kdf = null)
    {
        var header = new Header { VaultId = key.Header.VaultId, Kdf = kdf ?? key.Header.Kdf };
        WrapKey(header, newPassword, key.DataKey);
        key.ReplaceHeader(header);
    }

    private static void WrapKey(Header header, string password, byte[] dataKey)
    {
        var salt = CryptoPrimitives.RandomBytes(CryptoPrimitives.SaltSize);
        var kek = CryptoPrimitives.DeriveKey(password, salt, header.Kdf);
        try
        {
            header.Salt = Convert.ToBase64String(salt);
            header.WrappedKey = Convert.ToBase64String(CryptoPrimitives.Encrypt(kek, dataKey, header.VaultId.ToByteArray()));
        }
        finally { CryptographicOperations.ZeroMemory(kek); }
    }

    /// <summary>Checks a password against an unlocked vault's key slot (used for re-authentication).</summary>
    public static bool VerifyPassword(UnlockedKey key, string password)
    {
        var h = key.Header;
        var kek = CryptoPrimitives.DeriveKey(password, Convert.FromBase64String(h.Salt), h.Kdf);
        try
        {
            var dk = CryptoPrimitives.Decrypt(kek, Convert.FromBase64String(h.WrappedKey), h.VaultId.ToByteArray());
            var ok = CryptographicOperations.FixedTimeEquals(dk, key.DataKey);
            CryptographicOperations.ZeroMemory(dk);
            return ok;
        }
        catch (AuthenticationFailedException) { return false; }
        finally { CryptographicOperations.ZeroMemory(kek); }
    }

    public static byte[] Serialize(UnlockedKey key, VaultData data)
    {
        var headerBytes = JsonSerializer.SerializeToUtf8Bytes(key.Header, Json);
        var prefix = new byte[Magic.Length + 2 + 4 + headerBytes.Length];
        Magic.CopyTo(prefix, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(prefix.AsSpan(4), FormatVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix.AsSpan(6), (uint)headerBytes.Length);
        headerBytes.CopyTo(prefix, 10);

        var plain = JsonSerializer.SerializeToUtf8Bytes(data, Json);
        try
        {
            var payload = CryptoPrimitives.Encrypt(key.DataKey, plain, prefix);
            var result = new byte[prefix.Length + payload.Length];
            prefix.CopyTo(result, 0);
            payload.CopyTo(result, prefix.Length);
            return result;
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public static Header ReadHeader(ReadOnlySpan<byte> file, out int prefixLength)
    {
        if (file.Length < 10 || !file[..4].SequenceEqual(Magic)) throw new VaultFormatException("Not a PWM vault file.");
        var version = BinaryPrimitives.ReadUInt16LittleEndian(file[4..]);
        if (version != FormatVersion) throw new VaultFormatException($"Unsupported vault format version {version}.");
        var len = BinaryPrimitives.ReadUInt32LittleEndian(file[6..]);
        if (len > 64 * 1024 || 10 + len > file.Length) throw new VaultFormatException("Corrupt vault header.");
        prefixLength = 10 + (int)len;
        var header = JsonSerializer.Deserialize<Header>(file.Slice(10, (int)len), Json)
                     ?? throw new VaultFormatException("Corrupt vault header.");
        header.Kdf.Validate();
        return header;
    }

    /// <summary>Unwraps the data key and decrypts the vault. Throws <see cref="AuthenticationFailedException"/> on a wrong password.</summary>
    public static (UnlockedKey Key, VaultData Data) Open(byte[] file, string password)
    {
        var header = ReadHeader(file, out var prefixLen);
        var kek = CryptoPrimitives.DeriveKey(password, Convert.FromBase64String(header.Salt), header.Kdf);
        byte[] dataKey;
        try
        {
            dataKey = CryptoPrimitives.Decrypt(kek, Convert.FromBase64String(header.WrappedKey), header.VaultId.ToByteArray());
        }
        finally { CryptographicOperations.ZeroMemory(kek); }

        var key = new UnlockedKey(header, dataKey);
        try
        {
            var plain = CryptoPrimitives.Decrypt(dataKey, file.AsSpan(prefixLen), file.AsSpan(0, prefixLen));
            try
            {
                var data = JsonSerializer.Deserialize<VaultData>(plain, Json) ?? throw new VaultFormatException("Empty vault.");
                return (key, data);
            }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }
        catch
        {
            key.Dispose();
            throw;
        }
    }

    /// <summary>Atomic write: temp file + flush + replace, so a crash never leaves a half-written vault.</summary>
    public static void WriteAtomic(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(bytes);
            fs.Flush(flushToDisk: true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, destinationBackupFileName: null);
        else File.Move(tmp, path);
    }
}
