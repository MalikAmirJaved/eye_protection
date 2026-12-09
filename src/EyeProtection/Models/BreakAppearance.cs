namespace EyeProtection.Models;

/// <summary>
/// The message and colors for one break context. Eye, body, and water breaks
/// keep independent break-screen settings.
/// </summary>
public sealed record BreakAppearance(
    BreakKind Kind,
    string Slogan,
    string BackgroundColor,
    string ForegroundColor)
{
    public static BreakAppearance For(AppSettings settings, BreakKind kind, string? slogan = null)
    {
        var (background, foreground, configured) = kind switch
        {
            BreakKind.Body => (
                settings.BodyBackgroundColor,
                settings.BodyForegroundColor,
                settings.BodySlogan),
            BreakKind.Water => (
                settings.WaterBackgroundColor,
                settings.WaterForegroundColor,
                settings.WaterSlogan),
            _ => (
                settings.BackgroundColor,
                settings.ForegroundColor,
                settings.Slogan)
        };

        return new BreakAppearance(
            kind,
            slogan ?? BreakText.PreviewMessage(configured, BreakText.DefaultMessages(kind)),
            background,
            foreground);
    }
}
