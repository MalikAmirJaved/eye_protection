using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using EyeProtection.Models;
using EyeProtection.Services.Platform;
using EyeProtection.ViewModels;
using EyeProtection.Views;

namespace EyeProtection.Services;

/// <summary>
/// Shows one lock window per monitor and keeps input blocked for the break.
/// </summary>
public sealed class LockManager : IDisposable
{
    private readonly Func<Screens?> _screensProvider;
    private readonly IInputBlocker _inputBlocker;
    private readonly SloganDeck _sloganDeck = new();
    private readonly List<LockWindow> _windows = new();
    private readonly List<DispatcherTimer> _refitTimers = new();

    private AppSettings _settings;
    private BreakKind _currentKind = BreakKind.Eye;
    private string _currentSlogan = AppSettings.DefaultSlogan;
    private TimeSpan _currentDuration;
    private bool _active;
    private bool _disposed;

    public LockManager(Func<Screens?> screensProvider, IInputBlocker inputBlocker, AppSettings settings)
    {
        _screensProvider = screensProvider;
        _inputBlocker = inputBlocker;
        _settings = settings;
    }

    public bool IsActive => _active;

    public BreakKind CurrentKind => _currentKind;

    public void Start(TimeSpan duration, BreakKind kind, Action? onWindowsShown = null)
    {
        if (_active || _disposed)
        {
            return;
        }

        _currentDuration = duration;
        _currentKind = kind;
        _currentSlogan = _sloganDeck.Next(kind, _settings);

        var created = new List<LockWindow>();
        try
        {
            BuildWindows(created);
        }
        catch (Exception ex)
        {
            Log.Error("Could not create the lock windows.", ex);
            CloseWindows(created);
            return;
        }

        if (created.Count == 0)
        {
            Log.Error("No lock window could be created; skipping input lock.");
            return;
        }

        _windows.AddRange(created);
        _active = true;

        try
        {
            onWindowsShown?.Invoke();
        }
        catch (Exception ex)
        {
            Log.Error("Could not prepare the desktop for the lock screen.", ex);
        }

        var primary = created[^1];
        // Raise again after other windows are withdrawn. Doing it earlier lets
        // the settings window stay above the overlay.
        var primaryScreen = _screensProvider()?.Primary;
        if (primaryScreen is not null)
        {
            FitNative(primary, primaryScreen);
        }

        primary.Activate();

        try
        {
            var handle = primary.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            _inputBlocker.Activate(handle);
        }
        catch (Exception ex)
        {
            Log.Error("Could not activate the input blocker.", ex);
        }

        Update(duration);
    }

    public void Update(TimeSpan remaining)
    {
        if (!_active)
        {
            return;
        }

        foreach (var window in _windows)
        {
            if (window.DataContext is LockScreenViewModel viewModel)
            {
                viewModel.Update(remaining, _currentDuration);
            }
        }
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        _sloganDeck.Reset();

        foreach (var window in _windows)
        {
            if (window.DataContext is LockScreenViewModel viewModel)
            {
                viewModel.ApplySettings(settings, _currentKind, _currentSlogan);
            }
        }
    }

    public void Stop()
    {
        if (!_active && _windows.Count == 0)
        {
            return;
        }

        _active = false;

        try
        {
            _inputBlocker.Deactivate();
        }
        catch (Exception ex)
        {
            Log.Error("Could not release the input blocker.", ex);
        }

        foreach (var timer in _refitTimers)
        {
            timer.Stop();
        }

        _refitTimers.Clear();
        CloseWindows(_windows);
        _windows.Clear();
    }

    private void BuildWindows(List<LockWindow> created)
    {
        var screens = _screensProvider();
        var all = screens?.All;
        var primary = screens?.Primary;

        if (all is null || all.Count == 0)
        {
            created.Add(CreateFullscreenWindow());
            return;
        }

        var primaryBounds = primary?.Bounds ?? all[0].Bounds;

        foreach (var screen in all)
        {
            if (screen.Bounds == primaryBounds)
            {
                continue;
            }

            created.Add(CreatePositionedWindow(screen));
        }

        created.Add(CreateFullscreenWindow());
    }

    private LockWindow CreateWindow()
    {
        var viewModel = new LockScreenViewModel();
        viewModel.ApplySettings(_settings, _currentKind, _currentSlogan);

        var window = new LockWindow
        {
            DataContext = viewModel,
            WindowStartupLocation = WindowStartupLocation.Manual
        };

        // Avalonia turns CanResize=false into X11 min=max size hints. GNOME then
        // refuses to grow the window, so a fullscreen request stays at the default
        // 75% size (on this machine, 1440x733 at +10+10) and the rest of the
        // desktop stays clickable. Keep resizing enabled and pin the size ourselves.
        window.CanResize = true;
        return window;
    }

    private LockWindow CreateFullscreenWindow()
    {
        var window = CreateWindow();
        window.ReassertFocus = true;

        var screen = _screensProvider()?.Primary;
        if (screen is not null)
        {
            CoverScreen(window, screen);
        }

        window.Show();

        if (screen is not null)
        {
            CoverScreen(window, screen);
            FitNative(window, screen);
            ScheduleRefit(window, screen);
        }

        window.WindowState = WindowState.FullScreen;
        window.Activate();
        return window;
    }

    private LockWindow CreatePositionedWindow(Screen screen)
    {
        var window = CreateWindow();
        CoverScreen(window, screen);
        window.Show();
        CoverScreen(window, screen);
        FitNative(window, screen);
        window.Activate();
        return window;
    }

    private static void CoverScreen(LockWindow window, Screen screen)
    {
        var bounds = screen.Bounds;
        var scaling = screen.Scaling <= 0 ? 1.0 : screen.Scaling;
        var width = Math.Max(1, bounds.Width / scaling);
        var height = Math.Max(1, bounds.Height / scaling);

        window.Position = new PixelPoint(bounds.X, bounds.Y);
        window.MinWidth = width;
        window.MinHeight = height;
        window.MaxWidth = width;
        window.MaxHeight = height;
        window.Width = width;
        window.Height = height;
    }

    private void FitNative(LockWindow window, Screen screen)
    {
        var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        var bounds = screen.Bounds;
        _inputBlocker.FitLockWindow(handle, bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    private void ScheduleRefit(LockWindow window, Screen screen)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _refitTimers.Remove(timer);
            if (_disposed || !window.IsVisible)
            {
                return;
            }

            CoverScreen(window, screen);
            FitNative(window, screen);
            if (window.WindowState != WindowState.FullScreen)
            {
                window.WindowState = WindowState.FullScreen;
            }

            window.Activate();
        };
        _refitTimers.Add(timer);
        timer.Start();
    }

    private static void CloseWindows(IEnumerable<LockWindow> windows)
    {
        foreach (var window in windows)
        {
            try
            {
                window.AllowClose();
                window.Close();
            }
            catch (Exception ex)
            {
                Log.Error("Could not close a lock window.", ex);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }
}
