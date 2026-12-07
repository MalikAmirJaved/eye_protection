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
        Assert.Equal(2, settings.SchemaVersion);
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
    public void BreakAppearanceSelectsTheMatchingContext(BreakKind kind)
    {
        var settings = new AppSettings
        {
            Slogan = "Eye message",
            BackgroundColor = "#000000",
            ForegroundColor = "#FFFFFF",
            BodySlogan = "Body message",
            BodyBackgroundColor = "#0C1B14",
            BodyForegroundColor = "#E8EEF5"
        };

        var appearance = BreakAppearance.For(settings, kind);

        Assert.Equal(kind, appearance.Kind);
        if (kind == BreakKind.Body)
        {
            Assert.Equal("Body message", appearance.Slogan);
            Assert.Equal("#0C1B14", appearance.BackgroundColor);
            Assert.Equal("#E8EEF5", appearance.ForegroundColor);
        }
        else
        {
            Assert.Equal("Eye message", appearance.Slogan);
            Assert.Equal("#000000", appearance.BackgroundColor);
            Assert.Equal("#FFFFFF", appearance.ForegroundColor);
        }
    }
}
