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
using System.Windows;
using System.Windows.Input;
using Pwm.App.Services;
using Pwm.Core;
using Pwm.Core.Storage;

namespace Pwm.App.Views;

public partial class SettingsWindow : Window
{
    private readonly VaultSession? _session;
    private static WorkspaceSettings S => App.Manager.Workspace.Settings;

    public SettingsWindow(VaultSession? current)
    {
        InitializeComponent();
        _session = current;
        AutoLockBox.Text = S.AutoLockMinutes.ToString();
        ClipboardBox.Text = S.ClipboardClearSeconds.ToString();
        RetentionBox.Text = S.BackupRetention.ToString();
        RotationBox.Text = S.DefaultRotationDays.ToString();
        WarnBox.Text = S.ExpiryWarningDays.ToString();
        LockMinimize.IsChecked = S.LockOnMinimize;
        LockSession.IsChecked = S.LockOnSessionLock;
        PrivacyVeilCheck.IsChecked = S.PrivacyVeilOnUnfocus;
        AllowCaptureCheck.IsChecked = S.AllowScreenCapture;
        DpapiDefaultCheck.IsChecked = S.DpapiBindVaults;
        ModeSingle.IsChecked = S.Mode == VaultMode.SingleMasterPassword;
        ModePerVault.IsChecked = S.Mode == VaultMode.PasswordPerVault;
        ChangePwBtn.Content = S.Mode == VaultMode.SingleMasterPassword
            ? LocalizationService.T("Settings.ChangeMasterPw")
            : LocalizationService.F("Settings.ChangeVaultPw", current?.Info.Name ?? "Vault");
        DataFolder.Text = App.Manager.Workspace.Root;
    }

    private static bool ReadInt(string text, int min, int max, out int value) =>
        int.TryParse(text, out value) && value >= min && value <= max;

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!ReadInt(AutoLockBox.Text, 0, 240, out var autoLock) || !ReadInt(ClipboardBox.Text, 5, 600, out var clip)
            || !ReadInt(RetentionBox.Text, 1, 1000, out var keep) || !ReadInt(RotationBox.Text, 1, 3650, out var rot)
            || !ReadInt(WarnBox.Text, 0, 365, out var warn))
        {
            Msg.Show(this, "Please check the values (auto-lock 0–240, clipboard 5–600, backups 1–1000, rotation 1–3650, warning 0–365).", "Settings");
            return;
        }

        var newMode = ModeSingle.IsChecked == true ? VaultMode.SingleMasterPassword : VaultMode.PasswordPerVault;
        if (newMode != S.Mode)
        {
            if (newMode == VaultMode.SingleMasterPassword)
            {
                if (S.Vaults.Any(v => !App.Manager.IsUnlocked(v)))
                {
                    Msg.Show(this, "Unlock all vaults before switching to a single master password.", "Settings");
                    return;
                }
                var res = NewPasswordDialog.AskWithKeyfile(this, "New master password for all vaults");
                if (res == null) return;
                var (pw, kf) = res.Value;
                Cursor = Cursors.Wait;
                try { App.Manager.SetMode(newMode, pw, kf ?? ReadOnlySpan<byte>.Empty); }
                finally
                {
                    if (kf != null) CryptographicOperations.ZeroMemory(kf);
                    Cursor = null;
                }
            }
            else
            {
                App.Manager.SetMode(newMode);
                Msg.Show(this, "Each vault keeps its current password until you change it per vault.", "Settings");
            }
        }

        S.AutoLockMinutes = autoLock;
        S.ClipboardClearSeconds = clip;
        S.BackupRetention = keep;
        S.DefaultRotationDays = rot;
        S.ExpiryWarningDays = warn;
        S.LockOnMinimize = LockMinimize.IsChecked == true;
        S.LockOnSessionLock = LockSession.IsChecked == true;
        S.PrivacyVeilOnUnfocus = PrivacyVeilCheck.IsChecked == true;
        S.AllowScreenCapture = AllowCaptureCheck.IsChecked == true;
        S.DpapiBindVaults = DpapiDefaultCheck.IsChecked == true;
        foreach (var s in App.Manager.OpenVaults) { s.Data.DefaultRotationDays = rot; s.IsDirty = true; }
        App.Manager.Workspace.Save();
        WindowTheme.RefreshAllWindows();
        DialogResult = true;
    }

    private void OnAppearance(object sender, RoutedEventArgs e) => new AppearanceWindow { Owner = this }.ShowDialog();

    private void OnChangePassword(object sender, RoutedEventArgs e)
    {
        bool single = S.Mode == VaultMode.SingleMasterPassword;
        if (single && S.Vaults.Any(v => !App.Manager.IsUnlocked(v)))
        {
            Msg.Show(this, "All vaults must be unlocked to change the master password.", "Settings");
            return;
        }
        if (!single && _session == null) return;

        var check = single ? App.Manager.OpenVaults.First() : _session!;
        var oldPrompt = PasswordPrompt.AskWithKeyfile(this, "Current password", "Enter the current password:", check.KeyfileRequired);
        if (oldPrompt == null) return;
        var (oldPw, oldKf) = oldPrompt.Value;
        try
        {
            if (!App.Manager.VerifyPassword(check, oldPw, oldKf ?? ReadOnlySpan<byte>.Empty))
            {
                Msg.Show(this, LocalizationService.T("Unlock.WrongPassword"), "Settings");
                return;
            }
        }
        catch (UnlockDelayedException ex) { Msg.Show(this, ex.Message, "Settings"); return; }
        finally { if (oldKf != null) CryptographicOperations.ZeroMemory(oldKf); }

        var newPrompt = NewPasswordDialog.AskWithKeyfile(this, "New password");
        if (newPrompt == null) return;
        var (newPw, newKf) = newPrompt.Value;
        Cursor = Cursors.Wait;
        try
        {
            foreach (var s in single ? App.Manager.OpenVaults.ToList() : new List<VaultSession> { _session! })
                App.Manager.ChangePassword(s, newPw, newKf ?? ReadOnlySpan<byte>.Empty, DpapiDefaultCheck.IsChecked == true);
        }
        finally
        {
            if (newKf != null) CryptographicOperations.ZeroMemory(newKf);
            Cursor = null;
        }
        Msg.Show(this,
            "Password changed. A fresh 256-bit DataKey was generated and existing vault backups were re-keyed onto the new password.",
            "Settings");
    }
}
