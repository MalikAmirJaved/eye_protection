using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using EyeProtection.Models;
using EyeProtection.Services.Platform;
using EyeProtection.ViewModels;
using EyeProtection.Views;

namespace EyeProtection.Services;

public sealed class AppController : IDisposable
{
    private readonly SettingsService _settingsService = new();
    private readonly StartupService _startupService = new();
    private readonly IInputBlocker _inputBlocker;

    private SettingsWindow? _window;
    private SettingsViewModel? _viewModel;
    private TrayIcon? _trayIcon;
    private NativeMenuItem? _pauseMenuItem;
    private bool _disposed;
    private bool _quitting;
    private bool _restoreSettingsAfterLock;

    public AppController()
    {
        Settings = _settingsService.Load();
        _inputBlocker = InputBlockerFactory.Create();

        Timer = new FocusTimerService
        {
            Interval = TimeSpan.FromMinutes(Settings.IntervalMinutes),
            LockDuration = TimeSpan.FromSeconds(Settings.LockDurationSeconds)
        };

        LockManager = new LockManager(GetScreens, _inputBlocker, Settings);

        Timer.LockStarted += OnLockStarted;
        Timer.LockEnded += OnLockEnded;
        Timer.Tick += OnTimerTick;
        Timer.StateChanged += OnTimerStateChanged;
    }

    public AppSettings Settings { get; private set; }

    public FocusTimerService Timer { get; }

    public LockManager LockManager { get; }

    public IInputBlocker InputBlocker => _inputBlocker;

    public SettingsService SettingsService => _settingsService;

    public void Attach(SettingsWindow window, SettingsViewModel viewModel)
    {
        _window = window;
        _viewModel = viewModel;
    }

    public void Start()
    {
        Timer.Start();
        CreateTrayIcon();
        UpdatePauseMenuText();

        if (!_startupService.TrySetEnabled(Settings.StartWithSystem, out var startupError) &&
            startupError is not null)
        {
            Log.Error(startupError);
        }
    }

    public void ShowSettings()
    {
        _window?.ShowSettings();
    }

    /// <summary>
    /// Saves and applies settings. Returns an error message when a non-critical
    /// part (currently the startup entry) could not be updated.
    /// </summary>
    public string? SaveSettings(AppSettings settings)
    {
        var normalized = SettingsService.Normalize(settings);

        try
        {
            _settingsService.Save(normalized);
        }
        catch (Exception ex)
        {
            Log.Error("Could not save settings.", ex);
            return "Settings could not be saved: " + ex.Message;
        }

        Settings = normalized;
        ThemeService.Apply(normalized.Theme);
        Timer.Interval = TimeSpan.FromMinutes(normalized.IntervalMinutes);
        Timer.LockDuration = TimeSpan.FromSeconds(normalized.LockDurationSeconds);
        Timer.ResetSchedule();
        LockManager.ApplySettings(normalized);

        if (!_startupService.TrySetEnabled(normalized.StartWithSystem, out var startupError))
        {
            return startupError ?? "The start-with-system setting could not be updated.";
        }

        return null;
    }

    /// <summary>
    /// Persists only the sign-in flag and updates the platform startup entry.
    /// The break schedule is left alone.
    /// </summary>
    public string? SetStartWithSystem(bool enabled)
    {
        var updated = Settings.Clone();
        updated.StartWithSystem = enabled;
        var normalized = SettingsService.Normalize(updated);

        try
        {
            _settingsService.Save(normalized);
        }
        catch (Exception ex)
        {
            Log.Error("Could not save the sign-in setting.", ex);
            return "The sign-in setting could not be saved: " + ex.Message;
        }

        Settings = normalized;

        if (!_startupService.TrySetEnabled(normalized.StartWithSystem, out var startupError))
        {
            return startupError ?? "The sign-in entry could not be updated.";
        }

        return null;
    }

    /// <summary>
    /// Persists the settings-window theme and applies it immediately.
    /// The break schedule is left alone.
    /// </summary>
    public string? SetTheme(string theme)
    {
        var updated = Settings.Clone();
        updated.Theme = ThemeService.Normalize(theme);
        var normalized = SettingsService.Normalize(updated);

        try
        {
            _settingsService.Save(normalized);
        }
        catch (Exception ex)
        {
            Log.Error("Could not save the appearance setting.", ex);
            return "The appearance setting could not be saved: " + ex.Message;
        }

        Settings = normalized;
        ThemeService.Apply(normalized.Theme);
        return null;
    }

