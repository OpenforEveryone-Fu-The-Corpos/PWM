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
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Pwm.App.Views;

namespace Pwm.App.Services;

/// <summary>
/// Per-window theming &amp; OS protection:
/// - DWM title bar / border colors on Windows 10/11
/// - Native Win32 screen-capture shield (<c>SetWindowDisplayAffinity</c> with <c>WDA_EXCLUDEFROMCAPTURE</c>)
/// - RTL/LTR flow direction from <see cref="LocalizationService"/>
/// - Vector brand icon in the title bar and taskbar
/// </summary>
public static class WindowTheme
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmUseImmersiveDarkModeOld = 19;
    private const int DwmBorderColor = 34;
    private const int DwmCaptionColor = 35;
    private const int DwmTextColor = 36;

    private const uint WdaNone = 0x00000000;
    private const uint WdaMonitor = 0x00000001;
    private const uint WdaExcludeFromCapture = 0x00000011;

    /// <summary>Temporarily true only during isolated offline demo screenshot generation.</summary>
    public static bool SuppressCaptureShield { get; set; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    public static void Register()
    {
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s, _) => Apply((Window)s)));
    }

    public static void RefreshAllWindows()
    {
        if (Application.Current == null) return;
        foreach (Window w in Application.Current.Windows)
            Apply(w);
    }

    public static void Apply(Window w)
    {
        w.Icon ??= BrandLogo.CreateWindowIcon();
        w.FlowDirection = LocalizationService.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        if (w.Content is FrameworkElement root && root.LayoutTransform != ThemeService.Scale)
            root.LayoutTransform = ThemeService.Scale;

        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;

        bool allowCapture = SuppressCaptureShield || (App.Manager?.Workspace.Settings.AllowScreenCapture ?? false);
        if (allowCapture)
        {
            SetWindowDisplayAffinity(hwnd, WdaNone);
        }
        else
        {
            if (!SetWindowDisplayAffinity(hwnd, WdaExcludeFromCapture))
                SetWindowDisplayAffinity(hwnd, WdaMonitor);
        }

        var c = ThemeService.Current.Colors;
        int dark = ThemeService.IsDark(c) ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkModeOld, ref dark, sizeof(int));
        int caption = ColorRef(ThemeService.Parse(c.Bg1, Colors.Black));
        int border = ColorRef(ThemeService.Parse(c.Line, Colors.Gray));
        int text = ColorRef(ThemeService.Parse(c.Text, Colors.White));
        DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref caption, sizeof(int));
        DwmSetWindowAttribute(hwnd, DwmBorderColor, ref border, sizeof(int));
        DwmSetWindowAttribute(hwnd, DwmTextColor, ref text, sizeof(int));
    }

    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);
}
