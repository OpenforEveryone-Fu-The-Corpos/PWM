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
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Pwm.App.Services;
using Pwm.Core;
using Pwm.Core.Crypto;
using Pwm.Core.Storage;

namespace Pwm.App.Views;

/// <summary>
/// Lock screen with brute-force countdown, second-factor keyfile support, honeypot warning banner,
/// live 46-language selector, and randomized anti-keylogger scramble keypad.
/// </summary>
public partial class UnlockWindow : Window
{
    private readonly DispatcherTimer _countdown = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly VaultInfo? _fixedVault;
    private string? _keyfilePath;

    public UnlockWindow(VaultInfo? vault = null)
    {
        InitializeComponent();
        _fixedVault = vault;
        var ws = App.Manager.Workspace;
        bool single = ws.Settings.Mode == VaultMode.SingleMasterPassword;

        if (vault != null)
        {
            Title = $"{LocalizationService.T("Unlock.Button")} – {vault.Name}";
            PwLabel.Content = $"{LocalizationService.T("Unlock.VaultPasswordLabel")} ({vault.Name})";
            Heading.Text = $"{LocalizationService.T("Unlock.Button")} {vault.Name}";
        }
        else if (!single)
        {
            VaultPicker.Visibility = Visibility.Visible;
            VaultCombo.ItemsSource = ws.Settings.Vaults;
            VaultCombo.SelectedIndex = 0;
            PwLabel.SetResourceReference(ContentControl.ContentProperty, "Loc.Unlock.VaultPasswordLabel");
        }

        if (vault == null && ws.Guard.PendingHoneypotAlert is { } when)
        {
            AlertBox.Visibility = Visibility.Visible;
            AlertText.Text = LocalizationService.F("Unlock.HoneypotBanner", when.LocalDateTime.ToString("yyyy-MM-dd HH:mm"));
        }

        UpdateKeyfileHint();
        _countdown.Tick += (_, _) => UpdateLockout();
        _countdown.Start();
        Closed += (_, _) => _countdown.Stop();
        Loaded += (_, _) => { Pw.Focus(); UpdateLockout(); };
    }

    private VaultInfo? SelectedVault => _fixedVault ?? VaultCombo.SelectedItem as VaultInfo;

    private string GuardKey => SelectedVault is { } v ? App.Manager.GuardKeyFor(v) : VaultManager.MasterKey;

    private void OnVaultSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateKeyfileHint();
        UpdateLockout();
    }

    private void UpdateKeyfileHint()
    {
        var ws = App.Manager.Workspace;
        bool requires = _fixedVault != null
            ? ws.VaultRequiresKeyfile(_fixedVault)
            : ws.Settings.Mode == VaultMode.SingleMasterPassword
                ? ws.Settings.Vaults.Any(ws.VaultRequiresKeyfile)
                : SelectedVault != null && ws.VaultRequiresKeyfile(SelectedVault);

        KeyfileRequiredHint.Visibility = requires ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnBrowseKeyfile(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = LocalizationService.T("Unlock.KeyfileLabel"), Filter = "Keyfiles (*.key;*.*)|*.key;*.*" };
        if (dlg.ShowDialog(this) != true) return;
        _keyfilePath = dlg.FileName;
        KeyfileBox.Text = dlg.FileName;
    }

    private void OnClearKeyfile(object sender, RoutedEventArgs e)
    {
        _keyfilePath = null;
        KeyfileBox.SetResourceReference(TextBox.TextProperty, "Loc.Setup.KeyfileNone");
    }

    private void OnToggleKeypad(object sender, RoutedEventArgs e)
    {
        if (KeypadPanel.Visibility == Visibility.Visible)
        {
            KeypadPanel.Visibility = Visibility.Collapsed;
            return;
        }
        BuildScrambledKeypad();
        KeypadPanel.Visibility = Visibility.Visible;
    }

    private void BuildScrambledKeypad()
    {
        KeypadButtons.Children.Clear();
        var chars = "abcdefghijklmnopqrstuvwxyz0123456789!@#$%^&*-_+".ToCharArray();
        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        foreach (var ch in chars)
        {
            var c = ch;
            var btn = new Button
            {
                Content = c.ToString(),
                Width = 28,
                Height = 26,
                Padding = new Thickness(0),
                Margin = new Thickness(2),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11.5,
            };
            btn.Click += (_, _) =>
            {
                Pw.Password += c;
                BuildScrambledKeypad(); // re-scramble positions after each click against coordinate loggers
            };
            KeypadButtons.Children.Add(btn);
        }
    }

    private void UpdateLockout()
    {
        var wait = App.Manager.Workspace.Guard.RemainingLockout(GuardKey);
        if (wait > TimeSpan.Zero)
        {
            UnlockBtn.IsEnabled = false;
            Error.Text = LocalizationService.F("Unlock.WaitDelay", Math.Ceiling(wait.TotalSeconds));
        }
        else if (!UnlockBtn.IsEnabled && Cursor != Cursors.Wait)
        {
            UnlockBtn.IsEnabled = true;
            Error.Text = "";
        }
    }

    private async void OnUnlock(object sender, RoutedEventArgs e)
    {
        Error.Text = "";
        var pw = Pw.Password;
        var single = App.Manager.Workspace.Settings.Mode == VaultMode.SingleMasterPassword && _fixedVault == null;
        var vault = SelectedVault;
        byte[]? kf = _keyfilePath != null && File.Exists(_keyfilePath) ? File.ReadAllBytes(_keyfilePath) : null;

        UnlockBtn.IsEnabled = false;
        Cursor = Cursors.Wait;
        try
        {
            await Task.Run(() =>
            {
                if (single) App.Manager.UnlockAll(pw, kf ?? ReadOnlySpan<byte>.Empty);
                else App.Manager.Unlock(vault!, pw, kf ?? ReadOnlySpan<byte>.Empty);
            });
            Pw.Clear();
            if (_fixedVault == null) App.Manager.Workspace.Guard.ClearHoneypotAlert();
            DialogResult = true;
        }
        catch (AuthenticationFailedException)
        {
            var fails = App.Manager.Workspace.Guard.Failures(GuardKey);
            Error.Text = fails >= BruteForceGuard.FreeAttempts
                ? LocalizationService.F("Unlock.WrongWithDelay", fails)
                : LocalizationService.T("Unlock.WrongPassword");
            Pw.Clear();
        }
        catch (Exception ex) { Error.Text = ex.Message; }
        finally
        {
            if (kf != null) CryptographicOperations.ZeroMemory(kf);
            Cursor = null;
            UnlockBtn.IsEnabled = true;
            UpdateLockout();
            Pw.Focus();
        }
    }
}
