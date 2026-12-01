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
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace Pwm.Core.Security;

/// <summary>
/// Native Windows security boundaries (DPAPI current-user sealing and restrictive NTFS directory ACLs)
/// implemented without external network or third-party dependencies.
/// </summary>
public static class WindowsSecurity
{
    private const uint CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        ref DataBlob pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        ref DataBlob pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    /// <summary>Seals bytes to the current Windows user account via DPAPI.</summary>
    public static byte[] DpapiProtect(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> entropy = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return plaintext.ToArray();

        DataBlob inBlob = default;
        DataBlob entBlob = default;
        DataBlob outBlob = default;
        try
        {
            inBlob = AllocBlob(plaintext);
            entBlob = AllocBlob(entropy);
            if (!CryptProtectData(ref inBlob, "PWM", ref entBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob))
                throw new CryptographicException($"DPAPI CryptProtectData failed ({Marshal.GetLastWin32Error()}).");

            var result = new byte[outBlob.cbData];
            if (outBlob.cbData > 0)
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            FreeInputBlob(ref inBlob);
            FreeInputBlob(ref entBlob);
            FreeOutputBlob(ref outBlob);
        }
    }

    /// <summary>Unseals bytes bound to the current Windows user account via DPAPI.</summary>
    public static byte[] DpapiUnprotect(ReadOnlySpan<byte> protectedBytes, ReadOnlySpan<byte> entropy = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return protectedBytes.ToArray();

        DataBlob inBlob = default;
        DataBlob entBlob = default;
        DataBlob outBlob = default;
        try
        {
            inBlob = AllocBlob(protectedBytes);
            entBlob = AllocBlob(entropy);
            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob))
                throw new CryptographicException($"DPAPI CryptUnprotectData failed ({Marshal.GetLastWin32Error()}).");

            var result = new byte[outBlob.cbData];
            if (outBlob.cbData > 0)
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            FreeInputBlob(ref inBlob);
            FreeInputBlob(ref entBlob);
            FreeOutputBlob(ref outBlob);
        }
    }

    /// <summary>
    /// Restricts a local directory's NTFS ACL so only the current Windows user and SYSTEM have access.
    /// Non-NTFS volumes (e.g. FAT32/exFAT portable drives) are ignored gracefully.
    /// </summary>
    public static void HardenDirectoryAcl(string path)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || !Directory.Exists(path))
            return;

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            if (identity.User is not { } userSid) return;

            var systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);

            const FileSystemRights full = FileSystemRights.FullControl;
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            security.AddAccessRule(new FileSystemAccessRule(userSid, full, inherit, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(systemSid, full, inherit, PropagationFlags.None, AccessControlType.Allow));

            new DirectoryInfo(path).SetAccessControl(security);
        }
        catch
        {
            // Portable drives without NTFS ACL support or restricted sandboxes continue safely.
        }
    }

    private static DataBlob AllocBlob(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return default;
        var temp = data.ToArray();
        var ptr = Marshal.AllocHGlobal(temp.Length);
        try
        {
            Marshal.Copy(temp, 0, ptr, temp.Length);
            return new DataBlob { cbData = temp.Length, pbData = ptr };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(temp);
        }
    }

    private static void FreeInputBlob(ref DataBlob blob)
    {
        if (blob.pbData == IntPtr.Zero) return;
        ZeroUnmanaged(blob.pbData, blob.cbData);
        Marshal.FreeHGlobal(blob.pbData);
        blob = default;
    }

    private static void FreeOutputBlob(ref DataBlob blob)
    {
        if (blob.pbData == IntPtr.Zero) return;
        ZeroUnmanaged(blob.pbData, blob.cbData);
        LocalFree(blob.pbData);
        blob = default;
    }

    private static void ZeroUnmanaged(IntPtr ptr, int length)
    {
        if (ptr == IntPtr.Zero || length <= 0) return;
        for (int i = 0; i < length; i++)
            Marshal.WriteByte(ptr, i, 0);
    }
}
