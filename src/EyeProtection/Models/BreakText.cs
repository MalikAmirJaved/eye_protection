namespace EyeProtection.Models;

/// <summary>
/// Default break copy, multiline message helpers, and countdown labels.
/// </summary>
public static class BreakText
{
    public const int MaxMessages = 24;
    public const int MaxMessageLength = 160;

    public static string DefaultWaterSlogan { get; } =
        "Sip steady, not all at once—between tabs, not after headaches.";

    public static IReadOnlyList<string> DefaultEyeMessages { get; } =
    [
        AppSettings.DefaultSlogan,
        "Look farther than the screen—your eyes will thank you.",
        "Blink, breathe, then come back sharper.",
        "A short rest now keeps focus longer.",
        "Ease the strain. Soften the gaze. Return clear."
    ];

    public static IReadOnlyList<string> DefaultBodyMessages { get; } =
    [
        BodySlogan(AppSettings.DefaultBodyDurationMinutes),
        "Stand up. Stretch. Let your shoulders drop.",
        "A short walk now resets the rest of the hour.",
        "Move a little—your body has been waiting.",
        "Leave the chair. Come back lighter.",
        "Unstick your posture. Two minutes is enough."
    ];

    public static IReadOnlyList<string> DefaultWaterMessages { get; } =
    [
        DefaultWaterSlogan,
        "One calm sip now beats a dry, foggy afternoon.",
        "Hydrate between tabs—your brain runs on water too.",
        "Small sips. Steady focus. Fewer headaches.",
        "Pause. Drink. Keep the clarity coming.",
        "Fill the glass before the thirst shouts."
    ];

    public static string DefaultEyeSloganText => Join(DefaultEyeMessages);

    public static string DefaultBodySloganText => Join(DefaultBodyMessages);

    public static string DefaultWaterSloganText => Join(DefaultWaterMessages);

    public static string BodySlogan(int minutes)
    {
        var value = Math.Max(1, minutes);
        return value == 1
            ? "For body health, you should probably take a short walk of 1 minute."
            : $"For body health, you should probably take a short walk of {value} minutes.";
    }

    public static string BodyCountdown(int minutes)
    {
        var value = Math.Max(1, minutes);
        return value == 1
            ? "1 minute away from the desk"
            : $"{value} minutes away from the desk";
    }

    public static string WaterCountdown(int seconds)
    {
        var value = Math.Max(1, seconds);
        return value == 1
            ? "1 second to sip"
            : $"{value} seconds to sip";
    }

    public static IReadOnlyList<string> DefaultMessages(BreakKind kind) =>
        kind switch
        {
            BreakKind.Body => DefaultBodyMessages,
            BreakKind.Water => DefaultWaterMessages,
            _ => DefaultEyeMessages
        };

    public static string ConfiguredText(BreakKind kind, AppSettings settings) =>
        kind switch
        {
            BreakKind.Body => settings.BodySlogan,
            BreakKind.Water => settings.WaterSlogan,
            _ => settings.Slogan
        };

    public static IReadOnlyList<string> MessagesFor(BreakKind kind, AppSettings settings) =>
        NormalizeList(Parse(ConfiguredText(kind, settings)), DefaultMessages(kind));

    public static IReadOnlyList<string> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n', StringSplitOptions.None)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Select(line => line.Length > MaxMessageLength ? line[..MaxMessageLength] : line)
            .Take(MaxMessages)
            .ToArray();
    }

    public static string Join(IEnumerable<string> messages) =>
        string.Join(Environment.NewLine, NormalizeList(messages, []));

    public static string NormalizeText(string? text, IReadOnlyList<string> defaults)
    {
        var messages = NormalizeList(Parse(text), defaults);
        return Join(messages);
    }

    public static string PreviewMessage(string? text, IReadOnlyList<string> defaults)
    {
        var messages = NormalizeList(Parse(text), defaults);
        return messages[0];
    }

    private static IReadOnlyList<string> NormalizeList(
        IEnumerable<string> messages,
        IReadOnlyList<string> defaults)
    {
        var cleaned = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var message in messages)
        {
            var trimmed = message.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.Length > MaxMessageLength)
            {
                trimmed = trimmed[..MaxMessageLength];
            }

            if (!seen.Add(trimmed))
            {
                continue;
            }

            cleaned.Add(trimmed);
            if (cleaned.Count >= MaxMessages)
            {
                break;
            }
        }

        if (cleaned.Count == 0)
        {
            return defaults.Count == 0 ? [AppSettings.DefaultSlogan] : defaults.ToArray();
        }

        return cleaned;
    }
}
