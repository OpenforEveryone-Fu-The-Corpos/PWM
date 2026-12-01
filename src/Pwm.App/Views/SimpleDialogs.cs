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
using Microsoft.Win32;
using Pwm.App.Services;
using Pwm.Core.Crypto;
using Pwm.Core.Passwords;

namespace Pwm.App.Views;

/// <summary>Small code-only dialogs (text input, password + keyfile prompt, new password, custom decoy).</summary>
internal static class DialogFactory
{
    public static Window Create(Window owner, string title, out StackPanel body, out Button ok, double width = 430)
    {
        var res = Application.Current.Resources;
        var w = new Window
        {
            Title = title,
            Owner = owner,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Style = (Style)res["BaseWindow"],
        };
        var root = new DockPanel();
        var stripe = new Border { Background = (System.Windows.Media.Brush)res["Accent"] };
        stripe.SetResourceReference(FrameworkElement.HeightProperty, "StripeHeight");
        DockPanel.SetDock(stripe, Dock.Top);
        root.Children.Add(stripe);
        var footer = new Border
        {
            Background = (System.Windows.Media.Brush)res["Bg0"],
            BorderBrush = (System.Windows.Media.Brush)res["Line"],
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 10, 20, 10),
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = LocalizationService.T("Common.Cancel"), IsCancel = true, MinWidth = 90 };
        ok = new Button { Content = LocalizationService.T("Common.Ok"), IsDefault = true, MinWidth = 90, Style = (Style)res["PrimaryButton"] };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        footer.Child = buttons;
        root.Children.Add(footer);
        body = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        body.Children.Add(new TextBlock { Text = title, Style = (Style)res["H1"], FontSize = 17, Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(body);
        w.Content = root;
        return w;
    }
}

public static class InputDialog
{
    public static string? Ask(Window owner, string title, string label, string initial = "")
    {
        var w = DialogFactory.Create(owner, title, out var body, out var ok);
        var box = new TextBox { Text = initial };
        body.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4) });
        body.Children.Add(box);
        ok.Click += (_, _) => w.DialogResult = true;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return w.ShowDialog() == true ? box.Text : null;
    }
}

public static class PasswordPrompt
{
    public static string? Ask(Window owner, string title, string label) =>
        AskWithKeyfile(owner, title, label, requiresKeyfile: false)?.Password;

    public static (string Password, byte[]? Keyfile)? AskWithKeyfile(Window owner, string title, string label, bool requiresKeyfile)
    {
        var w = DialogFactory.Create(owner, title, out var body, out var ok);
        var box = new PasswordBox();
        body.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        body.Children.Add(box);

        string? kfPath = null;
        if (requiresKeyfile)
        {
            body.Children.Add(new TextBlock { Text = LocalizationService.T("Unlock.KeyfileLabel"), Margin = new Thickness(0, 10, 0, 4) });
            var dock = new DockPanel();
            var kfBox = new TextBox { IsReadOnly = true, Text = LocalizationService.T("Setup.KeyfileNone") };
            var browse = new Button { Content = LocalizationService.T("Common.Browse"), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(browse, Dock.Right);
            browse.Click += (_, _) =>
            {
                var dlg = new OpenFileDialog { Filter = "Keyfiles (*.key;*.*)|*.key;*.*" };
                if (dlg.ShowDialog(w) == true) { kfPath = dlg.FileName; kfBox.Text = dlg.FileName; }
            };
            dock.Children.Add(browse);
            dock.Children.Add(kfBox);
            body.Children.Add(dock);
        }

        ok.Click += (_, _) => w.DialogResult = true;
        w.Loaded += (_, _) => box.Focus();
        if (w.ShowDialog() != true) return null;
        var pw = box.Password;
        box.Clear();
        byte[]? kf = kfPath != null && File.Exists(kfPath) ? File.ReadAllBytes(kfPath) : null;
        return (pw, kf);
    }
}

public static class NewPasswordDialog
{
    public static string? Ask(Window owner, string title) =>
        AskWithKeyfile(owner, title)?.Password;

