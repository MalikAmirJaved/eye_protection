using System;
using System.Collections.Generic;
using System.Linq;
using EyeProtection.Models;

namespace EyeProtection.Services;

/// <summary>
/// Draws lock-screen messages without repeating any phrase until every message
/// in the current pool has been shown, then reshuffles for the next cycle.
/// </summary>
public sealed class SloganDeck
{
    private readonly Dictionary<BreakKind, DeckState> _states = new();
    private readonly object _sync = new();

    public string Next(BreakKind kind, AppSettings settings, Random? random = null)
    {
        var pool = BreakText.MessagesFor(kind, settings);
        return Next(kind, pool, random);
    }

    public string Next(BreakKind kind, IReadOnlyList<string> messages, Random? random = null)
    {
        if (messages.Count == 0)
        {
            return AppSettings.DefaultSlogan;
        }

        if (messages.Count == 1)
        {
            return messages[0];
        }

        lock (_sync)
        {
            if (!_states.TryGetValue(kind, out var state) ||
                !state.Matches(messages) ||
                state.Remaining.Count == 0)
            {
                state = DeckState.Create(messages, random ?? Random.Shared);
                _states[kind] = state;
            }

            return state.Draw();
        }
    }

    public void Reset(BreakKind? kind = null)
    {
        lock (_sync)
        {
            if (kind is { } value)
            {
                _states.Remove(value);
                return;
            }

            _states.Clear();
        }
    }

    private sealed class DeckState
    {
        private readonly string[] _poolSignature;
        private readonly List<string> _remaining;

        private DeckState(string[] poolSignature, List<string> remaining)
        {
            _poolSignature = poolSignature;
            _remaining = remaining;
        }

        public IReadOnlyList<string> Remaining => _remaining;

        public static DeckState Create(IReadOnlyList<string> messages, Random random)
        {
            var pool = messages.ToArray();
            var remaining = pool.ToList();
            Shuffle(remaining, random);
            return new DeckState(pool, remaining);
        }

        public bool Matches(IReadOnlyList<string> messages)
        {
            if (messages.Count != _poolSignature.Length)
            {
                return false;
            }

            for (var i = 0; i < _poolSignature.Length; i++)
            {
                if (!string.Equals(_poolSignature[i], messages[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        public string Draw()
        {
            if (_remaining.Count == 0)
            {
                throw new InvalidOperationException("The slogan deck is empty.");
            }

            var next = _remaining[0];
            _remaining.RemoveAt(0);
            return next;
        }

        private static void Shuffle(IList<string> values, Random random)
        {
            for (var i = values.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (values[i], values[j]) = (values[j], values[i]);
            }
        }
    }
}
