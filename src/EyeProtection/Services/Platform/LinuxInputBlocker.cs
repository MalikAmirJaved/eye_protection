using System;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia.Threading;

namespace EyeProtection.Services.Platform;

/// <summary>
/// Grabs the X11 keyboard and pointer for the duration of the lock.
/// Wayland intentionally does not allow this from a regular application.
/// </summary>
public sealed class LinuxInputBlocker : IInputBlocker
{
    private const int GrabModeAsync = 1;
    private const int GrabSuccess = 0;
    private const int CurrentTime = 0;
    private const uint PointerEventMask =
        (1u << 2) |  // ButtonPress
        (1u << 3);   // ButtonRelease

    [DllImport("libX11.so.6", SetLastError = true)]
    private static extern IntPtr XOpenDisplay(string? displayName);

    [DllImport("libX11.so.6")]
    private static extern IntPtr XDefaultRootWindow(IntPtr display);

    [DllImport("libX11.so.6")]
    private static extern int XGrabKeyboard(
        IntPtr display,
        IntPtr grabWindow,
        [MarshalAs(UnmanagedType.Bool)] bool ownerEvents,
        int pointerMode,
        int keyboardMode,
        ulong time);

    [DllImport("libX11.so.6")]
    private static extern int XGrabPointer(
        IntPtr display,
        IntPtr grabWindow,
        [MarshalAs(UnmanagedType.Bool)] bool ownerEvents,
        uint eventMask,
        int pointerMode,
        int keyboardMode,
        IntPtr confineTo,
        IntPtr cursor,
        ulong time);

    [DllImport("libX11.so.6")]
    private static extern int XUngrabKeyboard(IntPtr display, ulong time);

    [DllImport("libX11.so.6")]
    private static extern int XUngrabPointer(IntPtr display, ulong time);

    [DllImport("libX11.so.6")]
    private static extern int XSync(IntPtr display, [MarshalAs(UnmanagedType.Bool)] bool discard);

    [DllImport("libX11.so.6")]
    private static extern int XCloseDisplay(IntPtr display);

    [DllImport("libX11.so.6")]
    private static extern int XMoveResizeWindow(IntPtr display, IntPtr window, int x, int y, uint width, uint height);

    [DllImport("libX11.so.6")]
    private static extern int XRaiseWindow(IntPtr display, IntPtr window);

    [DllImport("libX11.so.6")]
    private static extern int XUnmapWindow(IntPtr display, IntPtr window);

    [DllImport("libX11.so.6")]
    private static extern int XFlush(IntPtr display);

    [DllImport("libX11.so.6")]
    private static extern int XWarpPointer(
        IntPtr display,
        IntPtr srcWindow,
        IntPtr destWindow,
        int srcX,
        int srcY,
        uint srcWidth,
        uint srcHeight,
        int destX,
        int destY);

    [DllImport("libX11.so.6")]
    private static extern int XSetInputFocus(IntPtr display, IntPtr focus, int revertTo, ulong time);

    [DllImport("libX11.so.6")]
    private static extern int XPending(IntPtr display);

    [DllImport("libX11.so.6")]
    private static extern int XNextEvent(IntPtr display, out XEvent eventReturn);

    [StructLayout(LayoutKind.Sequential, Size = 192)]
    private struct XEvent
    {
        public int Type;
    }

    private const int RevertToParent = 2;

    private IntPtr _display;
    private bool _keyboardGrabbed;
    private bool _pointerGrabbed;
    private bool _active;
    private string? _warning;
    private int _confineWidth;
    private int _confineHeight;
    private DispatcherTimer? _pump;

    public bool IsSupported => OperatingSystem.IsLinux();
    public bool IsActive => _active;

    public string? Warning =>
        _warning ?? (IsWaylandSession() ? WaylandWarning : null);

    private const string WaylandWarning =
        "Wayland session detected. Wayland does not let a normal app capture the keyboard and mouse globally, " +
        "so compositor shortcuts may still work during a break. Use an X11 session for a strict input lock.";

