using EyeProtection.Models;
using EyeProtection.Services;
using Xunit;

namespace EyeProtection.Tests;

public sealed class BodyBreakSettingsTests
{
    [Fact]
    public void DefaultsMatchTheProductDecision()
    {
        var settings = new AppSettings();

        Assert.True(settings.BodyBreakEnabled);
        Assert.Equal(2, settings.BodyIntervalHours);
        Assert.Equal(2, settings.BodyDurationMinutes);
        Assert.Contains("2 minutes", settings.BodySlogan);
        Assert.Equal(AppSettings.DefaultBodyBackgroundColor, settings.BodyBackgroundColor);
        Assert.True(settings.WaterBreakEnabled);
        Assert.Equal(90, settings.WaterIntervalMinutes);
        Assert.Equal(40, settings.WaterLockDurationSeconds);
        Assert.Contains(BreakText.DefaultWaterSlogan, settings.WaterSlogan);
        Assert.Equal(AppSettings.DefaultWaterBackgroundColor, settings.WaterBackgroundColor);
        Assert.Equal(4, settings.SchemaVersion);
        Assert.True(BreakText.Parse(settings.Slogan).Count > 1);
        Assert.True(BreakText.Parse(settings.WaterSlogan).Count > 1);
    }

    [Fact]
    public void NormalizeClampsBodySchedule()
    {
        var tooSmall = SettingsService.Normalize(new AppSettings
        {
            BodyIntervalHours = 0,
            BodyDurationMinutes = 0
        });

        Assert.Equal(AppSettings.MinBodyIntervalHours, tooSmall.BodyIntervalHours);
        Assert.Equal(AppSettings.MinBodyDurationMinutes, tooSmall.BodyDurationMinutes);

        var tooLarge = SettingsService.Normalize(new AppSettings
        {
            BodyIntervalHours = 99,
            BodyDurationMinutes = 99
        });

        Assert.Equal(AppSettings.MaxBodyIntervalHours, tooLarge.BodyIntervalHours);
        Assert.Equal(AppSettings.MaxBodyDurationMinutes, tooLarge.BodyDurationMinutes);
    }

    [Fact]
    public void NormalizeFillsMissingBodyTextAndColor()
    {
        var normalized = SettingsService.Normalize(new AppSettings
        {
            BodySlogan = "  ",
            BodyBackgroundColor = "not-a-color",
            BodyForegroundColor = "also-not-a-color"
        });

        Assert.Equal(AppSettings.DefaultBodySlogan, normalized.BodySlogan);
        Assert.Equal(AppSettings.DefaultBodyBackgroundColor, normalized.BodyBackgroundColor);
        Assert.Equal(string.Empty, normalized.BodyForegroundColor);
    }

    [Fact]
    public void NormalizeKeepsValidBodyValues()
    {
        var normalized = SettingsService.Normalize(new AppSettings
        {
            BodySlogan = "Stand up and stretch.",
            BodyBackgroundColor = "#123456",
            BodyForegroundColor = "#ABCDEF",
            BodyIntervalHours = 3,
            BodyDurationMinutes = 5
        });

        Assert.Equal("Stand up and stretch.", normalized.BodySlogan);
        Assert.Equal("#123456", normalized.BodyBackgroundColor);
        Assert.Equal("#ABCDEF", normalized.BodyForegroundColor);
        Assert.Equal(3, normalized.BodyIntervalHours);
        Assert.Equal(5, normalized.BodyDurationMinutes);
    }

    [Fact]
    public void NormalizeClampsWaterScheduleAndFillsDefaults()
    {
        var tooSmall = SettingsService.Normalize(new AppSettings
        {
            SchemaVersion = 4,
            WaterIntervalMinutes = 1,
            WaterLockDurationSeconds = 1,
            WaterSlogan = "  ",
            WaterBackgroundColor = "nope"
        });

        Assert.Equal(AppSettings.MinWaterIntervalMinutes, tooSmall.WaterIntervalMinutes);
        Assert.Equal(AppSettings.MinWaterLockDurationSeconds, tooSmall.WaterLockDurationSeconds);
        Assert.Equal(AppSettings.DefaultWaterSlogan, tooSmall.WaterSlogan);
        Assert.Equal(AppSettings.DefaultWaterBackgroundColor, tooSmall.WaterBackgroundColor);
    }

