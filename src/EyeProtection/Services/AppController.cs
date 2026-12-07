using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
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
    private DispatcherTimer? _trayRetryTimer;
    private int _trayRetryAttempts;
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

    public string AppVersion => ProductCatalog.Version;

    public void Attach(SettingsWindow window, SettingsViewModel viewModel)
    {
        _window = window;
        _viewModel = viewModel;
    }

    public void Start()
    {
        Timer.Start();

        if (OperatingSystem.IsLinux())
        {
            try
            {
                if (LinuxDesktopIntegration.EnsurePanelSupport())
                {
                    Log.Info("Enabled GNOME top-bar helpers for Eye Protection.");
                }
            }
            catch (Exception ex)
            {
                Log.Error("Could not prepare the Linux top-bar helpers.", ex);
            }
        }

        CreateTrayIcon();
        UpdatePauseMenuText();
        UpdateTrayTooltip();
        ScheduleTrayRetryIfNeeded();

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

    public void HandleCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command) || _quitting)
        {
            return;
        }

        command = command.Trim();

        if (string.Equals(command, InstanceCommand.Show, StringComparison.OrdinalIgnoreCase))
        {
            ShowSettings();
            return;
        }

        if (string.Equals(command, InstanceCommand.TogglePause, StringComparison.OrdinalIgnoreCase))
        {
            Timer.TogglePause();
            UpdatePauseMenuText();
            UpdateTrayTooltip();
            _viewModel?.RefreshFromController();
            return;
        }

        if (string.Equals(command, InstanceCommand.LockNow, StringComparison.OrdinalIgnoreCase))
        {
            Timer.LockNow();
            return;
        }

        if (string.Equals(command, InstanceCommand.Quit, StringComparison.OrdinalIgnoreCase))
        {
            Quit();
            return;
        }

        if (command.StartsWith(InstanceCommand.SetThemePrefix, StringComparison.OrdinalIgnoreCase))
        {
            var theme = command[InstanceCommand.SetThemePrefix.Length..];
            var error = SetTheme(theme);
            if (error is not null)
            {
                Log.Error(error);
            }

            _viewModel?.RefreshFromController();
            ShowSettings();
            return;
        }

        if (command.StartsWith(InstanceCommand.SetBackgroundPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var hex = command[InstanceCommand.SetBackgroundPrefix.Length..];
            var error = SetBackgroundColor(hex);
            if (error is not null)
            {
                Log.Error(error);
            }

            _viewModel?.RefreshFromController();
            ShowSettings();
            return;
        }

        if (command.StartsWith(InstanceCommand.SetStartupPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var value = command[InstanceCommand.SetStartupPrefix.Length..].Trim();
            var enabled = InstanceCommand.IsTrueFlag(value);
            var error = SetStartWithSystem(enabled);
            if (error is not null)
            {
                Log.Error(error);
            }

            _viewModel?.RefreshFromController();
            return;
        }

        ShowSettings();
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
        UpdateTrayTooltip();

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

    public string? SetBackgroundColor(string hex)
    {
        if (!ColorUtility.TryNormalizeHex(hex, out var normalizedHex))
        {
            return "Use a six-digit color such as #000000.";
        }

        var updated = Settings.Clone();
        updated.BackgroundColor = normalizedHex;
        return SaveSettings(updated);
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

        StopTrayRetry();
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
        UpdateTrayTooltip();
    }

    private void OnLockEnded(object? sender, EventArgs e)
    {
        LockManager.Stop();
        UpdateTrayTooltip();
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

        UpdateTrayTooltip();
    }

    private void OnTimerStateChanged(object? sender, EventArgs e)
    {
        UpdatePauseMenuText();
        UpdateTrayTooltip();
    }

    private void CreateTrayIcon()
    {
        DestroyTrayIcon();

        try
        {
            var iconUri = new Uri("avares://eye_protection/Assets/icon.png");
            using var stream = AssetLoader.Open(iconUri);

            var tray = new TrayIcon
            {
                Icon = new WindowIcon(stream),
                ToolTipText = BuildTrayTooltip(),
                IsVisible = false
            };

            var menu = new NativeMenu();

            var openItem = new NativeMenuItem("Open settings");
            openItem.Click += (_, _) => ShowSettings();
            menu.Add(openItem);

            _pauseMenuItem = new NativeMenuItem(Timer.IsPaused ? "Resume" : "Pause");
            _pauseMenuItem.Click += (_, _) =>
            {
                Timer.TogglePause();
                UpdatePauseMenuText();
                UpdateTrayTooltip();
            };
            menu.Add(_pauseMenuItem);

            var lockNowItem = new NativeMenuItem("Test break now");
            lockNowItem.Click += (_, _) => Timer.LockNow();
            menu.Add(lockNowItem);

            menu.Add(new NativeMenuItemSeparator());

            var appearance = new NativeMenuItem("Appearance");
            var appearanceMenu = new NativeMenu();
            foreach (var theme in ProductCatalog.Themes)
            {
                AddThemeItem(appearanceMenu, theme.Label, theme.Id);
            }

            appearance.Menu = appearanceMenu;
            menu.Add(appearance);

            var colors = new NativeMenuItem("Break color");
            var colorMenu = new NativeMenu();
            foreach (var color in ProductCatalog.BreakColors)
            {
                var item = new NativeMenuItem(color.Name);
                var selectedHex = color.Hex;
                item.Click += (_, _) =>
                {
                    var error = SetBackgroundColor(selectedHex);
                    if (error is not null)
                    {
                        Log.Error(error);
                        return;
                    }

                    _viewModel?.RefreshFromController();
                };
                colorMenu.Add(item);
            }

            colors.Menu = colorMenu;
            menu.Add(colors);

            menu.Add(new NativeMenuItemSeparator());

            var startupItem = new NativeMenuItem(
                Settings.StartWithSystem ? "Stop starting at sign-in" : "Start when you sign in");
            startupItem.Click += (_, _) =>
            {
                var error = SetStartWithSystem(!Settings.StartWithSystem);
                if (error is not null)
                {
                    Log.Error(error);
                    return;
                }

                DestroyTrayIcon();
                CreateTrayIcon();
                _viewModel?.RefreshFromController();
            };
            menu.Add(startupItem);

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
            Log.Error("The system tray icon is unavailable; use the Eye Protection top-bar menu or relaunch settings.", ex);
        }
    }

    private void AddThemeItem(NativeMenu menu, string label, string theme)
    {
        var item = new NativeMenuItem(label);
        item.Click += (_, _) =>
        {
            var error = SetTheme(theme);
            if (error is not null)
            {
                Log.Error(error);
                return;
            }

            _viewModel?.RefreshFromController();
        };
        menu.Add(item);
    }

    private void ScheduleTrayRetryIfNeeded()
    {
        if (!OperatingSystem.IsLinux() || LinuxDesktopIntegration.IsStatusNotifierAvailable())
        {
            return;
        }

        StopTrayRetry();
        _trayRetryAttempts = 0;
        _trayRetryTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(4)
        };
        _trayRetryTimer.Tick += (_, _) =>
        {
            _trayRetryAttempts++;
            LinuxDesktopIntegration.EnsurePanelSupport();

            if (LinuxDesktopIntegration.IsStatusNotifierAvailable())
            {
                CreateTrayIcon();
                UpdatePauseMenuText();
                UpdateTrayTooltip();
                StopTrayRetry();
                Log.Info("System tray icon became available after enabling AppIndicators.");
                return;
            }

            if (_trayRetryAttempts >= 8)
            {
                StopTrayRetry();
                Log.Info("StatusNotifierWatcher is still unavailable. Use the Eye Protection GNOME top-bar menu.");
            }
        };
        _trayRetryTimer.Start();
    }

    private void StopTrayRetry()
    {
        if (_trayRetryTimer is null)
        {
            return;
        }

        _trayRetryTimer.Stop();
        _trayRetryTimer = null;
    }

    private void UpdatePauseMenuText()
    {
        if (_pauseMenuItem is not null)
        {
            _pauseMenuItem.Header = Timer.IsPaused ? "Resume" : "Pause";
        }
    }

    private void UpdateTrayTooltip()
    {
        if (_trayIcon is null)
        {
            return;
        }

        try
        {
            _trayIcon.ToolTipText = BuildTrayTooltip();
        }
        catch
        {
            // Some tray hosts reject rapid tooltip updates.
        }
    }

    private string BuildTrayTooltip()
    {
        if (Timer.IsLocked)
        {
            var remaining = Timer.LockTimeRemaining ?? TimeSpan.Zero;
            return $"Eye Protection · break · {FormatClock(remaining)} left";
        }

        if (Timer.IsPaused)
        {
            return "Eye Protection · paused";
        }

        if (Timer.TimeUntilNextBreak is { } next)
        {
            return $"Eye Protection · next break in {FormatClock(next)}";
        }

        return $"Eye Protection {AppVersion}";
    }

    private static string FormatClock(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        return value.TotalHours >= 1
            ? $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}"
            : $"{value.Minutes:00}:{value.Seconds:00}";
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

        StopTrayRetry();
        Timer.Dispose();
        LockManager.Dispose();
        _viewModel?.Dispose();
        DestroyTrayIcon();
    }
}
