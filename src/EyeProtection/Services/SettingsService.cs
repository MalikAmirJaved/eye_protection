using System;
using System.IO;
using System.Text.Json;
using EyeProtection.Models;

namespace EyeProtection.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly object _sync = new();

    public string SettingsPath => AppPaths.SettingsFile;

    public AppSettings Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    var defaults = new AppSettings();
                    Save(defaults);
                    return defaults;
                }

                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                return Normalize(settings ?? new AppSettings());
            }
            catch (Exception ex)
            {
                Log.Error("Could not load settings; restoring defaults.", ex);
                TryPreserveCorruptFile();

                var defaults = new AppSettings();
                try
                {
                    Save(defaults);
                }
                catch (Exception saveError)
                {
                    Log.Error("Could not write default settings.", saveError);
                }

                return defaults;
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_sync)
        {
            var normalized = Normalize(settings);
            Directory.CreateDirectory(AppPaths.ConfigDirectory);

            var json = JsonSerializer.Serialize(normalized, JsonOptions);
            var temporaryPath = SettingsPath + ".tmp";

            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, SettingsPath, overwrite: true);
        }
    }

    public static AppSettings Normalize(AppSettings settings)
    {
        var slogan = settings.Slogan?.Trim();
        if (string.IsNullOrWhiteSpace(slogan))
        {
            slogan = AppSettings.DefaultSlogan;
        }

        if (slogan.Length > 160)
        {
            slogan = slogan[..160];
        }

        var backgroundColor = settings.BackgroundColor;
        if (!ColorUtility.TryNormalizeHex(backgroundColor, out var normalizedColor))
        {
            normalizedColor = AppSettings.DefaultBackgroundColor;
        }

        var foregroundColor = string.Empty;
        if (ColorUtility.TryNormalizeHex(settings.ForegroundColor, out var normalizedForeground))
        {
            foregroundColor = normalizedForeground;
        }

        var bodySlogan = settings.BodySlogan?.Trim();
        if (string.IsNullOrWhiteSpace(bodySlogan))
        {
            bodySlogan = AppSettings.DefaultBodySlogan;
        }

        if (bodySlogan.Length > 160)
        {
            bodySlogan = bodySlogan[..160];
        }

        var bodyBackgroundColor = settings.BodyBackgroundColor;
        if (!ColorUtility.TryNormalizeHex(bodyBackgroundColor, out var normalizedBodyBackground))
        {
            normalizedBodyBackground = AppSettings.DefaultBodyBackgroundColor;
        }

        var bodyForegroundColor = string.Empty;
        if (ColorUtility.TryNormalizeHex(settings.BodyForegroundColor, out var normalizedBodyForeground))
        {
            bodyForegroundColor = normalizedBodyForeground;
        }

        return new AppSettings
        {
            SchemaVersion = AppSettings.CurrentSchemaVersion,
            Slogan = slogan,
            IntervalMinutes = Math.Clamp(
                settings.IntervalMinutes,
                AppSettings.MinIntervalMinutes,
                AppSettings.MaxIntervalMinutes),
            LockDurationSeconds = Math.Clamp(
                settings.LockDurationSeconds,
                AppSettings.MinLockDurationSeconds,
                AppSettings.MaxLockDurationSeconds),
            BackgroundColor = normalizedColor,
            ForegroundColor = foregroundColor,
            Theme = ThemeService.Normalize(settings.Theme),
            StartWithSystem = settings.StartWithSystem,
            BodyBreakEnabled = settings.BodyBreakEnabled,
            BodyIntervalHours = Math.Clamp(
                settings.BodyIntervalHours,
                AppSettings.MinBodyIntervalHours,
                AppSettings.MaxBodyIntervalHours),
            BodyDurationMinutes = Math.Clamp(
                settings.BodyDurationMinutes,
                AppSettings.MinBodyDurationMinutes,
                AppSettings.MaxBodyDurationMinutes),
            BodySlogan = bodySlogan,
            BodyBackgroundColor = normalizedBodyBackground,
            BodyForegroundColor = bodyForegroundColor
        };
    }

    private void TryPreserveCorruptFile()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return;
            }

            var backup = Path.Combine(
                AppPaths.ConfigDirectory,
                $"settings.invalid-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json");
            File.Copy(SettingsPath, backup, overwrite: false);
        }
        catch (Exception ex)
        {
            Log.Error("Could not preserve the unreadable settings file.", ex);
        }
    }
}