    public static (string Password, byte[]? Keyfile)? AskWithKeyfile(Window owner, string title)
    {
        var w = DialogFactory.Create(owner, title, out var body, out var ok, width: 470);
        var p1 = new PasswordBox();
        var p2 = new PasswordBox();
        var meter = new StrengthMeter();
        var error = new TextBlock { Foreground = (System.Windows.Media.Brush)Application.Current.Resources["Danger"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        p1.PasswordChanged += (_, _) => meter.Update(p1.Password);

        body.Children.Add(new TextBlock { Text = LocalizationService.T("Setup.MasterPassword") });
        body.Children.Add(p1);
        body.Children.Add(meter);
        body.Children.Add(new TextBlock { Text = LocalizationService.T("Setup.ConfirmPassword"), Margin = new Thickness(0, 8, 0, 0) });
        body.Children.Add(p2);

        string? kfPath = null;
        body.Children.Add(new TextBlock { Text = LocalizationService.T("Setup.KeyfileLabel"), Margin = new Thickness(0, 10, 0, 4) });
        var kfDock = new DockPanel();
        var kfBox = new TextBox { IsReadOnly = true, Text = LocalizationService.T("Setup.KeyfileNone") };
        var genBtn = new Button { Content = LocalizationService.T("Setup.GenerateKeyfile"), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(4, 0, 0, 0) };
        var browseBtn = new Button { Content = LocalizationService.T("Common.Browse"), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(4, 0, 0, 0) };
        DockPanel.SetDock(genBtn, Dock.Right);
        DockPanel.SetDock(browseBtn, Dock.Right);
        browseBtn.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = "Keyfiles (*.key;*.*)|*.key;*.*" };
            if (dlg.ShowDialog(w) == true) { kfPath = dlg.FileName; kfBox.Text = dlg.FileName; }
        };
        genBtn.Click += (_, _) =>
        {
            var dlg = new SaveFileDialog { Filter = "PWM Keyfile (*.key)|*.key", FileName = "pwm-vault.key" };
            if (dlg.ShowDialog(w) != true) return;
            var rnd = CryptoPrimitives.RandomBytes(64);
            try { File.WriteAllBytes(dlg.FileName, rnd); kfPath = dlg.FileName; kfBox.Text = dlg.FileName; }
            finally { CryptographicOperations.ZeroMemory(rnd); }
        };
        kfDock.Children.Add(genBtn);
        kfDock.Children.Add(browseBtn);
        kfDock.Children.Add(kfBox);
        body.Children.Add(kfDock);
        body.Children.Add(error);

        ok.Click += (_, _) =>
        {
            if (p1.Password.Length < 10) { error.Text = LocalizationService.T("Setup.ErrShortPw"); return; }
            if (p1.Password != p2.Password) { error.Text = LocalizationService.T("Setup.ErrMismatch"); return; }
            if (PasswordStrength.Evaluate(p1.Password).Level < StrengthLevel.Fair &&
                Msg.Show(w, "This password is weak. Use it anyway?", "Weak password", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            w.DialogResult = true;
        };
        w.Loaded += (_, _) => p1.Focus();
        if (w.ShowDialog() != true) return null;
        var pw = p1.Password;
        p1.Clear();
        p2.Clear();
        byte[]? kf = kfPath != null && File.Exists(kfPath) ? File.ReadAllBytes(kfPath) : null;
        return (pw, kf);
    }
}

public static class CustomDecoyDialog
{
    public static (string Title, string Username, string Url)? Ask(Window owner)
    {
        var w = DialogFactory.Create(owner, LocalizationService.T("Decoy.AddCustom"), out var body, out var ok);
        var tBox = new TextBox { Text = "Production SSH Root" };
        var uBox = new TextBox { Text = "root" };
        var urlBox = new TextBox { Text = "ssh://10.0.10.5:22" };
        body.Children.Add(new TextBlock { Text = LocalizationService.T("Entry.Title"), Margin = new Thickness(0, 0, 0, 4) });
        body.Children.Add(tBox);
        body.Children.Add(new TextBlock { Text = LocalizationService.T("Entry.Username"), Margin = new Thickness(0, 8, 0, 4) });
        body.Children.Add(uBox);
        body.Children.Add(new TextBlock { Text = LocalizationService.T("Entry.Url"), Margin = new Thickness(0, 8, 0, 4) });
        body.Children.Add(urlBox);
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(tBox.Text)) return;
            w.DialogResult = true;
        };
        w.Loaded += (_, _) => { tBox.Focus(); tBox.SelectAll(); };
        return w.ShowDialog() == true ? (tBox.Text.Trim(), uBox.Text.Trim(), urlBox.Text.Trim()) : null;
    }
}
