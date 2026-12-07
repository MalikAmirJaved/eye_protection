using Avalonia.Styling;

namespace EyeProtection.Services;

public static class ThemeService
{
    public static string Normalize(string? theme)
    {
        return theme?.Trim().ToLowerInvariant() switch
        {
            "dark" => "dark",
            "light" => "light",
            _ => "system"
        };
    }

    public static void Apply(string? theme)
    {
        if (Avalonia.Application.Current is not { } app)
        {
            return;
        }

        app.RequestedThemeVariant = Normalize(theme) switch
        {
            "dark" => ThemeVariant.Dark,
            "light" => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };
    }
}
