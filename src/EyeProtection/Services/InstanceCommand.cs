using System;
using EyeProtection.Models;

namespace EyeProtection.Services;

/// <summary>
/// Parses and recognizes control commands defined in shared/product.json.
/// </summary>
public static class InstanceCommand
{
    public static string Show => ProductCatalog.CommandShow;
    public static string TogglePause => ProductCatalog.CommandTogglePause;
    public static string LockNow => ProductCatalog.CommandLockNow;
    public static string BodyBreakNow => ProductCatalog.CommandBodyBreakNow;
    public static string WaterBreakNow => ProductCatalog.CommandWaterBreakNow;
    public static string Quit => ProductCatalog.CommandQuit;
    public static string SetThemePrefix => ProductCatalog.SetThemePrefix;
    public static string SetBackgroundPrefix => ProductCatalog.SetBackgroundPrefix;
    public static string SetStartupPrefix => ProductCatalog.SetStartupPrefix;

    public static bool TryParseArgument(string argument, out string command)
    {
        command = string.Empty;
        if (string.IsNullOrWhiteSpace(argument))
        {
            return false;
        }

        const string prefix = "--command=";
        if (!argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        command = argument[prefix.Length..].Trim();
        return command.Length > 0;
    }

    public static bool IsTrueFlag(string value) =>
        value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("on", StringComparison.OrdinalIgnoreCase);
}
