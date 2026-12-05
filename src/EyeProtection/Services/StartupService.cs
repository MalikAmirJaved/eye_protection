using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace EyeProtection.Services;

/// <summary>
/// Creates and removes per-user login startup entries.
/// </summary>
public sealed class StartupService
{
    private const string WindowsRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsValueName = "Eye Protection";

    public bool TrySetEnabled(bool enabled, out string? error)
    {
        error = null;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                SetWindows(enabled);
            }
            else if (OperatingSystem.IsLinux())
            {
                SetLinux(enabled);
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Could not update the start-with-system setting.", ex);
            error = "Settings were saved, but the start-with-system entry could not be updated: " + ex.Message;
            return false;
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void SetWindows(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(WindowsRunKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(WindowsRunKey, writable: true);

        if (key is null)
        {
            throw new InvalidOperationException("The Windows startup registry key could not be opened.");
        }

        if (!enabled)
        {
            key.DeleteValue(WindowsValueName, throwOnMissingValue: false);
            return;
        }

        var executable = GetExecutablePath();
        key.SetValue(WindowsValueName, $"\"{executable}\" --minimized", RegistryValueKind.String);
    }

    private static void SetLinux(bool enabled)
    {
        var configRoot = Path.GetDirectoryName(AppPaths.ConfigDirectory)
                         ?? Path.Combine(
                             Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                             ".config");

        var autostartDirectory = Path.Combine(configRoot, "autostart");
        var desktopFile = Path.Combine(autostartDirectory, "eye-protection.desktop");

        if (!enabled)
        {
            if (File.Exists(desktopFile))
            {
                File.Delete(desktopFile);
            }

            return;
        }

        Directory.CreateDirectory(autostartDirectory);

        var executable = GetExecutablePath();
        var escapedExecutable = executable
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

        var entry = string.Join('\n', new[]
        {
            "[Desktop Entry]",
            "Type=Application",
            "Name=Eye Protection",
            "Comment=Scheduled focus breaks with a locked screen",
            $"Exec=\"{escapedExecutable}\" --minimized",
            "Icon=eye-protection",
            "Terminal=false",
            "Categories=Utility;",
            "StartupNotify=false",
            "X-GNOME-Autostart-enabled=true",
            string.Empty
        });

        File.WriteAllText(desktopFile, entry, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string GetExecutablePath()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            return processPath;
        }

        var fallbackName = OperatingSystem.IsWindows() ? "eye_protection.exe" : "eye_protection";
        return Path.Combine(AppContext.BaseDirectory, fallbackName);
    }
}
