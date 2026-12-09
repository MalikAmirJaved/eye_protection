using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EyeProtection.Models;
using EyeProtection.Services;

namespace EyeProtection.ViewModels;

/// <summary>
/// Shared break-screen editing state (messages, colors, preview) for one health tab.
/// </summary>
public sealed class BreakScreenEditor : ObservableObject
{
    private readonly Action _notifyDirty;
    private string _messagesText;
    private string _backgroundColorHex;
    private string _textColorHex = string.Empty;
    private bool _useCustomTextColor;
    private Color _backgroundColor = Colors.Black;
    private Color _textColor = Colors.White;
    private bool _syncingColor;
    private IBrush _previewBrush = Brushes.Black;
    private IBrush _previewForegroundBrush = Brushes.White;
    private IBrush _previewMutedBrush = new SolidColorBrush(Color.FromRgb(0xA7, 0xB3, 0xC0));
    private string _previewCountdownText;
    private string _previewMessage;

    public BreakScreenEditor(
        BreakKind kind,
        string messagesText,
        string backgroundColorHex,
        string foregroundColorHex,
        string previewCountdownText,
        Action notifyDirty)
    {
        Kind = kind;
        _notifyDirty = notifyDirty;
        _messagesText = messagesText;
        _backgroundColorHex = backgroundColorHex;
        _textColorHex = foregroundColorHex ?? string.Empty;
        _useCustomTextColor = ColorUtility.TryNormalizeHex(_textColorHex, out _);
        _backgroundColor = ColorUtility.Parse(backgroundColorHex, Colors.Black);
        _textColor = _useCustomTextColor
            ? ColorUtility.Parse(_textColorHex, Colors.White)
            : ColorUtility.ForegroundFor(_backgroundColor);
        _previewCountdownText = previewCountdownText;
        _previewMessage = BreakText.PreviewMessage(messagesText, BreakText.DefaultMessages(kind));

        ColorChoices = ProductCatalog.BreakColors
            .Select(color => new ColorChoice(color.Hex, color.Name))
            .ToArray();

        SelectSwatchCommand = new RelayCommand<string>(hex =>
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                BackgroundColorHex = hex;
            }
        });

        UpdatePreviewBrush();
        UpdateSwatchSelection();
    }

    public BreakKind Kind { get; }

    public IReadOnlyList<ColorChoice> ColorChoices { get; }

    public ICommand SelectSwatchCommand { get; }

    public string MessagesText
    {
        get => _messagesText;
        set
        {
            if (!SetProperty(ref _messagesText, value))
            {
                return;
            }

            PreviewMessage = BreakText.PreviewMessage(value, BreakText.DefaultMessages(Kind));
            _notifyDirty();
        }
    }

    public string BackgroundColorHex
    {
        get => _backgroundColorHex;
        set
        {
            if (!SetProperty(ref _backgroundColorHex, value))
            {
                return;
            }

            SyncBackgroundFromHex();
            UpdatePreviewBrush();
            UpdateSwatchSelection();
            _notifyDirty();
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
            if (!SetProperty(ref _textColorHex, value))
            {
                return;
            }

            SyncTextFromHex();
            UpdatePreviewBrush();
            _notifyDirty();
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
                var automatic = ColorUtility.ForegroundFor(
                    ColorUtility.Parse(BackgroundColorHex, Colors.Black));
                TextColorHex = ColorUtility.ToHex(automatic);
            }

            UpdatePreviewBrush();
            _notifyDirty();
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
        set => SetProperty(ref _previewCountdownText, value);
    }

    public string PreviewMessage
    {
        get => _previewMessage;
        private set => SetProperty(ref _previewMessage, value);
    }

    public string WatermarkHex => Kind switch
    {
        BreakKind.Body => "#0C1B14",
        BreakKind.Water => "#0B1220",
        _ => "#000000"
    };

    public void Load(string messagesText, string backgroundColorHex, string foregroundColorHex)
    {
        _messagesText = messagesText;
        _backgroundColorHex = backgroundColorHex;
        _textColorHex = foregroundColorHex ?? string.Empty;
        _useCustomTextColor = ColorUtility.TryNormalizeHex(_textColorHex, out _);
        _backgroundColor = ColorUtility.Parse(backgroundColorHex, Colors.Black);
        _textColor = _useCustomTextColor
            ? ColorUtility.Parse(_textColorHex, Colors.White)
            : ColorUtility.ForegroundFor(_backgroundColor);
        _previewMessage = BreakText.PreviewMessage(messagesText, BreakText.DefaultMessages(Kind));

        OnPropertyChanged(nameof(MessagesText));
        OnPropertyChanged(nameof(BackgroundColorHex));
        OnPropertyChanged(nameof(BackgroundHsv));
        OnPropertyChanged(nameof(TextColorHex));
        OnPropertyChanged(nameof(TextHsv));
        OnPropertyChanged(nameof(UseCustomTextColor));
        OnPropertyChanged(nameof(PreviewMessage));
        UpdatePreviewBrush();
        UpdateSwatchSelection();
    }

    public bool MatchesSaved(string savedMessages, string savedBackground, string savedForeground)
    {
        var colorMatches = ColorUtility.TryNormalizeHex(BackgroundColorHex, out var hex) &&
                           string.Equals(hex, savedBackground, StringComparison.OrdinalIgnoreCase);
        var draftText = UseCustomTextColor && ColorUtility.TryNormalizeHex(TextColorHex, out var textHex)
            ? textHex
            : string.Empty;
        var savedText = savedForeground ?? string.Empty;
        var draftMessages = BreakText.NormalizeText(MessagesText, BreakText.DefaultMessages(Kind));
        var normalizedSaved = BreakText.NormalizeText(savedMessages, BreakText.DefaultMessages(Kind));

        return string.Equals(draftMessages, normalizedSaved, StringComparison.Ordinal) &&
               colorMatches &&
               string.Equals(draftText, savedText, StringComparison.OrdinalIgnoreCase);
    }

    public bool TryValidate(out string normalizedMessages, out string? error)
    {
        normalizedMessages = BreakText.NormalizeText(MessagesText, BreakText.DefaultMessages(Kind));
        var lines = BreakText.Parse(normalizedMessages);
        if (lines.Count == 0)
        {
            error = $"Enter at least one {Kind.ToString().ToLowerInvariant()} break message.";
            return false;
        }

        if (!ColorUtility.TryNormalizeHex(BackgroundColorHex, out _))
        {
            error = $"Use a six-digit {Kind.ToString().ToLowerInvariant()} break color such as {WatermarkHex}.";
            return false;
        }

        error = null;
        return true;
    }

    public string ForegroundForSave() =>
        UseCustomTextColor ? TextColorHex : string.Empty;

    private void UpdateSwatchSelection()
    {
        var current = ColorUtility.TryNormalizeHex(BackgroundColorHex, out var hex) ? hex : null;
        foreach (var choice in ColorChoices)
        {
            choice.IsSelected = current is not null &&
                                string.Equals(choice.Hex, current, StringComparison.OrdinalIgnoreCase);
        }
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
}
