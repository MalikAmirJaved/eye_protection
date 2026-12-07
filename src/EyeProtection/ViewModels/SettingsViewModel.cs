using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EyeProtection.Models;
using EyeProtection.Services;

namespace EyeProtection.ViewModels;

public sealed class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly AppController _controller;
    private readonly DispatcherTimer _feedbackTimer;
    private string _slogan = AppSettings.DefaultSlogan;
    private decimal _intervalMinutes = AppSettings.DefaultIntervalMinutes;
    private decimal _lockDurationSeconds = AppSettings.DefaultLockDurationSeconds;
    private string _backgroundColorHex = AppSettings.DefaultBackgroundColor;
    private string _textColorHex = string.Empty;
    private string _theme = AppSettings.ThemeSystem;
    private bool _useCustomTextColor;
    private bool _startWithSystem;
    private Color _backgroundColor = Colors.Black;
    private Color _textColor = Colors.White;
    private bool _syncingColor;
    private bool _applyingTheme;
    private bool _ready;
    private IBrush _previewBrush = Brushes.Black;
    private IBrush _previewForegroundBrush = Brushes.White;
    private IBrush _previewMutedBrush = new SolidColorBrush(Color.FromRgb(0xA7, 0xB3, 0xC0));
    private string _previewCountdownText = "20 seconds of desktop back";
    private string _statusText = "Protection active";
    private string _nextBreakText = "Waiting for the schedule.";
    private string _pauseButtonText = "Pause";
    private string _feedbackMessage = string.Empty;
    private bool _feedbackIsError;
    private bool _disposed;
    private bool _applyingStartup;

    public SettingsViewModel(AppController controller)
    {
        _controller = controller;

        SaveCommand = new RelayCommand(Save);
        TogglePauseCommand = new RelayCommand(TogglePause);
        LockNowCommand = new RelayCommand(() => _controller.Timer.LockNow());
        QuitCommand = new RelayCommand(_controller.Quit);
        SelectSwatchCommand = new RelayCommand<string>(hex =>
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                SelectColor(hex);
            }
        });

        ColorChoices = ProductCatalog.BreakColors
            .Select(color => new ColorChoice(color.Hex, color.Name))
            .ToArray();

        _feedbackTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(4)
        };
        _feedbackTimer.Tick += (_, _) =>
        {
            _feedbackTimer.Stop();
            FeedbackMessage = string.Empty;
        };

        LoadFromSettings(_controller.Settings);
        UpdateSwatchSelection();

        _controller.Timer.StateChanged += OnTimerStateChanged;
        _controller.Timer.Tick += OnTimerTick;

        UpdatePreviewBrush();
        RefreshStatus();
        _ready = true;
    }

    public ICommand SaveCommand { get; }
    public ICommand TogglePauseCommand { get; }
    public ICommand LockNowCommand { get; }
    public ICommand QuitCommand { get; }
    public ICommand SelectSwatchCommand { get; }

    public IReadOnlyList<ColorChoice> ColorChoices { get; }

    public string StartupDetail { get; } = OperatingSystem.IsWindows()
        ? "Saves a Windows sign-in entry. Eye Protection opens in the tray."
        : OperatingSystem.IsLinux()
            ? "Saves a Linux sign-in entry. Eye Protection opens in the tray."
            : OperatingSystem.IsMacOS()
                ? "Saves a macOS login item. Eye Protection opens in the tray."
                : "This system cannot start Eye Protection at sign-in.";

    public string Slogan
    {
        get => _slogan;
        set
        {
            if (SetProperty(ref _slogan, value))
            {
                NotifyDirty();
            }
        }
    }

    public decimal IntervalMinutes
    {
        get => _intervalMinutes;
        set
        {
            if (SetProperty(ref _intervalMinutes, value))
            {
                NotifyDirty();
            }
        }
    }

    public decimal LockDurationSeconds
    {
        get => _lockDurationSeconds;
        set
        {
            if (SetProperty(ref _lockDurationSeconds, value))
            {
                PreviewCountdownText = BuildCountdownPreview(value);
                NotifyDirty();
            }
        }
    }

    public string BackgroundColorHex
    {
        get => _backgroundColorHex;
        set
        {
            if (SetProperty(ref _backgroundColorHex, value))
            {
                SyncBackgroundFromHex();
                UpdatePreviewBrush();
                UpdateSwatchSelection();
                NotifyDirty();
            }
        }
    }

    public HsvColor BackgroundHsv
    {
        get => _backgroundColor.ToHsv();
        set => ApplyPickedColor(value, isText: false);
    }

    public string TextColorHex
    {
        get => _textColorHex;
        set
        {
            if (SetProperty(ref _textColorHex, value))
            {
                SyncTextFromHex();
                UpdatePreviewBrush();
                NotifyDirty();
            }
        }
    }

    public HsvColor TextHsv
    {
        get => _textColor.ToHsv();
        set => ApplyPickedColor(value, isText: true);
    }

    public bool UseCustomTextColor
    {
        get => _useCustomTextColor;
        set
        {
            if (!SetProperty(ref _useCustomTextColor, value))
            {
                return;
            }

            if (value && string.IsNullOrWhiteSpace(_textColorHex))
            {
                var automatic = ColorUtility.ForegroundFor(ColorUtility.Parse(BackgroundColorHex, Colors.Black));
                TextColorHex = ColorUtility.ToHex(automatic);
            }

            UpdatePreviewBrush();
            NotifyDirty();
        }
    }

    public bool IsSystemTheme
    {
        get => _theme == AppSettings.ThemeSystem;
        set => SelectTheme(value, AppSettings.ThemeSystem);
    }

    public bool IsDarkTheme
    {
        get => _theme == AppSettings.ThemeDark;
        set => SelectTheme(value, AppSettings.ThemeDark);
    }

    public bool IsLightTheme
    {
        get => _theme == AppSettings.ThemeLight;
        set => SelectTheme(value, AppSettings.ThemeLight);
    }

    public bool StartWithSystem
    {
        get => _startWithSystem;
        set
        {
            if (!SetProperty(ref _startWithSystem, value) || _applyingStartup)
            {
                return;
            }

            var error = _controller.SetStartWithSystem(value);
            if (error is not null)
            {
                ShowError(error);
                _applyingStartup = true;
                _startWithSystem = _controller.Settings.StartWithSystem;
                OnPropertyChanged(nameof(StartWithSystem));
                _applyingStartup = false;
                return;
            }

            ShowSuccess(value
                ? "Saved. Eye Protection will open when you sign in."
                : "Saved. Eye Protection will stay off at sign-in.");
        }
    }

    public bool HasUnsavedChanges
    {
        get
        {
            var saved = _controller.Settings;
            var interval = (int)Math.Round(IntervalMinutes, MidpointRounding.AwayFromZero);
            var duration = (int)Math.Round(LockDurationSeconds, MidpointRounding.AwayFromZero);
            var colorMatches = ColorUtility.TryNormalizeHex(BackgroundColorHex, out var hex) &&
                               string.Equals(hex, saved.BackgroundColor, StringComparison.OrdinalIgnoreCase);
            var draftText = UseCustomTextColor && ColorUtility.TryNormalizeHex(TextColorHex, out var textHex)
                ? textHex
                : string.Empty;
            var savedText = saved.ForegroundColor ?? string.Empty;

            return !string.Equals(Slogan.Trim(), saved.Slogan, StringComparison.Ordinal) ||
                   interval != saved.IntervalMinutes ||
                   duration != saved.LockDurationSeconds ||
                   !colorMatches ||
                   !string.Equals(draftText, savedText, StringComparison.OrdinalIgnoreCase);
        }
    }

    public IBrush PreviewBrush
    {
        get => _previewBrush;
        private set => SetProperty(ref _previewBrush, value);
    }

    public IBrush PreviewForegroundBrush
    {
        get => _previewForegroundBrush;
        private set => SetProperty(ref _previewForegroundBrush, value);
    }

    public IBrush PreviewMutedBrush
    {
        get => _previewMutedBrush;
        private set => SetProperty(ref _previewMutedBrush, value);
    }

    public string PreviewCountdownText
    {
        get => _previewCountdownText;
        private set => SetProperty(ref _previewCountdownText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string NextBreakText
    {
        get => _nextBreakText;
        private set => SetProperty(ref _nextBreakText, value);
    }

    public string PauseButtonText
    {
        get => _pauseButtonText;
        private set => SetProperty(ref _pauseButtonText, value);
    }

    public string FeedbackMessage
    {
        get => _feedbackMessage;
        private set
        {
            if (SetProperty(ref _feedbackMessage, value))
            {
                OnPropertyChanged(nameof(HasFeedback));
            }
        }
    }

    public bool FeedbackIsError
    {
        get => _feedbackIsError;
        private set
        {
            if (SetProperty(ref _feedbackIsError, value))
            {
                OnPropertyChanged(nameof(FeedbackBrush));
            }
        }
    }

    public bool HasFeedback => !string.IsNullOrWhiteSpace(FeedbackMessage);

    public IBrush FeedbackBrush
    {
        get
        {
            var light = Avalonia.Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;
            if (FeedbackIsError)
            {
                return new SolidColorBrush(light
                    ? Color.FromRgb(0xB4, 0x23, 0x18)
                    : Color.FromRgb(0xFF, 0x7B, 0x72));
            }

            return new SolidColorBrush(light
                ? Color.FromRgb(0x0F, 0x76, 0x6E)
                : Color.FromRgb(0x4F, 0xD1, 0xC5));
        }
    }

    public string PlatformWarning => _controller.InputBlocker.Warning ?? string.Empty;

    public bool HasPlatformWarning => !string.IsNullOrWhiteSpace(PlatformWarning);

    public bool HasInputSupportWarning => !_controller.InputBlocker.IsSupported;

    public string SettingsPath => _controller.SettingsService.SettingsPath;

    public void SelectColor(string hex)
    {
        BackgroundColorHex = hex;
    }

    public string AppVersion => ProductCatalog.VersionLabel;

    /// <summary>
    /// Reloads the form from the controller after an external tray/panel command.
    /// </summary>
    public void RefreshFromController()
    {
        _applyingTheme = true;
        _applyingStartup = true;
        try
        {
            LoadFromSettings(_controller.Settings);
            OnPropertyChanged(nameof(Slogan));
            OnPropertyChanged(nameof(IntervalMinutes));
            OnPropertyChanged(nameof(LockDurationSeconds));
            OnPropertyChanged(nameof(BackgroundColorHex));
            OnPropertyChanged(nameof(BackgroundHsv));
            OnPropertyChanged(nameof(TextColorHex));
            OnPropertyChanged(nameof(TextHsv));
            OnPropertyChanged(nameof(UseCustomTextColor));
            OnPropertyChanged(nameof(IsSystemTheme));
            OnPropertyChanged(nameof(IsDarkTheme));
            OnPropertyChanged(nameof(IsLightTheme));
            OnPropertyChanged(nameof(StartWithSystem));
            OnPropertyChanged(nameof(PreviewCountdownText));
            UpdatePreviewBrush();
            UpdateSwatchSelection();
            RefreshStatus();
            NotifyDirty();
        }
        finally
        {
            _applyingTheme = false;
            _applyingStartup = false;
        }
    }

    private void LoadFromSettings(AppSettings settings)
    {
        _slogan = settings.Slogan;
        _intervalMinutes = settings.IntervalMinutes;
        _lockDurationSeconds = settings.LockDurationSeconds;
        _backgroundColorHex = settings.BackgroundColor;
        _backgroundColor = ColorUtility.Parse(settings.BackgroundColor, Colors.Black);
        _textColorHex = settings.ForegroundColor ?? string.Empty;
        _useCustomTextColor = ColorUtility.TryNormalizeHex(_textColorHex, out _);
        _textColor = _useCustomTextColor
            ? ColorUtility.Parse(_textColorHex, Colors.White)
            : ColorUtility.ForegroundFor(_backgroundColor);
        _theme = ThemeService.Normalize(settings.Theme);
        _startWithSystem = settings.StartWithSystem;
        _previewCountdownText = BuildCountdownPreview(_lockDurationSeconds);
    }

    private void Save()
    {
        var interval = (int)Math.Round(IntervalMinutes, MidpointRounding.AwayFromZero);
        var duration = (int)Math.Round(LockDurationSeconds, MidpointRounding.AwayFromZero);
        var slogan = Slogan.Trim();

        if (string.IsNullOrWhiteSpace(slogan))
        {
            ShowError("Enter a short message to show during each break.");
            return;
        }

        if (slogan.Length > 160)
        {
            ShowError("The break message must be 160 characters or fewer.");
            return;
        }

        if (interval < AppSettings.MinIntervalMinutes || interval > AppSettings.MaxIntervalMinutes)
        {
            ShowError($"The break interval must be between {AppSettings.MinIntervalMinutes} and {AppSettings.MaxIntervalMinutes} minutes.");
            return;
        }

        if (duration < AppSettings.MinLockDurationSeconds || duration > AppSettings.MaxLockDurationSeconds)
        {
            ShowError($"The break length must be between {AppSettings.MinLockDurationSeconds} and {AppSettings.MaxLockDurationSeconds} seconds.");
            return;
        }

        if (!ColorUtility.TryNormalizeHex(BackgroundColorHex, out _))
        {
            ShowError("Use a six-digit color such as #000000.");
            return;
        }

        var updated = new AppSettings
        {
            Slogan = slogan,
            IntervalMinutes = interval,
            LockDurationSeconds = duration,
            BackgroundColor = BackgroundColorHex,
            ForegroundColor = UseCustomTextColor ? TextColorHex : string.Empty,
            Theme = _theme,
            StartWithSystem = StartWithSystem
        };

        var error = _controller.SaveSettings(updated);
        if (error is not null)
        {
            ShowError(error);
            return;
        }

        var saved = _controller.Settings;
        _slogan = saved.Slogan;
        _intervalMinutes = saved.IntervalMinutes;
        _lockDurationSeconds = saved.LockDurationSeconds;
        _backgroundColorHex = saved.BackgroundColor;
        _backgroundColor = ColorUtility.Parse(saved.BackgroundColor, Colors.Black);
        _textColorHex = saved.ForegroundColor ?? string.Empty;
        _useCustomTextColor = ColorUtility.TryNormalizeHex(_textColorHex, out _);
        _textColor = _useCustomTextColor
            ? ColorUtility.Parse(_textColorHex, Colors.White)
            : ColorUtility.ForegroundFor(_backgroundColor);
        _theme = ThemeService.Normalize(saved.Theme);
        _startWithSystem = saved.StartWithSystem;

        OnPropertyChanged(nameof(Slogan));
        OnPropertyChanged(nameof(IntervalMinutes));
        OnPropertyChanged(nameof(LockDurationSeconds));
        OnPropertyChanged(nameof(BackgroundColorHex));
        OnPropertyChanged(nameof(BackgroundHsv));
        OnPropertyChanged(nameof(TextColorHex));
        OnPropertyChanged(nameof(TextHsv));
        OnPropertyChanged(nameof(UseCustomTextColor));
        OnPropertyChanged(nameof(IsSystemTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(StartWithSystem));
        OnPropertyChanged(nameof(PreviewCountdownText));

        UpdatePreviewBrush();
        UpdateSwatchSelection();
        RefreshStatus();
        NotifyDirty();
        ShowSuccess("Settings saved.");
    }

    private void NotifyDirty() => OnPropertyChanged(nameof(HasUnsavedChanges));

    private void UpdateSwatchSelection()
    {
        var current = ColorUtility.TryNormalizeHex(BackgroundColorHex, out var hex) ? hex : null;
        foreach (var choice in ColorChoices)
        {
            choice.IsSelected = current is not null &&
                                string.Equals(choice.Hex, current, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void TogglePause()
    {
        _controller.Timer.TogglePause();
        RefreshStatus();
    }

    private void UpdatePreviewBrush()
    {
        var color = ColorUtility.Parse(BackgroundColorHex, Colors.Black);
        var foreground = UseCustomTextColor
            ? ColorUtility.ResolveForeground(color, TextColorHex)
            : ColorUtility.ForegroundFor(color);
        PreviewBrush = new SolidColorBrush(color);
        PreviewForegroundBrush = new SolidColorBrush(foreground);
        PreviewMutedBrush = new SolidColorBrush(ColorUtility.MutedFor(color));
    }

    private void SyncBackgroundFromHex()
    {
        if (_syncingColor || !ColorUtility.TryNormalizeHex(BackgroundColorHex, out var hex))
        {
            return;
        }

        _syncingColor = true;
        _backgroundColor = ColorUtility.Parse(hex, _backgroundColor);
        OnPropertyChanged(nameof(BackgroundHsv));
        _syncingColor = false;
    }

    private void SyncTextFromHex()
    {
        if (_syncingColor || !ColorUtility.TryNormalizeHex(TextColorHex, out var hex))
        {
            return;
        }

        _syncingColor = true;
        _textColor = ColorUtility.Parse(hex, _textColor);
        OnPropertyChanged(nameof(TextHsv));
        _syncingColor = false;
    }

    private void ApplyPickedColor(HsvColor hsv, bool isText)
    {
        var rgb = hsv.ToRgb();
        var color = Color.FromRgb(rgb.R, rgb.G, rgb.B);
        if (_syncingColor)
        {
            return;
        }

        if (isText)
        {
            if (color == _textColor)
            {
                return;
            }

            _syncingColor = true;
            _textColor = color;
            TextColorHex = ColorUtility.ToHex(color);
            _syncingColor = false;
            return;
        }

        if (color == _backgroundColor)
        {
            return;
        }

        _syncingColor = true;
        _backgroundColor = color;
        BackgroundColorHex = ColorUtility.ToHex(color);
        _syncingColor = false;
    }

    private void SelectTheme(bool selected, string theme)
    {
        if (!selected || !_ready || _applyingTheme || _theme == theme)
        {
            return;
        }

        var previous = _theme;
        _theme = theme;
        _applyingTheme = true;
        OnPropertyChanged(nameof(IsSystemTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(FeedbackBrush));
        _applyingTheme = false;

        var error = _controller.SetTheme(theme);
        if (error is null)
        {
            if (theme == AppSettings.ThemeDark)
            {
                ShowSuccess("Saved. Dark mode is on.");
            }
            else if (theme == AppSettings.ThemeLight)
            {
                ShowSuccess("Saved. Light mode is on.");
            }
            else
            {
                ShowSuccess("Saved. Appearance follows the system.");
            }

            return;
        }

        ShowError(error);
        _theme = previous;
        _applyingTheme = true;
        OnPropertyChanged(nameof(IsSystemTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsLightTheme));
        _applyingTheme = false;
    }

    private static string BuildCountdownPreview(decimal seconds)
    {
        var whole = Math.Max(0, (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
        return whole == 1 ? "1 second of desktop back" : $"{whole} seconds of desktop back";
    }

    private void OnTimerStateChanged(object? sender, EventArgs e)
    {
        RefreshStatus();
        RefreshPlatformWarning();
    }

    private void OnTimerTick(object? sender, FocusTickEventArgs e) => RefreshStatus();

    private void RefreshPlatformWarning()
    {
        OnPropertyChanged(nameof(PlatformWarning));
        OnPropertyChanged(nameof(HasPlatformWarning));
        OnPropertyChanged(nameof(HasInputSupportWarning));
    }

    private void RefreshStatus()
    {
        var timer = _controller.Timer;

        if (timer.IsLocked)
        {
            StatusText = "Break in progress";
            NextBreakText = "The desktop will return when the countdown ends.";
        }
        else if (timer.IsPaused)
        {
            StatusText = "Protection paused";
            NextBreakText = "No breaks will be shown while paused.";
        }
        else
        {
            StatusText = "Protection active";
            NextBreakText = timer.TimeUntilNextBreak is { } remaining
                ? $"Next break in {FormatDuration(remaining)}"
                : "Waiting for the schedule.";
        }

        PauseButtonText = timer.IsPaused ? "Resume" : "Pause";
    }

    private static string FormatDuration(TimeSpan remaining)
    {
        if (remaining.TotalHours >= 1)
        {
            return $"{(int)remaining.TotalHours}:{remaining.Minutes:00}:{remaining.Seconds:00}";
        }

        return $"{remaining.Minutes:00}:{remaining.Seconds:00}";
    }

    private void ShowError(string message)
    {
        _feedbackTimer.Stop();
        FeedbackIsError = true;
        FeedbackMessage = message;
    }

    private void ShowSuccess(string message)
    {
        FeedbackIsError = false;
        FeedbackMessage = message;
        _feedbackTimer.Stop();
        _feedbackTimer.Start();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _feedbackTimer.Stop();
        _controller.Timer.StateChanged -= OnTimerStateChanged;
        _controller.Timer.Tick -= OnTimerTick;
    }
}

public sealed class ColorChoice : ObservableObject
{
    private bool _isSelected;

    public ColorChoice(string hex, string name)
    {
        Hex = hex;
        Name = name;
        Brush = new SolidColorBrush(Color.Parse(hex));
    }

    public string Hex { get; }

    public string Name { get; }

    public IBrush Brush { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
