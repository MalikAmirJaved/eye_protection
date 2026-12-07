using Avalonia.Styling;
using EyeProtection.Models;

namespace EyeProtection.Services;

public static class ThemeService
{
    public static string Normalize(string? theme)
    {
        var value = theme?.Trim().ToLowerInvariant();
        foreach (var item in ProductCatalog.Themes)
        {
            if (string.Equals(value, item.Id, System.StringComparison.Ordinal))
            {
                return item.Id;
            }
        }

        return ProductCatalog.ThemeSystem;
    }

    public static void Apply(string? theme)
    {
        if (Avalonia.Application.Current is not { } app)
        {
            return;
        }

        var normalized = Normalize(theme);
        app.RequestedThemeVariant =
            normalized == ProductCatalog.ThemeDark ? ThemeVariant.Dark :
            normalized == ProductCatalog.ThemeLight ? ThemeVariant.Light :
            ThemeVariant.Default;
    }
}
