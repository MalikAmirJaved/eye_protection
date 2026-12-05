namespace EyeProtection.Models;

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;
    public const string DefaultSlogan = "You are focusing too much";
    public const int DefaultIntervalMinutes = 20;
    public const int DefaultLockDurationSeconds = 20;
    public const string DefaultBackgroundColor = "#000000";
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 480;
    public const int MinLockDurationSeconds = 3;
    public const int MaxLockDurationSeconds = 600;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Slogan { get; set; } = DefaultSlogan;
    public int IntervalMinutes { get; set; } = DefaultIntervalMinutes;
    public int LockDurationSeconds { get; set; } = DefaultLockDurationSeconds;
    public string BackgroundColor { get; set; } = DefaultBackgroundColor;
    public bool StartWithSystem { get; set; }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
