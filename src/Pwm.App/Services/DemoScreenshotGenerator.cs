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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Pwm.App.Views;
using Pwm.Core;
using Pwm.Core.Crypto;
using Pwm.Core.Model;
using Pwm.Core.Storage;

namespace Pwm.App.Services;

/// <summary>
/// Renders crisp HiDPI studio showcase screenshots from real WPF controls populated with realistic
/// synthetic demo data inside a temporary isolated folder (never touching real user vaults).
/// </summary>
public static class DemoScreenshotGenerator
{
    public static void RenderAll(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var tempRoot = Path.Combine(Path.GetTempPath(), "pwm-demo-shots-" + Guid.NewGuid().ToString("N"));
        WindowTheme.SuppressCaptureShield = true;

        try
        {
            var ws = new Workspace(tempRoot);
            ws.Settings.Mode = VaultMode.SingleMasterPassword;
            ws.Settings.AutoLockMinutes = 5;
            ws.Settings.LicenseAccepted = true;
            var mgr = new VaultManager(ws, KdfParameters.InsecureForTests);
            App.InitializeForDemo(mgr, tempRoot, "en");

            var studioVault = mgr.CreateVault("Studio Vault", "Demo-Master-Passphrase-2026!");
            var personalVault = mgr.CreateVault("Private Archive", "Demo-Master-Passphrase-2026!");

            PopulateDemoVault(studioVault, personalVault);

            // 1. Main Vault Overview (Emerald Dark default)
            var main = new MainWindow { Width = 1280, Height = 760 };
            CaptureWindowContent(main, 1280, 760, Path.Combine(outputDir, "vault-overview.png"));

            // 2. Entry Editor + Cryptographic Password Generator composite showcase
            var sampleEntry = studioVault.Data.Entries.First(e => e.Title.Contains("Hetzner"));
            var entryWin = new EntryWindow(studioVault, sampleEntry, isNew: false) { Width = 600 };
            var genWin = new GeneratorWindow(pickMode: true) { Width = 540 };
            CaptureDualShowcase(entryWin, 600, genWin, 540, Path.Combine(outputDir, "entry-generator.png"));

            // 3. Appearance Studio (Midnight Blue previewed live)
            var midnight = ThemeService.BuiltInTemplates.First(t => t.Name == "Midnight Blue");
            ThemeService.Current.TemplateName = midnight.Name;
            ThemeService.Current.Colors = midnight.Colors.Clone();
            ThemeService.Apply(ThemeService.Current);
            var appearWin = new AppearanceWindow { Width = 980, Height = 680 };
            CaptureWindowContent(appearWin, 980, 680, Path.Combine(outputDir, "appearance-themes.png"));

            // Reset to signature Emerald Dark for Settings & Lock screen
            var emerald = ThemeService.BuiltInTemplates.First(t => t.Name == "Emerald Dark");
            ThemeService.Current.TemplateName = emerald.Name;
            ThemeService.Current.Colors = emerald.Colors.Clone();
            ThemeService.Apply(ThemeService.Current);

            // 4. Settings, Security Shield, 46-Language Badge & Studio DLLusion Credits
            var settingsWin = new SettingsWindow(studioVault) { Width = 640 };
            settingsWin.DataFolder.Text = @"%LOCALAPPDATA%\PWM  (NTFS User-Sealed)";
            CaptureFramedDialog(settingsWin, 640, 1280, 780, Path.Combine(outputDir, "settings-credits.png"));

            // 5. Lock Screen with Honeypot Alert & Second-Factor Keyfile
            ws.Guard.RecordHoneypotAlert();
            mgr.LockAll();
            var unlockWin = new UnlockWindow { Width = 470 };
            CaptureFramedDialog(unlockWin, 470, 1280, 760, Path.Combine(outputDir, "unlock-screen.png"));

            ws.Guard.DeleteMirror();
        }
        finally
        {
            WindowTheme.SuppressCaptureShield = false;
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void PopulateDemoVault(VaultSession studio, VaultSession personal)
    {
        studio.Data.Categories.Clear();
        var catInfra = new Category { Name = "Cloud & SSH", SortOrder = 1 };
        var catBank = new Category { Name = "Banking & SEPA", SortOrder = 2 };
        var catDev = new Category { Name = "Git & Signing", SortOrder = 3 };
        var catMail = new Category { Name = "Email & Identity", SortOrder = 4 };
        studio.Data.Categories.AddRange(new[] { catInfra, catBank, catDev, catMail });

        var now = DateTimeOffset.Now;
        void AddEntry(VaultSession s, Category c, string title, string user, string url, int ageDays, int rotDays, bool expiry = true)
        {
            s.Data.Entries.Add(new Entry
            {
                CategoryId = c.Id,
                Title = title,
                Username = user,
                Password = "Demo#9x!Qv7$Lm2@Kp8&Zr4*Wt",
                Url = url,
                Notes = "Hardware security key registered. Offline recovery sheet stored in safe.",
                CreatedAt = now.AddDays(-ageDays - 60),
                ModifiedAt = now.AddDays(-ageDays),
                PasswordChangedAt = now.AddDays(-ageDays),
                RotationDays = rotDays,
                ExpiryEnabled = expiry,
            });
        }

        AddEntry(studio, catInfra, "Hetzner Dedicated Root (FSN1)", "root@fsn1-core.dllusion.lan", "ssh://10.24.0.10:22", 12, 90);
        AddEntry(studio, catInfra, "Cloudflare DNS Zone (dllusion.com)", "ops@dllusion.com", "https://dash.cloudflare.com", 28, 90);
        AddEntry(studio, catInfra, "WireGuard Bastion Gateway", "keng-wg0", "https://10.0.0.1:8443", 81, 90); // Expires soon!
        AddEntry(studio, catInfra, "Synology Offsite Backup NAS", "backup-admin", "https://192.168.10.40:5001", 44, 180);
        AddEntry(studio, catDev, "GitHub Release Signing Key", "OpenforEveryone-Fu-The-Corpos", "https://github.com/OpenforEveryone-Fu-The-Corpos", 19, 180);
        AddEntry(studio, catDev, "NuGet & Symbol Archive", "build@dllusion.com", "https://api.nuget.org", 98, 90); // Expired!
        AddEntry(studio, catBank, "Main Business Clearing (SEPA)", "DE89-3704-0044", "https://banking.local-sparkasse.de", 9, 60);
        AddEntry(studio, catBank, "Hardware Ledger Recovery PIN", "cold-storage-01", "offline://airgap-safe", 140, 365, expiry: false);
        AddEntry(studio, catMail, "Proton Mail Primary Inbox", "keng@dllusion.com", "https://mail.proton.me", 31, 90);
        AddEntry(studio, catMail, "Posteo Recovery Mailbox", "postmaster@dllusion.com", "https://posteo.de", 79, 90); // Expires soon!

        personal.Data.Entries.Add(new Entry
        {
            CategoryId = personal.Data.Categories.First().Id,
            Title = "Home Fiber Router",
            Username = "admin",
            Password = "Demo#Router!8841$Xz9*Qp2",
            Url = "http://192.168.178.1",
            PasswordChangedAt = now.AddDays(-25),
            RotationDays = 180,
        });
    }

    private static FrameworkElement ExtractVisualRoot(Window w)
    {
        // Trigger Loaded handlers safely without opening an interactive OS window on the user's desktop.
        var content = (FrameworkElement)w.Content;
        w.Content = null;

        var shell = new Border
        {
            Background = (Brush)Application.Current.Resources["Bg1"],
            BorderBrush = (Brush)Application.Current.Resources["LineStrong"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Child = content,
        };
        System.Windows.Documents.TextElement.SetForeground(shell, (Brush)Application.Current.Resources["Text"]);
        if (Application.Current.Resources["UiFont"] is FontFamily ff)
            System.Windows.Documents.TextElement.SetFontFamily(shell, ff);
        if (Application.Current.Resources["UiFontSize"] is double fs)
            System.Windows.Documents.TextElement.SetFontSize(shell, fs);
        TextOptions.SetTextFormattingMode(shell, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(shell, TextRenderingMode.ClearType);

        if (w is MainWindow mw)
        {
            mw.ApplyAppearance();
            mw.RefreshAll();
            mw.RefreshGrid();
        }
        return shell;
    }

    private static void CaptureWindowContent(Window w, double width, double height, string outPath)
    {
        var root = ExtractVisualRoot(w);
        root.Width = width;
        root.Height = height;
        FlushAndRender(root, width, height, outPath);
    }

    private static void CaptureFramedDialog(Window dialog, double dialogWidth, double canvasW, double canvasH, string outPath)
    {
        var card = ExtractVisualRoot(dialog);
        card.Width = dialogWidth;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 36,
            ShadowDepth = 10,
            Opacity = 0.65,
            Color = Colors.Black,
        };

        var backdrop = CreateBackdropCanvas(canvasW, canvasH);
        backdrop.Children.Add(card);
        FlushAndRender(backdrop, canvasW, canvasH, outPath);
    }

    private static void CaptureDualShowcase(Window leftWin, double leftW, Window rightWin, double rightW, string outPath)
    {
        const double canvasW = 1280;
        const double canvasH = 760;

        var leftCard = ExtractVisualRoot(leftWin);
        leftCard.Width = leftW;
        leftCard.VerticalAlignment = VerticalAlignment.Center;
        leftCard.Margin = new Thickness(0, 0, 14, 0);

        var rightCard = ExtractVisualRoot(rightWin);
        rightCard.Width = rightW;
        rightCard.VerticalAlignment = VerticalAlignment.Center;
        rightCard.Margin = new Thickness(14, 0, 0, 0);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(leftCard);
        row.Children.Add(rightCard);

        var backdrop = CreateBackdropCanvas(canvasW, canvasH);
        backdrop.Children.Add(row);
        FlushAndRender(backdrop, canvasW, canvasH, outPath);
    }

    private static Grid CreateBackdropCanvas(double width, double height)
    {
        var grid = new Grid
        {
            Width = width,
            Height = height,
            Background = new LinearGradientBrush(
                Color.FromRgb(0x08, 0x0A, 0x10),
                Color.FromRgb(0x0E, 0x13, 0x1D),
                new Point(0, 0),
                new Point(1, 1)),
        };
        return grid;
    }

    private static void FlushAndRender(FrameworkElement visual, double width, double height, string outPath)
    {
        const double scale = 1.5; // Crisp 144 DPI HiDPI output (1920x1140 for 1280x760)
        visual.Measure(new Size(width, height));
        visual.Arrange(new Rect(0, 0, width, height));
        visual.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        visual.Measure(new Size(width, height));
        visual.Arrange(new Rect(0, 0, width, height));
        visual.UpdateLayout();

        int pxW = (int)Math.Round(width * scale);
        int pxH = (int)Math.Round(height * scale);
        var rtb = new RenderTargetBitmap(pxW, pxH, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
        rtb.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(outPath);
        encoder.Save(fs);
    }
}
