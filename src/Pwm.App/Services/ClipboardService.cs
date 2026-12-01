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
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Pwm.Core.Crypto;

namespace Pwm.App.Services;

/// <summary>
/// Copies secrets to the clipboard, keeps them out of Windows clipboard history / cloud sync,
/// clears them automatically after the configured number of seconds, and stores only a keyed HMAC
/// tag (never the plaintext secret string) to verify ownership before clearing.
/// </summary>
public sealed class ClipboardService
{
    private readonly Func<int> _seconds;
    private readonly DispatcherTimer _timer = new();
    private readonly byte[] _hmacKey = CryptoPrimitives.RandomBytes(32);
    private byte[]? _lastSecretTag;

    public ClipboardService(Func<int> seconds)
    {
        _seconds = seconds;
        _timer.Tick += (_, _) => { _timer.Stop(); ClearIfOurs(); };
    }

    public event Action<int>? Copied;

    public void CopySecret(string text)
    {
        var data = new DataObject();
        data.SetText(text, TextDataFormat.UnicodeText);
        // Windows 10/11 clipboard-history and cloud-clipboard opt-out formats.
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[] { 0 }));
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
        SetClipboardWithRetry(data);

        _lastSecretTag = ComputeTag(text);
        var secs = Math.Max(5, _seconds());
        _timer.Stop();
        _timer.Interval = TimeSpan.FromSeconds(secs);
        _timer.Start();
        Copied?.Invoke(secs);
    }

    /// <summary>Copies non-secret text (such as official Studio URLs in Credits) without triggering secret timers.</summary>
    public void CopyPublicText(string text)
    {
        var data = new DataObject();
        data.SetText(text, TextDataFormat.UnicodeText);
        SetClipboardWithRetry(data);
    }

    private static void SetClipboardWithRetry(DataObject data)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { Clipboard.SetDataObject(data, copy: true); break; }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 5) { Thread.Sleep(50); }
        }
    }

    private byte[] ComputeTag(string text)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        try
        {
            return HMACSHA256.HashData(_hmacKey, utf8);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(utf8);
        }
    }

    private void ClearIfOurs()
    {
        try
        {
            if (_lastSecretTag != null && Clipboard.ContainsText())
            {
                var currentTag = ComputeTag(Clipboard.GetText());
                if (CryptographicOperations.FixedTimeEquals(currentTag, _lastSecretTag))
                    Clipboard.Clear();
                CryptographicOperations.ZeroMemory(currentTag);
            }
        }
        catch (System.Runtime.InteropServices.COMException) { }

        if (_lastSecretTag != null)
        {
            CryptographicOperations.ZeroMemory(_lastSecretTag);
            _lastSecretTag = null;
        }
    }

    public void ClearNow()
    {
        _timer.Stop();
        ClearIfOurs();
    }
}
