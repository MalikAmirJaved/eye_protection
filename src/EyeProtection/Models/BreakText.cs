namespace EyeProtection.Models;

/// <summary>
/// Default body-break copy. Kept in one place so the settings card and the
/// lock screen always describe the same walk length.
/// </summary>
public static class BreakText
{
    public static string BodySlogan(int minutes)
    {
        var value = Math.Max(1, minutes);
        return value == 1
            ? "For body health, you should probably take a short walk of 1 minute."
            : $"For body health, you should probably take a short walk of {value} minutes.";
    }

    public static string BodyCountdown(int minutes)
    {
        var value = Math.Max(1, minutes);
        return value == 1
            ? "1 minute away from the desk"
            : $"{value} minutes away from the desk";
    }
}
