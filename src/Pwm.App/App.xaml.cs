// ============================================================================
// A Project by Studio DLLusion (https://www.dllusion.com)
// Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
//
// Created for the free community, against corporate exploitation.
// Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
// and the official YouTube channel link must remain intact and unaltered
// in all copies and derivative works.
// ============================================================================

using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Pwm.Core;
using Pwm.Core.Storage;
using Pwm.App.Services;
using Pwm.App.Views;

namespace Pwm.App;

public partial class App : Application
{
    public static VaultManager Manager { get; private set; } = null!;
    public static ClipboardService Clipboard { get; private set; } = null!;

    private DispatcherTimer? _idleTimer;
    private DateTime _lastInput = DateTime.UtcNow;
    private MainWindow? _main;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WindowTheme.Register();
        DispatcherUnhandledException += (_, ex) =>
        {
            Msg.Show(ex.Exception.Message, "PWM – Error", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        if (e.Args.Length >= 2 && e.Args[0] == "--render-demo-screenshots")
        {
            DemoScreenshotGenerator.RenderAll(e.Args[1]);
            Shutdown(0);
            return;
        }

        var root = e.Args.Length > 1 && e.Args[0] == "--data" ? e.Args[1] : Workspace.DefaultRoot;
        Manager = new VaultManager(new Workspace(root));
        ThemeService.Load(root);
        LocalizationService.Initialize(root, Manager.Workspace.Settings.Language);
        Clipboard = new ClipboardService(() => Manager.Workspace.Settings.ClipboardClearSeconds);

        Manager.HoneypotTriggered += (_, args) => Dispatcher.BeginInvoke(() =>
            Msg.Show(
                "A protected decoy entry was accessed. All vaults have been locked immediately and the event was recorded in the encrypted audit log.\n\n" +
                $"Entry: {args.Entry.Title}\nAction: {args.Access}\nTime: {DateTime.Now:G}",
                "Security alert", MessageBoxButton.OK, MessageBoxImage.Warning));
        Manager.Locked += (_, _) => Dispatcher.BeginInvoke(OnLocked);

        // Auto-lock: track any keyboard/mouse input inside the app.
        InputManager.Current.PreProcessInput += (_, a) =>
        {
            if (a.StagingItem.Input is KeyboardEventArgs or MouseButtonEventArgs or MouseWheelEventArgs)
                _lastInput = DateTime.UtcNow;
        };
        _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _idleTimer.Tick += (_, _) =>
        {
            var minutes = Manager.Workspace.Settings.AutoLockMinutes;
            if (Manager.IsAnyUnlocked && minutes > 0 && DateTime.UtcNow - _lastInput > TimeSpan.FromMinutes(minutes))
                LockNow();
        };
        _idleTimer.Start();
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        if (!Manager.Workspace.IsInitialized)
        {
            var setup = new SetupWindow();
            if (setup.ShowDialog() != true) { Shutdown(); return; }
            ShowMain();
        }
        else ShowUnlock();
    }

    internal static void InitializeForDemo(VaultManager manager, string root, string languageCode = "en")
    {
        Manager = manager;
        ThemeService.Load(root);
        LocalizationService.Initialize(root, languageCode);
        Clipboard = new ClipboardService(() => Manager.Workspace.Settings.ClipboardClearSeconds);
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if ((e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
            && Manager.Workspace.Settings.LockOnSessionLock)
            Dispatcher.BeginInvoke(LockNow);
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) Dispatcher.BeginInvoke(LockNow);
    }

    public static void LockNow()
    {
        if (Manager.IsAnyUnlocked) Manager.LockAll();
        else ((App)Current).OnLocked();
    }

    private void OnLocked()
    {
        Clipboard.ClearNow();
        if (_main == null) return;
        foreach (Window w in Windows) if (w != _main && w.Owner == _main) w.Close();
        var m = _main;
        _main = null;
        m.Close();
        ShowUnlock();
    }

    public void ShowUnlock()
    {
        var unlock = new UnlockWindow();
        if (unlock.ShowDialog() == true) ShowMain();
        else Shutdown();
    }

    private void ShowMain()
    {
        _lastInput = DateTime.UtcNow;
        _main = new MainWindow();
        _main.Closed += (_, _) =>
        {
            if (_main == null) return; // closed because of lock
            ExitApp();                 // user closed the main window
        };
        _main.Show();
    }

    public void ExitApp()
    {
        _main = null;
        Manager.LockAll();
        Clipboard.ClearNow();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        try { if (Manager?.IsAnyUnlocked == true) Manager.LockAll(); } catch { }
        Clipboard?.ClearNow();
        base.OnExit(e);
    }
}