    public void FitLockWindow(IntPtr nativeHandle, int x, int y, int width, int height)
    {
        if (!IsSupported || nativeHandle == IntPtr.Zero || width <= 0 || height <= 0)
        {
            return;
        }

        _confineWidth = width;
        _confineHeight = height;

        // A separate connection so this cannot disturb the grab connection.
        var display = XOpenDisplay(null);
        if (display == IntPtr.Zero)
        {
            Log.Error("XOpenDisplay returned null while fitting the lock window.");
            return;
        }

        try
        {
            XMoveResizeWindow(display, nativeHandle, x, y, (uint)width, (uint)height);
            XRaiseWindow(display, nativeHandle);
            XFlush(display);
            Log.Info($"Fitted lock window 0x{nativeHandle:X} to {width}x{height}+{x}+{y}.");
        }
        catch (Exception ex)
        {
            Log.Error("Could not fit the lock window to the monitor.", ex);
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    public void WithdrawWindow(IntPtr nativeHandle)
    {
        if (!IsSupported || nativeHandle == IntPtr.Zero)
        {
            return;
        }

        var display = XOpenDisplay(null);
        if (display == IntPtr.Zero)
        {
            Log.Error("XOpenDisplay returned null while hiding a window for the lock.");
            return;
        }

        try
        {
            XUnmapWindow(display, nativeHandle);
            XFlush(display);
            Log.Info($"Unmapped window 0x{nativeHandle:X} for the lock.");
        }
        catch (Exception ex)
        {
            Log.Error("Could not unmap a window for the lock.", ex);
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    public void Activate(IntPtr grabWindow)
    {
        if (!IsSupported || _active)
        {
            return;
        }

        _warning = null;

        // A best-effort grab is still useful under XWayland, but native Wayland clients
        // are outside the X11 grab. Keep the warning visible either way.
        try
        {
            _display = XOpenDisplay(null);
            if (_display == IntPtr.Zero)
            {
                _warning = "Could not connect to the X11 display, so the keyboard and mouse could not be locked.";
                Log.Error("XOpenDisplay returned null while activating the input lock.");
                return;
            }

            var window = grabWindow != IntPtr.Zero ? grabWindow : XDefaultRootWindow(_display);

            if (grabWindow != IntPtr.Zero && _confineWidth > 0 && _confineHeight > 0)
            {
                XWarpPointer(
                    _display,
                    IntPtr.Zero,
                    grabWindow,
                    0,
                    0,
                    0,
                    0,
                    _confineWidth / 2,
                    _confineHeight / 2);
                XSetInputFocus(_display, grabWindow, RevertToParent, CurrentTime);
                XFlush(_display);
            }

            var keyboardResult = GrabWithRetry(() =>
                XGrabKeyboard(_display, window, ownerEvents: false, GrabModeAsync, GrabModeAsync, CurrentTime));

            if (keyboardResult == GrabSuccess)
            {
                _keyboardGrabbed = true;
            }
            else
            {
                _warning = $"The X11 keyboard grab failed (code {keyboardResult}). Compositor shortcuts may still work.";
                Log.Error($"XGrabKeyboard failed with code {keyboardResult}.");
            }

            // Confine the pointer to the lock window. Grabbing the root window leaves
            // the rest of an XWayland desktop clickable when the overlay is short of the screen.
            var pointerResult = GrabWithRetry(() =>
                XGrabPointer(
                    _display,
                    window,
                    ownerEvents: false,
                    PointerEventMask,
                    GrabModeAsync,
                    GrabModeAsync,
                    confineTo: window,
                    IntPtr.Zero,
                    CurrentTime));

            if (pointerResult == GrabSuccess)
            {
                _pointerGrabbed = true;
            }
            else
            {
                _warning = $"The X11 pointer grab failed (code {pointerResult}). The mouse may still be usable.";
                Log.Error($"XGrabPointer failed with code {pointerResult}.");
            }

            XSync(_display, discard: false);
            _active = _keyboardGrabbed || _pointerGrabbed;
            if (_active)
            {
                StartPump();
            }

            Log.Info($"Linux input grab active (keyboard={_keyboardGrabbed}, pointer={_pointerGrabbed}, window=0x{window:X}).");
        }
        catch (Exception ex)
        {
            _warning = "The Linux input lockdown could not be started. The lock screen is still shown.";
            Log.Error("Could not activate the Linux input grab.", ex);
        }
    }

    public void Deactivate()
    {
        StopPump();

        if (_display == IntPtr.Zero)
        {
            _active = false;
            _confineWidth = 0;
            _confineHeight = 0;
            return;
        }

        try
        {
            if (_keyboardGrabbed)
            {
                XUngrabKeyboard(_display, CurrentTime);
                _keyboardGrabbed = false;
            }

            if (_pointerGrabbed)
            {
                XUngrabPointer(_display, CurrentTime);
                _pointerGrabbed = false;
            }

            XSync(_display, discard: false);
        }
        catch (Exception ex)
        {
            Log.Error("Could not release the Linux input grab cleanly.", ex);
        }
        finally
        {
            try
            {
                XCloseDisplay(_display);
            }
            catch
            {
                // ignored
            }

            _display = IntPtr.Zero;
            _active = false;
            _confineWidth = 0;
            _confineHeight = 0;
            Log.Info("Linux input grab released.");
        }
    }

    private void StartPump()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            return;
        }

        _pump ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _pump.Tick -= OnPumpTick;
        _pump.Tick += OnPumpTick;
        if (!_pump.IsEnabled)
        {
            _pump.Start();
        }
    }

    private void StopPump()
    {
        if (_pump is null)
        {
            return;
        }

        try
        {
            _pump.Stop();
            _pump.Tick -= OnPumpTick;
        }
        catch
        {
            // The dispatcher may already be shutting down.
        }

        _pump = null;
    }

    private void OnPumpTick(object? sender, EventArgs e)
    {
        if (_display == IntPtr.Zero)
        {
            return;
        }

        try
        {
            while (XPending(_display) > 0)
            {
                XNextEvent(_display, out _);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Could not drain X11 grab events.", ex);
        }
    }

    private static int GrabWithRetry(Func<int> grab)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var result = grab();
            if (result == GrabSuccess || result == 2 || result == 3)
            {
                // Success, GrabInvalidTime, GrabNotViewable: retrying does not help.
                return result;
            }

            Thread.Sleep(40);
        }

        return grab();
    }

    private static bool IsWaylandSession()
    {
        var sessionType = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE");
        return string.Equals(sessionType, "wayland", StringComparison.OrdinalIgnoreCase) ||
               !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
    }

    public void Dispose() => Deactivate();
}
