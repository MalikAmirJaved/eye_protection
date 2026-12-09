using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using EyeProtection.Models;
using EyeProtection.Services;

namespace EyeProtection.ViewModels;

public sealed class LockScreenViewModel : ObservableObject
{
    private string _slogan = AppSettings.DefaultSlogan;
    private BreakKind _kind = BreakKind.Eye;
    private IBrush _backgroundBrush = Brushes.Black;
    private IBrush _foregroundBrush = Brushes.White;
    private IBrush _mutedBrush = new SolidColorBrush(Color.FromRgb(0xA7, 0xB3, 0xC0));
    private IBrush _accentBrush = new SolidColorBrush(Color.FromRgb(0x4F, 0xD1, 0xC5));
    private string _countdownText = string.Empty;
    private string _countdownClock = "20";
    private double _remainingPercent = 100;

    public LockScreenViewModel()
    {
        ApplySettings(new AppSettings(), BreakKind.Eye, AppSettings.DefaultSlogan);
        Update(TimeSpan.FromSeconds(AppSettings.DefaultLockDurationSeconds), TimeSpan.FromSeconds(AppSettings.DefaultLockDurationSeconds));
    }

    public BreakKind Kind
    {
        get => _kind;
        private set => SetProperty(ref _kind, value);
    }

    public string Slogan
    {
        get => _slogan;
        private set => SetProperty(ref _slogan, value);
    }

    public IBrush BackgroundBrush
    {
        get => _backgroundBrush;
        private set => SetProperty(ref _backgroundBrush, value);
    }

    public IBrush ForegroundBrush
    {
        get => _foregroundBrush;
        private set => SetProperty(ref _foregroundBrush, value);
    }

    public IBrush MutedBrush
    {
        get => _mutedBrush;
        private set => SetProperty(ref _mutedBrush, value);
    }

    public IBrush AccentBrush
    {
        get => _accentBrush;
        private set => SetProperty(ref _accentBrush, value);
    }

    public string CountdownText
    {
        get => _countdownText;
        private set => SetProperty(ref _countdownText, value);
    }

    public string CountdownClock
    {
        get => _countdownClock;
        private set => SetProperty(ref _countdownClock, value);
    }

    public double RemainingPercent
    {
        get => _remainingPercent;
        private set => SetProperty(ref _remainingPercent, value);
    }

    public void ApplySettings(AppSettings settings, BreakKind kind, string slogan)
    {
        var appearance = BreakAppearance.For(settings, kind, slogan);
        var background = ColorUtility.Parse(appearance.BackgroundColor, Colors.Black);
        var foreground = ColorUtility.ResolveForeground(background, appearance.ForegroundColor);
        var muted = ColorUtility.MutedFor(background);
        var accent = ColorUtility.AccentFor(background);

        Kind = kind;
        Slogan = appearance.Slogan;
        BackgroundBrush = new SolidColorBrush(background);
        ForegroundBrush = new SolidColorBrush(foreground);
        MutedBrush = new SolidColorBrush(muted);
        AccentBrush = new SolidColorBrush(accent);
    }

    public void Update(TimeSpan remaining, TimeSpan total)
    {
        var seconds = Math.Max(0, (int)Math.Ceiling(remaining.TotalSeconds));
        CountdownClock = seconds >= 60
            ? $"{seconds / 60}:{seconds % 60:00}"
            : seconds.ToString();
        CountdownText = seconds == 1
            ? "1 second until the desktop returns"
            : $"{seconds} seconds until the desktop returns";

        RemainingPercent = total.TotalSeconds <= 0
            ? 0
            : Math.Clamp((remaining.TotalSeconds / total.TotalSeconds) * 100.0, 0, 100);
    }
}
