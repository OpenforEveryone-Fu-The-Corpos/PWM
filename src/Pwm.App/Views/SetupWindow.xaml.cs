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
using System.Windows.Input;
using Microsoft.Win32;
using Pwm.App.Services;
using Pwm.Core.Crypto;
using Pwm.Core.Passwords;
using Pwm.Core.Storage;

namespace Pwm.App.Views;

public partial class SetupWindow : Window
{
    private string? _keyfilePath;

    public SetupWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Pw1.Focus();
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e) => Meter.Update(Pw1.Password);

    private void OnReadLicense(object sender, RoutedEventArgs e) =>
        new LicenseWindow { Owner = this }.ShowDialog();

    private void OnBrowseKeyfile(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = LocalizationService.T("Setup.KeyfileLabel"), Filter = "Keyfiles (*.key;*.*)|*.key;*.*" };
        if (dlg.ShowDialog(this) != true) return;
        _keyfilePath = dlg.FileName;
        KeyfileBox.Text = dlg.FileName;
    }

    private void OnGenerateKeyfile(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = LocalizationService.T("Setup.GenerateKeyfile"),
            Filter = "PWM Keyfile (*.key)|*.key|All files (*.*)|*.*",
            FileName = "pwm-master.key",
        };
        if (dlg.ShowDialog(this) != true) return;
        var bytes = CryptoPrimitives.RandomBytes(64);
        try
        {
            File.WriteAllBytes(dlg.FileName, bytes);
            _keyfilePath = dlg.FileName;
            KeyfileBox.Text = dlg.FileName;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private void OnClearKeyfile(object sender, RoutedEventArgs e)
    {
        _keyfilePath = null;
        KeyfileBox.SetResourceReference(System.Windows.Controls.TextBox.TextProperty, "Loc.Setup.KeyfileNone");
    }

    private async void OnCreate(object sender, RoutedEventArgs e)
    {
        Error.Text = "";
        if (LicenseCheck.IsChecked != true) { Error.Text = LocalizationService.T("Setup.ErrLicense"); return; }
        if (string.IsNullOrWhiteSpace(VaultName.Text)) { Error.Text = "Please enter a vault name."; return; }
        if (Pw1.Password.Length < 10) { Error.Text = LocalizationService.T("Setup.ErrShortPw"); return; }
        if (Pw1.Password != Pw2.Password) { Error.Text = LocalizationService.T("Setup.ErrMismatch"); return; }
        if (PasswordStrength.Evaluate(Pw1.Password).Level < StrengthLevel.Fair)
        {
            if (Msg.Show(this, "This password is weak. Use it anyway?", "Weak password",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        }

        var name = VaultName.Text.Trim();
        var pw = Pw1.Password;
        bool bindDpapi = DpapiCheck.IsChecked == true;
        byte[]? keyfileBytes = _keyfilePath != null ? File.ReadAllBytes(_keyfilePath) : null;

        App.Manager.Workspace.Settings.Mode = ModeSingle.IsChecked == true ? VaultMode.SingleMasterPassword : VaultMode.PasswordPerVault;
        App.Manager.Workspace.Settings.DpapiBindVaults = bindDpapi;
        App.Manager.Workspace.Settings.LicenseAccepted = true;

        CreateBtn.IsEnabled = false;
        Cursor = Cursors.Wait;
        try
        {
            await Task.Run(() => App.Manager.CreateVault(name, pw, keyfileBytes ?? ReadOnlySpan<byte>.Empty, bindDpapi));
            Pw1.Clear();
            Pw2.Clear();
            DialogResult = true;
        }
        catch (Exception ex) { Error.Text = ex.Message; }
        finally
        {
            if (keyfileBytes != null) CryptographicOperations.ZeroMemory(keyfileBytes);
            CreateBtn.IsEnabled = true;
            Cursor = null;
        }
    }
}
