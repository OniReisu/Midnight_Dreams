using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Skua.Core.Scripts;

internal sealed class CooldownWatch
{
    // Bits 0..3 correspond to Flash indices 1..4 and keyboard keys 2..5.
    // Never include the basic attack or consumable in the recovery vote.
    internal readonly record struct Result(int Suspect, int Warning, int Confirm);
    private struct Timer
    {
        public long Cast, Since, LastSample;
        public bool Suspect, Warned, Confirmed;
    }

    private readonly Timer[] _timers = new Timer[4];
    private string? _session;
    private long _nextRelog;

    internal static string Keys(int mask) =>
        string.Join(", ", Enumerable.Range(0,4).Where(i => (mask & (1 << i)) != 0).Select(i => i+2));

    internal static bool OptIn(IEnumerable<string> lines) => lines.Any(line =>
        string.Equals(line.Trim(), "CooldownFullRelog: True", StringComparison.OrdinalIgnoreCase));

    internal static bool IsControl(string? category, string? name) =>
        category?.Trim().ToLowerInvariant() is "stun" or "stone" or "disable" or "silence" or "mute" or "petrify"
        || name?.Trim().ToLowerInvariant() is "stun" or "stunned" or "silence" or "silenced" or "muted" or "petrified";

    internal bool Reserve(long now)
    {
        if (now < _nextRelog) return false;
        _nextRelog = now + 900_000;
        return true;
    }

    internal void Reset()
    {
        _session = null;
        Array.Clear(_timers);
    }

    // 'ticks' measures continuous observations. Only the game's own timestamps
    // use wall time. A brief global cooldown gives no evidence in either direction.
    internal Result Observe(long ticks, string session, JArray active, long utc, double haste,
        int mana, bool globalCooldown, Func<int,bool> canUse, Func<bool> controlled)
    {
        if (session != _session)
        {
            Reset();
            _session = session;
        }
        if (globalCooldown) return default;

        int suspect = 0, warning = 0, overdue = 0, single = 0, alreadyConfirmed = 0;
        double factor = 1 - Math.Clamp(haste, -1, 0.5);
        for (int i = 0; i < _timers.Length; i++)
        {
            int slot = i + 1;
            ref Timer timer = ref _timers[i];
            if (slot >= active.Count || active[slot] is not JObject skill)
            {
                timer = default;
                continue;
            }

            long cast;
            try
            {
                double cd = (double?)skill["OldCD"] ?? (double?)skill["cd"] ?? 0;
                cast = (long?)skill["ts"] ?? 0;
                double ready = cast + Math.Round(cd * factor);
                if (cd <= 0 || !double.IsFinite(ready) || cast < 1_000_000_000_000L ||
                    mana < ((int?)skill["mp"] ?? 0) ||
                    (utc <= ready + 2500 && cast <= utc + 10_000) || canUse(slot))
                {
                    timer = default;
                    continue;
                }
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException or InvalidCastException)
            {
                // A malformed field must not discard the other skills' observations.
                timer = default;
                continue;
            }

            if (timer.Cast != cast || ticks < timer.LastSample || ticks - timer.LastSample > 5500)
                timer = new Timer { Cast = cast, Since = ticks };
            timer.LastSample = ticks;
            long elapsed = ticks - timer.Since;
            int bit = 1 << i;
            if (elapsed >= 15_000 && !timer.Suspect) { timer.Suspect = true; suspect |= bit; }
            if (elapsed >= 30_000)
            {
                overdue |= bit;
                if (!timer.Warned) { timer.Warned = true; warning |= bit; }
            }
            if (elapsed >= 60_000) single |= bit;
            if (timer.Confirmed) alreadyConfirmed |= bit;
        }

        if (_timers.Any(t => t.Cast != 0) && controlled())
        {
            Reset();
            return default;
        }

        // Both members of a pair must independently reach 30 seconds.
        int eligible = (overdue & (overdue - 1)) != 0 ? overdue : single;
        int confirm = (eligible & ~alreadyConfirmed) != 0 ? eligible : 0;
        for (int i = 0; i < _timers.Length; i++)
            if ((confirm & (1 << i)) != 0) _timers[i].Confirmed = true;
        return new(suspect, warning & ~confirm, confirm);
    }
}
