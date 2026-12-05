using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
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
    private readonly List<LockWindow> _windows = new();

    private AppSettings _settings;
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

    public void Start(TimeSpan duration)
    {
        if (_active || _disposed)
        {
            return;
        }

        _currentDuration = duration;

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
            _inputBlocker.Activate();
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

        foreach (var window in _windows)
        {
            if (window.DataContext is LockScreenViewModel viewModel)
            {
                viewModel.ApplySettings(settings);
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
        viewModel.ApplySettings(_settings);

        return new LockWindow
        {
            DataContext = viewModel,
            WindowStartupLocation = WindowStartupLocation.Manual
        };
    }

    private LockWindow CreateFullscreenWindow()
    {
        var window = CreateWindow();
        window.ReassertFocus = true;
        window.WindowState = WindowState.FullScreen;
        window.Show();
        window.Activate();
        return window;
    }

    private LockWindow CreatePositionedWindow(Screen screen)
    {
        var window = CreateWindow();
        var bounds = screen.Bounds;
        var scaling = screen.Scaling <= 0 ? 1.0 : screen.Scaling;

        window.Position = new PixelPoint(bounds.X, bounds.Y);
        window.Width = Math.Max(1, bounds.Width / scaling);
        window.Height = Math.Max(1, bounds.Height / scaling);
        window.Show();

        // Re-apply after the platform window exists so multi-DPI setups land correctly.
        window.Position = new PixelPoint(bounds.X, bounds.Y);
        window.Activate();
        return window;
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
