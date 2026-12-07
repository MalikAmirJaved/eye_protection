using System;

namespace EyeProtection.Services.Platform;

public sealed class NullInputBlocker : IInputBlocker
{
    public bool IsSupported => false;
    public bool IsActive => false;

    public string? Warning =>
        OperatingSystem.IsMacOS()
            ? "Input locking is not implemented on macOS. The break overlay is still shown."
            : "Input locking is not supported on this platform. The break overlay is still shown.";

    public void Activate(IntPtr grabWindow)
    {
    }

    public void Deactivate()
    {
    }

    public void Dispose()
    {
    }
}