    [Fact]
    public void NormalizeMigratesOlderSchemasToWaterDefaults()
    {
        var normalized = SettingsService.Normalize(new AppSettings
        {
            SchemaVersion = 2,
            WaterBreakEnabled = false,
            WaterIntervalMinutes = 0,
            WaterLockDurationSeconds = 0
        });

        Assert.True(normalized.WaterBreakEnabled);
        Assert.Equal(AppSettings.DefaultWaterIntervalMinutes, normalized.WaterIntervalMinutes);
        Assert.Equal(AppSettings.DefaultWaterLockDurationSeconds, normalized.WaterLockDurationSeconds);
        Assert.Equal(4, normalized.SchemaVersion);
    }

    [Fact]
    public void NormalizeExpandsLegacySingleDefaultMessages()
    {
        var normalized = SettingsService.Normalize(new AppSettings
        {
            SchemaVersion = 3,
            Slogan = AppSettings.DefaultSlogan,
            WaterSlogan = BreakText.DefaultWaterSlogan
        });

        Assert.Equal(BreakText.DefaultEyeMessages.Count, BreakText.Parse(normalized.Slogan).Count);
        Assert.Equal(BreakText.DefaultWaterMessages.Count, BreakText.Parse(normalized.WaterSlogan).Count);
    }

    [Theory]
    [InlineData(1, "1 minute.")]
    [InlineData(2, "2 minutes.")]
    [InlineData(5, "5 minutes.")]
    public void BodySloganUsesTheConfiguredMinutes(int minutes, string ending)
    {
        Assert.EndsWith(ending, BreakText.BodySlogan(minutes));
    }

    [Theory]
    [InlineData(BreakKind.Eye)]
    [InlineData(BreakKind.Body)]
    [InlineData(BreakKind.Water)]
    public void BreakAppearanceSelectsTheMatchingContext(BreakKind kind)
    {
        var settings = new AppSettings
        {
            Slogan = "Eye message",
            BackgroundColor = "#000000",
            ForegroundColor = "#FFFFFF",
            BodySlogan = "Body message",
            BodyBackgroundColor = "#0C1B14",
            BodyForegroundColor = "#E8EEF5",
            WaterSlogan = "Water message",
            WaterBackgroundColor = "#0B1220",
            WaterForegroundColor = "#DCE7F5"
        };

        var appearance = BreakAppearance.For(settings, kind);

        Assert.Equal(kind, appearance.Kind);
        switch (kind)
        {
            case BreakKind.Body:
                Assert.Equal("Body message", appearance.Slogan);
                Assert.Equal("#0C1B14", appearance.BackgroundColor);
                Assert.Equal("#E8EEF5", appearance.ForegroundColor);
                break;
            case BreakKind.Water:
                Assert.Equal("Water message", appearance.Slogan);
                Assert.Equal("#0B1220", appearance.BackgroundColor);
                Assert.Equal("#DCE7F5", appearance.ForegroundColor);
                break;
            default:
                Assert.Equal("Eye message", appearance.Slogan);
                Assert.Equal("#000000", appearance.BackgroundColor);
                Assert.Equal("#FFFFFF", appearance.ForegroundColor);
                break;
        }
    }

    [Fact]
    public void SloganDeckDoesNotRepeatUntilPoolIsExhausted()
    {
        var deck = new SloganDeck();
        var pool = new[]
        {
            "One",
            "Two",
            "Three",
            "Four"
        };

        var firstCycle = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < pool.Length; i++)
        {
            var next = deck.Next(BreakKind.Water, pool, new Random(7));
            Assert.True(firstCycle.Add(next), $"Repeated {next} before the pool finished.");
        }

        Assert.Equal(pool.Length, firstCycle.Count);

        var second = deck.Next(BreakKind.Water, pool, new Random(11));
        Assert.Contains(second, pool);
    }

    [Fact]
    public void SloganDeckUsesConfiguredMultilineMessages()
    {
        var deck = new SloganDeck();
        var settings = new AppSettings
        {
            WaterSlogan = "Alpha" + Environment.NewLine + "Beta" + Environment.NewLine + "Gamma"
        };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < 3; i++)
        {
            seen.Add(deck.Next(BreakKind.Water, settings, new Random(3)));
        }

        Assert.Equal(3, seen.Count);
        Assert.Contains("Alpha", seen);
        Assert.Contains("Beta", seen);
        Assert.Contains("Gamma", seen);
    }
}
