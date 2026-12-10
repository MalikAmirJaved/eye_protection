using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace EyeProtection.Models;

/// <summary>
/// Single runtime view of shared/product.json — the product source of truth.
/// </summary>
public static class ProductCatalog
{
    private static readonly Lazy<ProductDocument> Document = new(Load);

    public static string DisplayName => Document.Value.DisplayName;
    public static string PackageName => Document.Value.PackageName;
    public static string ExecutableName => Document.Value.ExecutableName;
    public static string InstallLibDir => Document.Value.InstallLibDir;
    public static string IconName => Document.Value.IconName;
    public static string ExtensionUuid => Document.Value.ExtensionUuid;
    public static string AppIndicatorUuid => Document.Value.AppIndicatorUuid;

    public static IReadOnlyList<NamedColor> BreakColors => Document.Value.BreakColors;
    public static IReadOnlyList<NamedTheme> Themes => Document.Value.Themes;

    public static string ThemeSystem => Themes[0].Id;
    public static string ThemeDark => Themes[1].Id;
    public static string ThemeLight => Themes[2].Id;

    public static string CommandShow => Document.Value.Commands.Show;
    public static string CommandTogglePause => Document.Value.Commands.TogglePause;
    public static string CommandLockNow => Document.Value.Commands.LockNow;
    public static string CommandBodyBreakNow => Document.Value.Commands.BodyBreakNow;
    public static string CommandWaterBreakNow => Document.Value.Commands.WaterBreakNow;
    public static string CommandQuit => Document.Value.Commands.Quit;
    public static string SetThemePrefix => Document.Value.Commands.SetThemePrefix;
    public static string SetBackgroundPrefix => Document.Value.Commands.SetBackgroundPrefix;
    public static string SetStartupPrefix => Document.Value.Commands.SetStartupPrefix;

    public static string Version
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version is null
                ? "0.0.0"
                : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public static string VersionLabel => $"Version {Version}";

    public static string FormatCommand(string command) => $"--command={command}";

    public static string ThemeCommand(string themeId) =>
        FormatCommand(SetThemePrefix + themeId);

    public static string BackgroundCommand(string hex) =>
        FormatCommand(SetBackgroundPrefix + hex);

    public static string StartupCommand(bool enabled) =>
        FormatCommand(SetStartupPrefix + (enabled ? "1" : "0"));

    private static ProductDocument Load()
    {
        var assembly = typeof(ProductCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream("EyeProtection.product.json")
            ?? throw new InvalidOperationException("Embedded product.json is missing.");

        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        var document = JsonSerializer.Deserialize<ProductDocument>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (document is null ||
            document.BreakColors.Count == 0 ||
            document.Themes.Count < 3 ||
            string.IsNullOrWhiteSpace(document.Commands.Show))
        {
            throw new InvalidOperationException("product.json is incomplete.");
        }

        return document;
    }

    private sealed class ProductDocument
    {
        public string DisplayName { get; set; } = "Eye Protection";
        public string PackageName { get; set; } = "eye-protection";
        public string ExecutableName { get; set; } = "eye_protection";
        public string InstallLibDir { get; set; } = "/usr/lib/eye-protection";
        public string IconName { get; set; } = "eye-protection";
        public string ExtensionUuid { get; set; } = string.Empty;
        public string AppIndicatorUuid { get; set; } = string.Empty;
        public List<NamedColor> BreakColors { get; set; } = [];
        public List<NamedTheme> Themes { get; set; } = [];
        public CommandNames Commands { get; set; } = new();
    }

    private sealed class CommandNames
    {
        public string Show { get; set; } = "show";
        public string TogglePause { get; set; } = "toggle-pause";
        public string LockNow { get; set; } = "lock-now";
        public string BodyBreakNow { get; set; } = "body-break-now";
        public string WaterBreakNow { get; set; } = "water-break-now";
        public string Quit { get; set; } = "quit";
        public string SetThemePrefix { get; set; } = "set-theme:";
        public string SetBackgroundPrefix { get; set; } = "set-background:";
        public string SetStartupPrefix { get; set; } = "set-startup:";
    }
}

public sealed record NamedColor(string Name, string Hex);

public sealed record NamedTheme(string Id, string Label);
