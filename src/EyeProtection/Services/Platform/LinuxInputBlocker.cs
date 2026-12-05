using System;
using System.Runtime.InteropServices;
using System.Threading;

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
        (1u << 0) |  // KeyPress
        (1u << 1) |  // KeyRelease
        (1u << 2) |  // ButtonPress
        (1u << 3) |  // ButtonRelease
        (1u << 4) |  // EnterWindow
        (1u << 5) |  // LeaveWindow
        (1u << 6);   // PointerMotion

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

    private IntPtr _display;
    private bool _keyboardGrabbed;
    private bool _pointerGrabbed;
    private bool _active;
    private string? _warning;

    public bool IsSupported => OperatingSystem.IsLinux();
    public bool IsActive => _active;

    public string? Warning =>
        _warning ?? (IsWaylandSession() ? WaylandWarning : null);

    private const string WaylandWarning =
        "Wayland session detected. Wayland does not let a normal app capture the keyboard and mouse globally, " +
        "so compositor shortcuts may still work during a break. Use an X11 session for a strict input lock.";

    public void Activate()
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

            var root = XDefaultRootWindow(_display);

            var keyboardResult = GrabWithRetry(() =>
                XGrabKeyboard(_display, root, ownerEvents: false, GrabModeAsync, GrabModeAsync, CurrentTime));

            if (keyboardResult == GrabSuccess)
            {
                _keyboardGrabbed = true;
            }
            else
            {
                _warning = $"The X11 keyboard grab failed (code {keyboardResult}). Compositor shortcuts may still work.";
                Log.Error($"XGrabKeyboard failed with code {keyboardResult}.");
            }

            var pointerResult = XGrabPointer(
                _display,
                root,
                ownerEvents: false,
                PointerEventMask,
                GrabModeAsync,
                GrabModeAsync,
                IntPtr.Zero,
                IntPtr.Zero,
                CurrentTime);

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
            Log.Info($"Linux input grab active (keyboard={_keyboardGrabbed}, pointer={_pointerGrabbed}).");
        }
        catch (Exception ex)
        {
            _warning = "The Linux input lockdown could not be started. The lock screen is still shown.";
            Log.Error("Could not activate the Linux input grab.", ex);
        }
    }

    public void Deactivate()
    {
        if (_display == IntPtr.Zero)
        {
            _active = false;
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
            Log.Info("Linux input grab released.");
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
