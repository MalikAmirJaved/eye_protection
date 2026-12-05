using System;
using System.IO;

namespace EyeProtection.Services;

public static class AppPaths
{
    public static string ConfigDirectory { get; } = ResolveConfigDirectory();

    public static string SettingsFile => Path.Combine(ConfigDirectory, "settings.json");

    public static string LogFile => Path.Combine(ConfigDirectory, "eye_protection.log");

    private static string ResolveConfigDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".config");
        }

        return Path.Combine(appData, "eye_protection");
    }
}
