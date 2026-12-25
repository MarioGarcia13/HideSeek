using System;
using System.Collections.Generic;

namespace Game.HideSeek.Core
{
    /// <summary>What the host can change in the lobby. Everyone sees it; the host's match runs with it.</summary>
    [Serializable]
    public sealed class MatchSettingsData
    {
        public float HideSeconds = 300f;
        public float SeekSeconds = 300f;
        public float BreakSeconds = 5f;
        public float CatchReach = 2.5f;
        public float ShoveSpeed = 6f;
        public bool Bots = true;

        /// <summary>The starting values come from hideseek_config.json, like the rest of the rules.</summary>
        public static MatchSettingsData From(HideSeekConfig config) => new MatchSettingsData
        {
            HideSeconds = config.hideDurationSeconds,
            SeekSeconds = config.seekDurationSeconds,
            BreakSeconds = config.roundEndDelaySeconds,
            CatchReach = config.catchRangeMeters,
            ShoveSpeed = config.hiderPushSpeedMetersPerSecond,
        };

        public void ApplyTo(HideSeekConfig config)
        {
            config.hideDurationSeconds = HideSeconds;
            config.seekDurationSeconds = SeekSeconds;
            config.roundEndDelaySeconds = BreakSeconds;
            config.catchRangeMeters = CatchReach;
            config.hiderPushSpeedMetersPerSecond = ShoveSpeed;
            config.Sanitize(null);
        }

        public MatchSettingsData Clone() => (MatchSettingsData)MemberwiseClone();
    }

    /// <summary>
    /// One line in the lobby's match settings: its name, the values to step through and how to show them.
    /// To add a rule: a field above, a line in From and ApplyTo, one in NetProtocol's lobby messages, and an entry here.
    /// </summary>
    public sealed class MatchRule
    {
        public readonly string Label;
        private readonly float[] _options;
        private readonly Func<MatchSettingsData, float> _get;
        private readonly Action<MatchSettingsData, float> _set;
        private readonly Func<float, string> _show;

        private MatchRule(string label, float[] options, Func<MatchSettingsData, float> get, Action<MatchSettingsData, float> set,
            Func<float, string> show)
        {
            Label = label;
            _options = options;
            _get = get;
            _set = set;
            _show = show;
        }

        private static readonly float[] Times = { 30f, 60f, 120f, 180f, 240f, 300f, 420f, 600f, 900f };

        public static readonly IReadOnlyList<MatchRule> All = new[]
        {
            new MatchRule("Hiding time", Times, s => s.HideSeconds, (s, v) => s.HideSeconds = v, Clock),
            new MatchRule("Seeking time", Times, s => s.SeekSeconds, (s, v) => s.SeekSeconds = v, Clock),
            new MatchRule("Break between rounds", new[] { 3f, 5f, 10f, 15f, 30f }, s => s.BreakSeconds, (s, v) => s.BreakSeconds = v, Clock),
            new MatchRule("Catch reach", new[] { 1.5f, 2f, 2.5f, 3f, 4f }, s => s.CatchReach, (s, v) => s.CatchReach = v, v => Number(v) + " m"),
            new MatchRule("Hider shove", new[] { 0f, 3f, 6f, 10f, 15f }, s => s.ShoveSpeed, (s, v) => s.ShoveSpeed = v, Shove),
            new MatchRule("Bots", new[] { 0f, 1f }, s => s.Bots ? 1f : 0f, (s, v) => s.Bots = v > 0f, v => v > 0f ? "On" : "Off"),
        };

        public string Show(MatchSettingsData settings) => _show(_get(settings));
        public bool CanStep(MatchSettingsData settings, int direction) => Next(settings, direction, out _);

        /// <summary>Moves to the next larger (1) or smaller (-1) option. Works from any value, also one that is not in the list.</summary>
        public void Step(MatchSettingsData settings, int direction)
        {
            if (Next(settings, direction, out float value)) _set(settings, value);
        }

        private bool Next(MatchSettingsData settings, int direction, out float value)
        {
            float now = _get(settings);
            for (int i = 0; i < _options.Length; i++)
            {
                value = _options[direction > 0 ? i : _options.Length - 1 - i];
                if (direction > 0 ? value > now + 0.001f : value < now - 0.001f) return true;
            }
            value = now;
            return false;
        }

        private static string Clock(float seconds)
        {
            int whole = (int)Math.Round(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }

        private static string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static string Shove(float speed) => speed <= 0f ? "Off" : speed < 6f ? "Light" : speed < 10f ? "Normal" : speed < 15f ? "Strong" : "Huge";
    }
}
