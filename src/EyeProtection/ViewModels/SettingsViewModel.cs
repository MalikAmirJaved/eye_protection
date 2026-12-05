using System;
using System.ComponentModel;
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
    private bool _startWithSystem;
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

    public SettingsViewModel(AppController controller)
    {
        _controller = controller;

        SaveCommand = new RelayCommand(Save);
        TogglePauseCommand = new RelayCommand(TogglePause);
        LockNowCommand = new RelayCommand(() => _controller.Timer.LockNow());
        QuitCommand = new RelayCommand(_controller.Quit);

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

        _controller.Timer.StateChanged += OnTimerStateChanged;
        _controller.Timer.Tick += OnTimerTick;

        UpdatePreviewBrush();
        RefreshStatus();
    }

    public ICommand SaveCommand { get; }
    public ICommand TogglePauseCommand { get; }
    public ICommand LockNowCommand { get; }
    public ICommand QuitCommand { get; }

    public string Slogan
    {
        get => _slogan;
        set => SetProperty(ref _slogan, value);
    }

    public decimal IntervalMinutes
    {
        get => _intervalMinutes;
        set => SetProperty(ref _intervalMinutes, value);
    }

    public decimal LockDurationSeconds
    {
        get => _lockDurationSeconds;
        set
        {
            if (SetProperty(ref _lockDurationSeconds, value))
            {
                PreviewCountdownText = BuildCountdownPreview(value);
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
                UpdatePreviewBrush();
            }
        }
    }

    public bool StartWithSystem
    {
        get => _startWithSystem;
        set => SetProperty(ref _startWithSystem, value);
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

    public IBrush FeedbackBrush => FeedbackIsError
        ? new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x72))
        : new SolidColorBrush(Color.FromRgb(0x4F, 0xD1, 0xC5));

    public string PlatformWarning => _controller.InputBlocker.Warning ?? string.Empty;

    public bool HasPlatformWarning => !string.IsNullOrWhiteSpace(PlatformWarning);

    public bool HasInputSupportWarning => !_controller.InputBlocker.IsSupported;

    public string SettingsPath => _controller.SettingsService.SettingsPath;

    public void SelectColor(string hex)
    {
        BackgroundColorHex = hex;
    }

    private void LoadFromSettings(AppSettings settings)
    {
        _slogan = settings.Slogan;
        _intervalMinutes = settings.IntervalMinutes;
        _lockDurationSeconds = settings.LockDurationSeconds;
        _backgroundColorHex = settings.BackgroundColor;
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
        _startWithSystem = saved.StartWithSystem;

        OnPropertyChanged(nameof(Slogan));
        OnPropertyChanged(nameof(IntervalMinutes));
        OnPropertyChanged(nameof(LockDurationSeconds));
        OnPropertyChanged(nameof(BackgroundColorHex));
        OnPropertyChanged(nameof(StartWithSystem));
        OnPropertyChanged(nameof(PreviewCountdownText));

        UpdatePreviewBrush();
        RefreshStatus();
        ShowSuccess("Settings saved.");
    }

    private void TogglePause()
    {
        _controller.Timer.TogglePause();
        RefreshStatus();
    }

    private void UpdatePreviewBrush()
    {
        var color = ColorUtility.Parse(BackgroundColorHex, Colors.Black);
        PreviewBrush = new SolidColorBrush(color);
        PreviewForegroundBrush = new SolidColorBrush(ColorUtility.ForegroundFor(color));
        PreviewMutedBrush = new SolidColorBrush(ColorUtility.MutedFor(color));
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
