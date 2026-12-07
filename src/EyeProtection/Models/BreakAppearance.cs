namespace EyeProtection.Models;

/// <summary>
/// The message and colors for one break context. Eye and body breaks keep
/// independent break-screen settings.
/// </summary>
public sealed record BreakAppearance(
    BreakKind Kind,
    string Slogan,
    string BackgroundColor,
    string ForegroundColor)
{
    public static BreakAppearance For(AppSettings settings, BreakKind kind) =>
        kind == BreakKind.Body
            ? new BreakAppearance(
                kind,
                settings.BodySlogan,
                settings.BodyBackgroundColor,
                settings.BodyForegroundColor)
            : new BreakAppearance(
                kind,
                settings.Slogan,
                settings.BackgroundColor,
                settings.ForegroundColor);
}
