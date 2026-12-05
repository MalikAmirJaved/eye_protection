using System;

namespace EyeProtection.Services.Platform;

public static class InputBlockerFactory
{
    public static IInputBlocker Create()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsInputBlocker();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxInputBlocker();
        }

        return new NullInputBlocker();
    }
}
