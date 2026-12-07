using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using EyeProtection.Models;

namespace EyeProtection.Services;

/// <summary>
/// Enables GNOME top-bar helpers using UUIDs from shared/product.json.
/// </summary>
public static class LinuxDesktopIntegration
{
    public static string AppIndicatorUuid => ProductCatalog.AppIndicatorUuid;
    public static string PanelExtensionUuid => ProductCatalog.ExtensionUuid;

    public static bool IsGnomeSession =>
        OperatingSystem.IsLinux() &&
        (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? string.Empty)
            .Contains("GNOME", StringComparison.OrdinalIgnoreCase);

    public static bool EnsurePanelSupport()
    {
        if (!OperatingSystem.IsLinux() || !IsGnomeSession)
        {
            return false;
        }

        var changed = false;
        changed |= TryEnableExtension(AppIndicatorUuid);
        changed |= TryEnableExtension(PanelExtensionUuid);
        return changed;
    }

    public static bool IsStatusNotifierAvailable()
    {
        if (!OperatingSystem.IsLinux())
        {
            return true;
        }

        try
        {
            var start = new ProcessStartInfo
            {
                FileName = "busctl",
                Arguments = "--user status org.kde.StatusNotifierWatcher",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(start);
            if (process is null)
            {
                return false;
            }

            process.WaitForExit(1500);
            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryEnableExtension(string uuid)
    {
        if (string.IsNullOrWhiteSpace(uuid) || !ExtensionExists(uuid))
        {
            return false;
        }

        try
        {
            var enabled = ReadEnabledExtensions();
            if (enabled.Contains(uuid, StringComparer.Ordinal))
            {
                return false;
            }

            if (Run("gnome-extensions", $"enable {uuid}") == 0)
            {
                Log.Info($"Enabled GNOME extension {uuid}.");
                return true;
            }

            enabled.Add(uuid);
            var serialized = "[" + string.Join(", ", enabled.Select(u => $"'{EscapeGSettings(u)}'")) + "]";
            if (Run("gsettings", $"set org.gnome.shell enabled-extensions \"{serialized}\"") == 0)
            {
                Log.Info($"Added GNOME extension {uuid} through gsettings.");
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Could not enable GNOME extension {uuid}.", ex);
        }

        return false;
    }

    private static bool ExtensionExists(string uuid)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Directory.Exists(Path.Combine("/usr/share/gnome-shell/extensions", uuid)) ||
               Directory.Exists(Path.Combine(home, ".local", "share", "gnome-shell", "extensions", uuid));
    }

    private static System.Collections.Generic.List<string> ReadEnabledExtensions()
    {
        var result = new System.Collections.Generic.List<string>();
        try
        {
            var output = Capture("gsettings", "get org.gnome.shell enabled-extensions");
            if (string.IsNullOrWhiteSpace(output) || output.Contains("@as []", StringComparison.Ordinal))
            {
                return result;
            }

            foreach (var part in output.Split('\''))
            {
                var value = part.Trim();
                if (value.Contains('@', StringComparison.Ordinal))
                {
                    result.Add(value);
                }
            }
        }
        catch
        {
            // ignored
        }

        return result;
    }

    private static string EscapeGSettings(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);

    private static int Run(string fileName, string arguments)
    {
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(start);
            if (process is null)
            {
                return 1;
            }

            process.WaitForExit(4000);
            return process.ExitCode;
        }
        catch
        {
            return 1;
        }
    }

    private static string Capture(string fileName, string arguments)
    {
        var start = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(start);
        if (process is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.Append(process.StandardOutput.ReadToEnd());
        process.WaitForExit(2000);
        return builder.ToString().Trim();
    }
}
