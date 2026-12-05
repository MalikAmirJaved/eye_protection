using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml;

namespace EyeProtection.Services;

/// <summary>
/// Creates and removes per-user login startup entries.
/// </summary>
public sealed class StartupService
{
    private const string WindowsRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WindowsValueName = "Eye Protection";
    private const string LinuxDesktopFileName = "eye-protection.desktop";
    private const string LinuxUnitName = "eye-protection.service";
    private const string MacLaunchAgentName = "com.eyeprotection.eye-protection.plist";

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
            else if (OperatingSystem.IsMacOS())
            {
                SetMac(enabled);
            }
            else if (enabled)
            {
                throw new PlatformNotSupportedException(
                    "Automatic sign-in is not available on this operating system.");
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Could not update the start-with-system setting.", ex);
            error = "Settings were saved, but the sign-in entry could not be updated: " + ex.Message;
            return false;
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void SetWindows(bool enabled)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(WindowsRunKey, writable: true)
                        ?? Microsoft.Win32.Registry.CurrentUser.CreateSubKey(WindowsRunKey, writable: true);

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
        key.SetValue(WindowsValueName, $"\"{executable}\" --minimized", Microsoft.Win32.RegistryValueKind.String);
    }

    private static void SetLinux(bool enabled)
    {
        var configRoot = Path.GetDirectoryName(AppPaths.ConfigDirectory)
                         ?? Path.Combine(
                             Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                             ".config");

        var desktopFile = Path.Combine(configRoot, "autostart", LinuxDesktopFileName);
        var unitFile = Path.Combine(configRoot, "systemd", "user", LinuxUnitName);

        if (!enabled)
        {
            TrySystemctl("disable", LinuxUnitName);
            DeleteIfExists(desktopFile);
            DeleteIfExists(unitFile);
            TrySystemctl("daemon-reload");
            return;
        }

        var executable = GetExecutablePath();
        WriteLinuxDesktopFile(desktopFile, executable);
        WriteLinuxSystemdUnit(unitFile, executable);
        TrySystemctl("daemon-reload");
        TrySystemctl("enable", LinuxUnitName);
    }

    private static void SetMac(bool enabled)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var plistPath = Path.Combine(home, "Library", "LaunchAgents", MacLaunchAgentName);

        if (!enabled)
        {
            DeleteIfExists(plistPath);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(plistPath)!);
        WriteMacLaunchAgent(plistPath, GetExecutablePath());
    }

    private static void WriteLinuxDesktopFile(string desktopFile, string executable)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(desktopFile)!);

        var escapedExecutable = executable
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

        var entry = string.Join('\n', new[]
        {
            "[Desktop Entry]",
            "Type=Application",
            "Version=1.0",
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

    private static void WriteLinuxSystemdUnit(string unitFile, string executable)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(unitFile)!);

        var exec = executable
            .Replace("%", "%%", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

        var unit = string.Join('\n', new[]
        {
            "[Unit]",
            "Description=Eye Protection",
            "After=graphical-session.target",
            "PartOf=graphical-session.target",
            string.Empty,
            "[Service]",
            "Type=simple",
            $"ExecStart=\"{exec}\" --minimized",
            "Restart=on-failure",
            "RestartSec=3",
            string.Empty,
            "[Install]",
            "WantedBy=graphical-session.target",
            string.Empty
        });

        File.WriteAllText(unitFile, unit, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void WriteMacLaunchAgent(string plistPath, string executable)
    {
        var settings = new XmlWriterSettings
        {
            Indent = true,
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            OmitXmlDeclaration = false
        };

        using var stream = File.Create(plistPath);
        using var writer = XmlWriter.Create(stream, settings);
        writer.WriteStartDocument();
        writer.WriteDocType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null);
        writer.WriteStartElement("plist");
        writer.WriteAttributeString("version", "1.0");
        writer.WriteStartElement("dict");

        WriteKey(writer, "Label");
        writer.WriteElementString("string", "com.eyeprotection.eye-protection");

        WriteKey(writer, "ProgramArguments");
        writer.WriteStartElement("array");
        writer.WriteElementString("string", executable);
        writer.WriteElementString("string", "--minimized");
        writer.WriteEndElement();

        WriteKey(writer, "RunAtLoad");
        writer.WriteElementString("true", string.Empty);

        WriteKey(writer, "LimitLoadToSessionType");
        writer.WriteStartElement("array");
        writer.WriteElementString("string", "Aqua");
        writer.WriteEndElement();

        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteKey(XmlWriter writer, string name)
    {
        writer.WriteElementString("key", name);
    }

    private static void TrySystemctl(params string[] args)
    {
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = "systemctl",
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };

            start.ArgumentList.Add("--user");
            foreach (var arg in args)
            {
                start.ArgumentList.Add(arg);
            }

            using var process = Process.Start(start);
            if (process is null)
            {
                return;
            }

            if (!process.WaitForExit(5000))
            {
                Log.Error("systemctl did not finish. The desktop sign-in entry is still updated.");
                return;
            }

            if (process.ExitCode != 0)
            {
                var stderr = process.StandardError.ReadToEnd().Trim();
                Log.Error($"systemctl {string.Join(' ', args)} exited {process.ExitCode}. {stderr}".Trim());
            }
        }
        catch (Exception ex)
        {
            Log.Error("systemctl is unavailable. The desktop sign-in entry is still updated.", ex);
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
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
