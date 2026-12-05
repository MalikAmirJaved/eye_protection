using System;

namespace EyeProtection.Services.Platform;

public interface IInputBlocker : IDisposable
{
    bool IsSupported { get; }
    bool IsActive { get; }
    string? Warning { get; }

    /// <param name="grabWindow">
    /// Native window that should own the grab. Zero lets the platform choose.
    /// </param>
    void Activate(IntPtr grabWindow);

    void Deactivate();

    /// <summary>
    /// Move a native lock window over a monitor. Used where the window manager
    /// will not do that itself. The default implementation does nothing.
    /// </summary>
    void FitLockWindow(IntPtr nativeHandle, int x, int y, int width, int height)
    {
    }

    /// <summary>
    /// Unmap a native window for the duration of the lock. The default does nothing.
    /// </summary>
    void WithdrawWindow(IntPtr nativeHandle)
    {
    }
}
