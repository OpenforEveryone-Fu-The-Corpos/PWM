// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Pwm.Core.Crypto;
using Pwm.Core.Model;
using Pwm.Core.Security;

namespace Pwm.Core.Storage;

/// <summary>
/// On-disk vault format (.pwv):
/// <code>
///   "PWMV" | u16 format version | u32 header length | header JSON | payload
///   header  = { vaultId, kdf params, salt, wrappedKey, keyfileRequired, dpapiBound } (authenticated via GCM AAD)
///   payload = AES-256-GCM(dataKey, vault JSON, AAD = everything before the payload)
///   wrappedKey = [optional DPAPI] AES-256-GCM(Argon2id(password + keyfile, salt), dataKey, AAD = vaultId)
/// </code>
/// Changing the password rotates the 256-bit dataKey so old leaked passwords + old backups can never
/// compromise future vault states.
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
        public bool KeyfileRequired { get; set; }
        public bool DpapiBound { get; set; }
    }

    /// <summary>Key material for an unlocked vault. Zero it with <see cref="Dispose"/> on lock.</summary>
    public sealed class UnlockedKey : IDisposable
    {
        internal UnlockedKey(Header header, byte[] dataKey) { Header = header; DataKey = dataKey; }
        public Header Header { get; private set; }
        internal byte[] DataKey { get; }
        internal void ReplaceKeyMaterial(Header h, ReadOnlySpan<byte> newDataKey)
        {
            CryptographicOperations.ZeroMemory(DataKey);
            newDataKey.CopyTo(DataKey);
            Header = h;
        }
        public void Dispose() => CryptographicOperations.ZeroMemory(DataKey);
    }

    public static UnlockedKey CreateKey(
        string password,
        KdfParameters? kdf = null,
        ReadOnlySpan<byte> keyfile = default,
        bool dpapiBound = false)
    {
        var header = new Header
        {
            VaultId = Guid.NewGuid(),
            Kdf = kdf ?? KdfParameters.Default,
            KeyfileRequired = !keyfile.IsEmpty,
            DpapiBound = dpapiBound,
        };
        var dataKey = CryptoPrimitives.RandomBytes(CryptoPrimitives.KeySize);
        WrapKey(header, password, dataKey, keyfile);
        return new UnlockedKey(header, dataKey);
    }

    /// <summary>
    /// Generates a brand-new random 256-bit data key and wraps it under the new password (and optional keyfile/DPAPI),
    /// overwriting and zeroing the previous data key in memory.
    /// </summary>
    public static void ChangePassword(
        UnlockedKey key,
        string newPassword,
        KdfParameters? kdf = null,
        ReadOnlySpan<byte> keyfile = default,
        bool? dpapiBound = null)
    {
        var freshDataKey = CryptoPrimitives.RandomBytes(CryptoPrimitives.KeySize);
        try
        {
            var header = new Header
            {
                VaultId = key.Header.VaultId,
                Kdf = kdf ?? key.Header.Kdf,
                KeyfileRequired = !keyfile.IsEmpty,
                DpapiBound = dpapiBound ?? key.Header.DpapiBound,
            };
            WrapKey(header, newPassword, freshDataKey, keyfile);
            key.ReplaceKeyMaterial(header, freshDataKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(freshDataKey);
        }
    }

    /// <summary>
    /// Re-encrypts a historical backup blob that used <paramref name="oldDataKey"/> onto its own fresh
    /// random 256-bit data key wrapped under <paramref name="newPassword"/>. Returns null if the backup
    /// was encrypted under a different historical key.
    /// </summary>
    internal static byte[]? TryReEncryptBackup(
        byte[] backupBytes,
        ReadOnlySpan<byte> oldDataKey,
        string newPassword,
        KdfParameters kdf,
        ReadOnlySpan<byte> keyfile = default,
        bool dpapiBound = false)
    {
        Header oldHeader;
        int prefixLen;
        try
        {
            oldHeader = ReadHeader(backupBytes, out prefixLen);
        }
        catch
        {
            return null;
        }

        var oldKeyCopy = oldDataKey.ToArray();
        byte[]? plain = null;
        try
        {
            plain = CryptoPrimitives.Decrypt(oldKeyCopy, backupBytes.AsSpan(prefixLen), backupBytes.AsSpan(0, prefixLen));
            using var freshKey = new UnlockedKey(
                new Header
                {
                    VaultId = oldHeader.VaultId,
                    Kdf = kdf,
                    KeyfileRequired = !keyfile.IsEmpty,
                    DpapiBound = dpapiBound,
                },
                CryptoPrimitives.RandomBytes(CryptoPrimitives.KeySize));
            WrapKey(freshKey.Header, newPassword, freshKey.DataKey, keyfile);
            return SerializePlainBytes(freshKey, plain);
        }
        catch (AuthenticationFailedException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(oldKeyCopy);
            if (plain != null) CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static void WrapKey(Header header, string password, byte[] dataKey, ReadOnlySpan<byte> keyfile)
    {
        var salt = CryptoPrimitives.RandomBytes(CryptoPrimitives.SaltSize);
        var kek = CryptoPrimitives.DeriveKey(password, salt, header.Kdf, keyfile);
        byte[]? wrapped = null;
        try
        {
            var vaultIdBytes = header.VaultId.ToByteArray();
            wrapped = CryptoPrimitives.Encrypt(kek, dataKey, vaultIdBytes);
            if (header.DpapiBound)
            {
                var sealedWrapped = WindowsSecurity.DpapiProtect(wrapped, vaultIdBytes);
                CryptographicOperations.ZeroMemory(wrapped);
                wrapped = sealedWrapped;
            }
            header.Salt = Convert.ToBase64String(salt);
            header.WrappedKey = Convert.ToBase64String(wrapped);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
            if (wrapped != null) CryptographicOperations.ZeroMemory(wrapped);
        }
    }

    private static byte[] UnwrapDataKey(Header header, string password, ReadOnlySpan<byte> keyfile)
    {
        if (header.KeyfileRequired && keyfile.IsEmpty)
            throw new AuthenticationFailedException();
        if (!header.KeyfileRequired && !keyfile.IsEmpty)
            throw new AuthenticationFailedException();

        var kek = CryptoPrimitives.DeriveKey(password, Convert.FromBase64String(header.Salt), header.Kdf, keyfile);
        byte[]? wrappedBytes = null;
        try
        {
            var vaultIdBytes = header.VaultId.ToByteArray();
            wrappedBytes = Convert.FromBase64String(header.WrappedKey);
            if (header.DpapiBound)
            {
                try
                {
                    var unsealed = WindowsSecurity.DpapiUnprotect(wrappedBytes, vaultIdBytes);
                    CryptographicOperations.ZeroMemory(wrappedBytes);
                    wrappedBytes = unsealed;
                }
                catch (CryptographicException)
                {
                    throw new AuthenticationFailedException();
                }
            }
            return CryptoPrimitives.Decrypt(kek, wrappedBytes, vaultIdBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
            if (wrappedBytes != null) CryptographicOperations.ZeroMemory(wrappedBytes);
        }
    }

    /// <summary>Checks a password (and optional keyfile) against an unlocked vault's key slot (used for re-authentication).</summary>
    public static bool VerifyPassword(UnlockedKey key, string password, ReadOnlySpan<byte> keyfile = default)
    {
        try
        {
            var dk = UnwrapDataKey(key.Header, password, keyfile);
            var ok = CryptographicOperations.FixedTimeEquals(dk, key.DataKey);
            CryptographicOperations.ZeroMemory(dk);
            return ok;
        }
        catch (AuthenticationFailedException)
        {
            return false;
        }
    }

    public static byte[] Serialize(UnlockedKey key, VaultData data)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(data, Json);
        try
        {
            return SerializePlainBytes(key, plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static byte[] SerializePlainBytes(UnlockedKey key, ReadOnlySpan<byte> plain)
    {
        var headerBytes = JsonSerializer.SerializeToUtf8Bytes(key.Header, Json);
        var prefix = new byte[Magic.Length + 2 + 4 + headerBytes.Length];
        Magic.CopyTo(prefix, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(prefix.AsSpan(4), FormatVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(prefix.AsSpan(6), (uint)headerBytes.Length);
        headerBytes.CopyTo(prefix, 10);

        var payload = CryptoPrimitives.Encrypt(key.DataKey, plain, prefix);
        var result = new byte[prefix.Length + payload.Length];
        prefix.CopyTo(result, 0);
        payload.CopyTo(result, prefix.Length);
        return result;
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

    /// <summary>Unwraps the data key and decrypts the vault. Throws <see cref="AuthenticationFailedException"/> on a wrong password/keyfile.</summary>
    public static (UnlockedKey Key, VaultData Data) Open(byte[] file, string password, ReadOnlySpan<byte> keyfile = default)
    {
        var header = ReadHeader(file, out var prefixLen);
        var dataKey = UnwrapDataKey(header, password, keyfile);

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
