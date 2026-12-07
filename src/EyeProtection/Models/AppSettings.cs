namespace EyeProtection.Models;

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 2;
    public const string DefaultSlogan = "You are focusing too much";
    public const int DefaultIntervalMinutes = 20;
    public const int DefaultLockDurationSeconds = 20;
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 480;
    public const int MinLockDurationSeconds = 3;
    public const int MaxLockDurationSeconds = 600;

    public const bool DefaultBodyBreakEnabled = true;
    public const int DefaultBodyIntervalHours = 2;
    public const int DefaultBodyDurationMinutes = 2;
    public const int MinBodyIntervalHours = 1;
    public const int MaxBodyIntervalHours = 12;
    public const int MinBodyDurationMinutes = 1;
    public const int MaxBodyDurationMinutes = 30;

    public static string DefaultBackgroundColor => ProductCatalog.BreakColors[0].Hex;

    public static string DefaultBodyBackgroundColor =>
        ProductCatalog.BreakColors
            .FirstOrDefault(color => string.Equals(color.Name, "Forest", StringComparison.OrdinalIgnoreCase))?.Hex
        ?? DefaultBackgroundColor;

    public static string DefaultBodySlogan => BreakText.BodySlogan(DefaultBodyDurationMinutes);

    public static string ThemeSystem => ProductCatalog.ThemeSystem;
    public static string ThemeDark => ProductCatalog.ThemeDark;
    public static string ThemeLight => ProductCatalog.ThemeLight;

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

    public bool BodyBreakEnabled { get; set; } = DefaultBodyBreakEnabled;
    public int BodyIntervalHours { get; set; } = DefaultBodyIntervalHours;
    public int BodyDurationMinutes { get; set; } = DefaultBodyDurationMinutes;
    public string BodySlogan { get; set; } = DefaultBodySlogan;
    public string BodyBackgroundColor { get; set; } = DefaultBodyBackgroundColor;

    /// <summary>
    /// Empty means the body break screen picks a contrasting text color.
    /// </summary>
    public string BodyForegroundColor { get; set; } = string.Empty;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
