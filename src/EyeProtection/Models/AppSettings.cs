namespace EyeProtection.Models;

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;
    public const string DefaultSlogan = "You are focusing too much";
    public const int DefaultIntervalMinutes = 20;
    public const int DefaultLockDurationSeconds = 20;
    public const string DefaultBackgroundColor = "#000000";
    public const string ThemeSystem = "system";
    public const string ThemeDark = "dark";
    public const string ThemeLight = "light";
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 480;
    public const int MinLockDurationSeconds = 3;
    public const int MaxLockDurationSeconds = 600;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Slogan { get; set; } = DefaultSlogan;
    public int IntervalMinutes { get; set; } = DefaultIntervalMinutes;
    public int LockDurationSeconds { get; set; } = DefaultLockDurationSeconds;
    public string BackgroundColor { get; set; } = DefaultBackgroundColor;

    /// <summary>
    /// Empty means the break screen picks a contrasting text color.
    /// </summary>
    public string ForegroundColor { get; set; } = string.Empty;

    /// <summary>
    /// system, dark, or light. Controls the settings window, not the break screen.
    /// </summary>
    public string Theme { get; set; } = ThemeSystem;

    public bool StartWithSystem { get; set; }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
