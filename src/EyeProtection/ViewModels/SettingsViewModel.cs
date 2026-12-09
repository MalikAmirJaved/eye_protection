using System;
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
    private decimal _intervalMinutes = AppSettings.DefaultIntervalMinutes;
    private decimal _lockDurationSeconds = AppSettings.DefaultLockDurationSeconds;
    private string _theme = AppSettings.ThemeSystem;
    private bool _startWithSystem;
    private bool _bodyBreakEnabled = AppSettings.DefaultBodyBreakEnabled;
    private decimal _bodyIntervalHours = AppSettings.DefaultBodyIntervalHours;
    private decimal _bodyDurationMinutes = AppSettings.DefaultBodyDurationMinutes;
    private bool _waterBreakEnabled = AppSettings.DefaultWaterBreakEnabled;
    private decimal _waterIntervalHours = AppSettings.DefaultWaterIntervalMinutes / 60m;
    private decimal _waterLockDurationSeconds = AppSettings.DefaultWaterLockDurationSeconds;
    private int _selectedHealthTab;
    private bool _applyingTheme;
    private bool _ready;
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

        EyeScreen = new BreakScreenEditor(
            BreakKind.Eye,
            AppSettings.DefaultEyeSlogan,
            AppSettings.DefaultBackgroundColor,
            string.Empty,
            BuildCountdownPreview(AppSettings.DefaultLockDurationSeconds),
            NotifyDirty);

        BodyScreen = new BreakScreenEditor(
            BreakKind.Body,
            AppSettings.DefaultBodySlogan,
            AppSettings.DefaultBodyBackgroundColor,
            string.Empty,
            BreakText.BodyCountdown(AppSettings.DefaultBodyDurationMinutes),
            NotifyDirty);

        WaterScreen = new BreakScreenEditor(
            BreakKind.Water,
            AppSettings.DefaultWaterSlogan,
            AppSettings.DefaultWaterBackgroundColor,
            string.Empty,
            BreakText.WaterCountdown(AppSettings.DefaultWaterLockDurationSeconds),
            NotifyDirty);

        SaveCommand = new RelayCommand(Save);
        TogglePauseCommand = new RelayCommand(TogglePause);
        LockNowCommand = new RelayCommand(() => _controller.Timer.LockNow());
        BodyLockNowCommand = new RelayCommand(() => _controller.BodyTimer.LockNow());
        WaterLockNowCommand = new RelayCommand(() => _controller.WaterTimer.LockNow());
        TestCurrentBreakCommand = new RelayCommand(TestCurrentBreak);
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
        _controller.BodyTimer.StateChanged += OnTimerStateChanged;
        _controller.BodyTimer.Tick += OnTimerTick;
        _controller.WaterTimer.StateChanged += OnTimerStateChanged;
        _controller.WaterTimer.Tick += OnTimerTick;

        RefreshStatus();
        _ready = true;
    }

    public BreakScreenEditor EyeScreen { get; }
    public BreakScreenEditor BodyScreen { get; }
    public BreakScreenEditor WaterScreen { get; }

    public ICommand SaveCommand { get; }
    public ICommand TogglePauseCommand { get; }
    public ICommand LockNowCommand { get; }
    public ICommand BodyLockNowCommand { get; }
    public ICommand WaterLockNowCommand { get; }
    public ICommand TestCurrentBreakCommand { get; }
    public ICommand QuitCommand { get; }

    public string StartupDetail { get; } = OperatingSystem.IsWindows()
        ? "Saves a Windows sign-in entry. Eye Protection opens in the tray."
        : OperatingSystem.IsLinux()
            ? "Saves a Linux sign-in entry. Eye Protection opens in the tray."
            : OperatingSystem.IsMacOS()
                ? "Saves a macOS login item. Eye Protection opens in the tray."
                : "This system cannot start Eye Protection at sign-in.";

    public int SelectedHealthTab
    {
        get => _selectedHealthTab;
        set
        {
            if (SetProperty(ref _selectedHealthTab, value))
            {
                OnPropertyChanged(nameof(TestBreakButtonText));
            }
        }
    }

    public string TestBreakButtonText => SelectedHealthTab switch
    {
        1 => "Water break now",
        2 => "Body break now",
        _ => "Eye break now"
    };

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
                EyeScreen.PreviewCountdownText = BuildCountdownPreview(value);
                NotifyDirty();
            }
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

    public bool BodyBreakEnabled
    {
        get => _bodyBreakEnabled;
        set
        {
            if (SetProperty(ref _bodyBreakEnabled, value))
            {
                NotifyDirty();
            }
        }
    }

    public decimal BodyIntervalHours
    {
        get => _bodyIntervalHours;
        set
        {
            if (SetProperty(ref _bodyIntervalHours, value))
            {
                NotifyDirty();
            }
        }
    }

    public decimal BodyDurationMinutes
    {
        get => _bodyDurationMinutes;
        set
        {
            if (SetProperty(ref _bodyDurationMinutes, value))
            {
                BodyScreen.PreviewCountdownText = BuildBodyCountdownPreview(value);
                NotifyDirty();
            }
        }
    }

    public bool WaterBreakEnabled
    {
        get => _waterBreakEnabled;
        set
        {
            if (SetProperty(ref _waterBreakEnabled, value))
            {
                NotifyDirty();
            }
        }
    }

    public decimal WaterIntervalHours
    {
        get => _waterIntervalHours;
        set
        {
            if (SetProperty(ref _waterIntervalHours, value))
            {
                NotifyDirty();
            }
        }
    }

    public decimal WaterLockDurationSeconds
    {
        get => _waterLockDurationSeconds;
        set
        {
            if (SetProperty(ref _waterLockDurationSeconds, value))
            {
                WaterScreen.PreviewCountdownText = BuildWaterCountdownPreview(value);
                NotifyDirty();
            }
        }
    }

    public bool HasUnsavedChanges
    {
        get
        {
            var saved = _controller.Settings;
            var interval = (int)Math.Round(IntervalMinutes, MidpointRounding.AwayFromZero);
            var duration = (int)Math.Round(LockDurationSeconds, MidpointRounding.AwayFromZero);
            var bodyInterval = (int)Math.Round(BodyIntervalHours, MidpointRounding.AwayFromZero);
            var bodyDuration = (int)Math.Round(BodyDurationMinutes, MidpointRounding.AwayFromZero);
            var waterInterval = ToWaterIntervalMinutes(WaterIntervalHours);
            var waterDuration = (int)Math.Round(WaterLockDurationSeconds, MidpointRounding.AwayFromZero);

            return interval != saved.IntervalMinutes ||
                   duration != saved.LockDurationSeconds ||
                   !EyeScreen.MatchesSaved(saved.Slogan, saved.BackgroundColor, saved.ForegroundColor) ||
                   BodyBreakEnabled != saved.BodyBreakEnabled ||
                   bodyInterval != saved.BodyIntervalHours ||
                   bodyDuration != saved.BodyDurationMinutes ||
                   !BodyScreen.MatchesSaved(saved.BodySlogan, saved.BodyBackgroundColor, saved.BodyForegroundColor) ||
                   WaterBreakEnabled != saved.WaterBreakEnabled ||
                   waterInterval != saved.WaterIntervalMinutes ||
                   waterDuration != saved.WaterLockDurationSeconds ||
                   !WaterScreen.MatchesSaved(saved.WaterSlogan, saved.WaterBackgroundColor, saved.WaterForegroundColor);
        }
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

    public string AppVersion => ProductCatalog.VersionLabel;

    public void RefreshFromController()
    {
        _applyingTheme = true;
        _applyingStartup = true;
        try
        {
            LoadFromSettings(_controller.Settings);
            OnPropertyChanged(nameof(IntervalMinutes));
            OnPropertyChanged(nameof(LockDurationSeconds));
            OnPropertyChanged(nameof(IsSystemTheme));
            OnPropertyChanged(nameof(IsDarkTheme));
            OnPropertyChanged(nameof(IsLightTheme));
            OnPropertyChanged(nameof(StartWithSystem));
            OnPropertyChanged(nameof(BodyBreakEnabled));
            OnPropertyChanged(nameof(BodyIntervalHours));
            OnPropertyChanged(nameof(BodyDurationMinutes));
            OnPropertyChanged(nameof(WaterBreakEnabled));
            OnPropertyChanged(nameof(WaterIntervalHours));
            OnPropertyChanged(nameof(WaterLockDurationSeconds));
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
        _intervalMinutes = settings.IntervalMinutes;
        _lockDurationSeconds = settings.LockDurationSeconds;
        _theme = ThemeService.Normalize(settings.Theme);
        _startWithSystem = settings.StartWithSystem;
        _bodyBreakEnabled = settings.BodyBreakEnabled;
        _bodyIntervalHours = settings.BodyIntervalHours;
        _bodyDurationMinutes = settings.BodyDurationMinutes;
        _waterBreakEnabled = settings.WaterBreakEnabled;
        _waterIntervalHours = settings.WaterIntervalMinutes / 60m;
        _waterLockDurationSeconds = settings.WaterLockDurationSeconds;

        EyeScreen.Load(settings.Slogan, settings.BackgroundColor, settings.ForegroundColor);
        EyeScreen.PreviewCountdownText = BuildCountdownPreview(_lockDurationSeconds);
        BodyScreen.Load(settings.BodySlogan, settings.BodyBackgroundColor, settings.BodyForegroundColor);
        BodyScreen.PreviewCountdownText = BuildBodyCountdownPreview(_bodyDurationMinutes);
        WaterScreen.Load(settings.WaterSlogan, settings.WaterBackgroundColor, settings.WaterForegroundColor);
        WaterScreen.PreviewCountdownText = BuildWaterCountdownPreview(_waterLockDurationSeconds);
    }

    private void Save()
    {
        var interval = (int)Math.Round(IntervalMinutes, MidpointRounding.AwayFromZero);
        var duration = (int)Math.Round(LockDurationSeconds, MidpointRounding.AwayFromZero);
        var bodyInterval = (int)Math.Round(BodyIntervalHours, MidpointRounding.AwayFromZero);
        var bodyDuration = (int)Math.Round(BodyDurationMinutes, MidpointRounding.AwayFromZero);
        var waterInterval = ToWaterIntervalMinutes(WaterIntervalHours);
        var waterDuration = (int)Math.Round(WaterLockDurationSeconds, MidpointRounding.AwayFromZero);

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

        if (!EyeScreen.TryValidate(out var eyeMessages, out var eyeError))
        {
            ShowError(eyeError!);
            return;
        }

        if (bodyInterval < AppSettings.MinBodyIntervalHours || bodyInterval > AppSettings.MaxBodyIntervalHours)
        {
            ShowError($"The body break interval must be between {AppSettings.MinBodyIntervalHours} and {AppSettings.MaxBodyIntervalHours} hours.");
            return;
        }

        if (bodyDuration < AppSettings.MinBodyDurationMinutes || bodyDuration > AppSettings.MaxBodyDurationMinutes)
        {
            ShowError($"The body break length must be between {AppSettings.MinBodyDurationMinutes} and {AppSettings.MaxBodyDurationMinutes} minutes.");
            return;
        }

        if (!BodyScreen.TryValidate(out var bodyMessages, out var bodyError))
        {
            ShowError(bodyError!);
            return;
        }

        if (waterInterval < AppSettings.MinWaterIntervalMinutes || waterInterval > AppSettings.MaxWaterIntervalMinutes)
        {
            ShowError($"The water break interval must be between {AppSettings.MinWaterIntervalMinutes / 60.0:0.#} and {AppSettings.MaxWaterIntervalMinutes / 60.0:0.#} hours.");
            return;
        }

        if (waterDuration < AppSettings.MinWaterLockDurationSeconds || waterDuration > AppSettings.MaxWaterLockDurationSeconds)
        {
            ShowError($"The water break length must be between {AppSettings.MinWaterLockDurationSeconds} and {AppSettings.MaxWaterLockDurationSeconds} seconds.");
            return;
        }

        if (!WaterScreen.TryValidate(out var waterMessages, out var waterError))
        {
            ShowError(waterError!);
            return;
        }

        var updated = new AppSettings
        {
            Slogan = eyeMessages,
            IntervalMinutes = interval,
            LockDurationSeconds = duration,
            BackgroundColor = EyeScreen.BackgroundColorHex,
            ForegroundColor = EyeScreen.ForegroundForSave(),
            Theme = _theme,
            StartWithSystem = StartWithSystem,
            BodyBreakEnabled = BodyBreakEnabled,
            BodyIntervalHours = bodyInterval,
            BodyDurationMinutes = bodyDuration,
            BodySlogan = bodyMessages,
            BodyBackgroundColor = BodyScreen.BackgroundColorHex,
            BodyForegroundColor = BodyScreen.ForegroundForSave(),
            WaterBreakEnabled = WaterBreakEnabled,
            WaterIntervalMinutes = waterInterval,
            WaterLockDurationSeconds = waterDuration,
            WaterSlogan = waterMessages,
            WaterBackgroundColor = WaterScreen.BackgroundColorHex,
            WaterForegroundColor = WaterScreen.ForegroundForSave()
        };

        var error = _controller.SaveSettings(updated);
        if (error is not null)
        {
            ShowError(error);
            return;
        }

        LoadFromSettings(_controller.Settings);
        OnPropertyChanged(nameof(IntervalMinutes));
        OnPropertyChanged(nameof(LockDurationSeconds));
        OnPropertyChanged(nameof(IsSystemTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(StartWithSystem));
        OnPropertyChanged(nameof(BodyBreakEnabled));
        OnPropertyChanged(nameof(BodyIntervalHours));
        OnPropertyChanged(nameof(BodyDurationMinutes));
        OnPropertyChanged(nameof(WaterBreakEnabled));
        OnPropertyChanged(nameof(WaterIntervalHours));
        OnPropertyChanged(nameof(WaterLockDurationSeconds));
        RefreshStatus();
        NotifyDirty();
        ShowSuccess("Settings saved.");
    }

    private void NotifyDirty() => OnPropertyChanged(nameof(HasUnsavedChanges));

    private void TogglePause()
    {
        _controller.TogglePause();
        RefreshStatus();
    }

    private void TestCurrentBreak()
    {
        switch (SelectedHealthTab)
        {
            case 1:
                _controller.WaterTimer.LockNow();
                break;
            case 2:
                _controller.BodyTimer.LockNow();
                break;
            default:
                _controller.Timer.LockNow();
                break;
        }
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

    private static string BuildBodyCountdownPreview(decimal minutes)
    {
        var whole = Math.Max(1, (int)Math.Round(minutes, MidpointRounding.AwayFromZero));
        return BreakText.BodyCountdown(whole);
    }

    private static string BuildWaterCountdownPreview(decimal seconds)
    {
        var whole = Math.Max(1, (int)Math.Round(seconds, MidpointRounding.AwayFromZero));
        return BreakText.WaterCountdown(whole);
    }

    private static int ToWaterIntervalMinutes(decimal hours)
    {
        var minutes = (int)Math.Round(hours * 60m, MidpointRounding.AwayFromZero);
        minutes = (int)(Math.Round(minutes / 30m, MidpointRounding.AwayFromZero) * 30m);
        return Math.Clamp(minutes, AppSettings.MinWaterIntervalMinutes, AppSettings.MaxWaterIntervalMinutes);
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
        var eye = _controller.Timer;
        var body = _controller.BodyTimer;
        var water = _controller.WaterTimer;

        if (eye.IsLocked)
        {
            StatusText = "Eye break in progress";
            NextBreakText = "The desktop will return when the countdown ends.";
        }
        else if (body.IsLocked)
        {
            StatusText = "Body break in progress";
            NextBreakText = "A short walk now; the desktop returns when the countdown ends.";
        }
        else if (water.IsLocked)
        {
            StatusText = "Water break in progress";
            NextBreakText = "Take a sip; the desktop returns when the countdown ends.";
        }
        else if (eye.IsPaused)
        {
            StatusText = "Protection paused";
            NextBreakText = "No breaks will be shown while paused.";
        }
        else
        {
            StatusText = "Protection active";
            NextBreakText = NextBreakTextFor(eye, body, water);
        }

        PauseButtonText = eye.IsPaused ? "Resume" : "Pause";
    }

    private static string NextBreakTextFor(
        FocusTimerService eye,
        FocusTimerService body,
        FocusTimerService water)
    {
        (string Label, TimeSpan Remaining)? next = null;

        void Consider(string label, FocusTimerService timer)
        {
            if (!timer.IsStarted || timer.TimeUntilNextBreak is not { } remaining)
            {
                return;
            }

            if (next is null || remaining < next.Value.Remaining)
            {
                next = (label, remaining);
            }
        }

        Consider("eye", eye);
        Consider("body", body);
        Consider("water", water);

        return next is { } value
            ? $"Next {value.Label} break in {FormatDuration(value.Remaining)}"
            : "Waiting for the schedule.";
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
        _controller.BodyTimer.StateChanged -= OnTimerStateChanged;
        _controller.BodyTimer.Tick -= OnTimerTick;
        _controller.WaterTimer.StateChanged -= OnTimerStateChanged;
        _controller.WaterTimer.Tick -= OnTimerTick;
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
