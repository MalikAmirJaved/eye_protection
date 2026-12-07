using System;
using System.Globalization;
using Avalonia.Media;

namespace EyeProtection.Services;

public static class ColorUtility
{
    public static bool TryNormalizeHex(string? input, out string normalized)
    {
        normalized = "#000000";
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var value = input.Trim();
        if (!value.StartsWith('#'))
        {
            value = "#" + value;
        }

        if (value.Length != 7)
        {
            return false;
        }

        if (!int.TryParse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        normalized = $"#{number:X6}";
        return true;
    }

    public static Color Parse(string? hex, Color fallback)
    {
        if (TryNormalizeHex(hex, out var normalized) &&
            int.TryParse(normalized.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number))
        {
            return Color.FromRgb(
                (byte)((number >> 16) & 0xFF),
                (byte)((number >> 8) & 0xFF),
                (byte)(number & 0xFF));
        }

        return fallback;
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static Color ResolveForeground(Color background, string? customHex)
    {
        if (TryNormalizeHex(customHex, out _))
        {
            return Parse(customHex, ForegroundFor(background));
        }

        return ForegroundFor(background);
    }

    public static double RelativeLuminance(Color color)
    {
        static double Channel(byte value)
        {
            var channel = value / 255.0;
            return channel <= 0.03928
                ? channel / 12.92
                : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) +
               (0.7152 * Channel(color.G)) +
               (0.0722 * Channel(color.B));
    }

    public static bool IsDark(Color color) => RelativeLuminance(color) < 0.45;

    public static Color ForegroundFor(Color background) =>
        IsDark(background) ? Color.FromRgb(0xF5, 0xF7, 0xFA) : Color.FromRgb(0x0B, 0x0E, 0x12);

    public static Color MutedFor(Color background) =>
        IsDark(background) ? Color.FromRgb(0xA7, 0xB3, 0xC0) : Color.FromRgb(0x46, 0x52, 0x5F);

    public static Color AccentFor(Color background) =>
        IsDark(background) ? Color.FromRgb(0x4F, 0xD1, 0xC5) : Color.FromRgb(0x0F, 0x76, 0x6E);
}