    public void Quit()
    {
        if (_quitting)
        {
            return;
        }

        _quitting = true;

        try
        {
            Timer.Stop();
        }
        catch (Exception ex)
        {
            Log.Error("Could not stop the timer during shutdown.", ex);
        }

        try
        {
            LockManager.Stop();
        }
        catch (Exception ex)
        {
            Log.Error("Could not stop the lock manager during shutdown.", ex);
        }

        DestroyTrayIcon();

        if (_window is not null)
        {
            _window.AllowClose();
            _window.Close();
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private Screens? GetScreens() => _window?.Screens;

    private void OnLockStarted(object? sender, LockStartedEventArgs e)
    {
        LockManager.Start(e.Duration, HideSettingsForLock);
    }

    private void OnLockEnded(object? sender, EventArgs e)
    {
        LockManager.Stop();
        if (!_restoreSettingsAfterLock || _quitting)
        {
            _restoreSettingsAfterLock = false;
            return;
        }

        _restoreSettingsAfterLock = false;
        _window?.ShowSettings();
    }

    private void HideSettingsForLock()
    {
        if (_window is not { IsVisible: true })
        {
            _restoreSettingsAfterLock = false;
            return;
        }

        _restoreSettingsAfterLock = true;
        var handle = _window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        _window.Hide();
        // Hide() does not always unmap the X11 window under XWayland, so the
        // settings window can stay painted above the lock screen.
        InputBlocker.WithdrawWindow(handle);
        Log.Info($"Hid the settings window for the lock (visible={_window.IsVisible}, xid=0x{handle:X}).");
    }

    private void OnTimerTick(object? sender, FocusTickEventArgs e)
    {
        if (e.LockRemaining is { } remaining)
        {
            LockManager.Update(remaining);
        }
    }

    private void OnTimerStateChanged(object? sender, EventArgs e)
    {
        UpdatePauseMenuText();
    }

    private void CreateTrayIcon()
    {
        try
        {
            var iconUri = new Uri("avares://eye_protection/Assets/icon.png");
            using var stream = AssetLoader.Open(iconUri);

            var tray = new TrayIcon
            {
                Icon = new WindowIcon(stream),
                ToolTipText = "Eye Protection",
                IsVisible = false
            };

            var menu = new NativeMenu();

            var openItem = new NativeMenuItem("Open settings");
            openItem.Click += (_, _) => ShowSettings();
            menu.Add(openItem);

            _pauseMenuItem = new NativeMenuItem("Pause");
            _pauseMenuItem.Click += (_, _) =>
            {
                Timer.TogglePause();
                UpdatePauseMenuText();
            };
            menu.Add(_pauseMenuItem);

            var lockNowItem = new NativeMenuItem("Lock now");
            lockNowItem.Click += (_, _) => Timer.LockNow();
            menu.Add(lockNowItem);

            menu.Add(new NativeMenuItemSeparator());

            var quitItem = new NativeMenuItem("Quit");
            quitItem.Click += (_, _) => Quit();
            menu.Add(quitItem);

            tray.Menu = menu;
            tray.Clicked += (_, _) => ShowSettings();
            tray.IsVisible = true;
            _trayIcon = tray;
        }
        catch (Exception ex)
        {
            Log.Error("The system tray icon is unavailable; relaunch the app to reopen settings.", ex);
        }
    }

    private void UpdatePauseMenuText()
    {
        if (_pauseMenuItem is not null)
        {
            _pauseMenuItem.Header = Timer.IsPaused ? "Resume" : "Pause";
        }
    }

    private void DestroyTrayIcon()
    {
        if (_trayIcon is null)
        {
            return;
        }

        try
        {
            _trayIcon.IsVisible = false;
            _trayIcon.Dispose();
        }
        catch (Exception ex)
        {
            Log.Error("Could not dispose the tray icon.", ex);
        }
        finally
        {
            _trayIcon = null;
            _pauseMenuItem = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        Timer.LockStarted -= OnLockStarted;
        Timer.LockEnded -= OnLockEnded;
        Timer.Tick -= OnTimerTick;
        Timer.StateChanged -= OnTimerStateChanged;

        Timer.Dispose();
        LockManager.Dispose();
        _viewModel?.Dispose();
        DestroyTrayIcon();
    }
}
