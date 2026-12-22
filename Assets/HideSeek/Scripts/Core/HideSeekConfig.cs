using System;
using System.Collections.Generic;

namespace Game.HideSeek.Core
{
    /// <summary>
    /// Tunable match settings. Field names match the JSON keys in StreamingAssets/hideseek_config.json.
    /// Public fields so Unity's JsonUtility can fill them; always call <see cref="Sanitize"/> after loading.
    /// </summary>
    [Serializable]
    public sealed class HideSeekConfig
    {
        public const float MinPhaseSeconds = 5f;
        public const float MaxPhaseSeconds = 3600f;
        public const float MinCatchRange = 0.5f;
        public const float MaxCatchRange = 10f;

        public float hideDurationSeconds = 300f;
        public float seekDurationSeconds = 300f;
        public float rouletteDurationSeconds = 4.5f;
        public float seekerMaxHealth = 9999f;
        public float hiderMaxHealth = 100f;
        public float roundEndDelaySeconds = 5f;
        /// <summary>How close (metres, eyes to body) the Seeker must be for a left click to catch. Applies to bots too.</summary>
        public float catchRangeMeters = 2.5f;
        /// <summary>How hard a Hider's click shoves another Hider (metres per second; about 0.9 m of slide at 6). Same reach as a catch.</summary>
        public float hiderPushSpeedMetersPerSecond = 6f;
        /// <summary>0 = different every run. Any other value makes seeker picks repeatable.</summary>
        public int randomSeed;

        /// <summary>Clamps every value into a safe range and lists what was changed.</summary>
        public void Sanitize(List<string> warnings)
        {
            hideDurationSeconds = Clamp(nameof(hideDurationSeconds), hideDurationSeconds, MinPhaseSeconds, MaxPhaseSeconds, 300f, warnings);
            seekDurationSeconds = Clamp(nameof(seekDurationSeconds), seekDurationSeconds, MinPhaseSeconds, MaxPhaseSeconds, 300f, warnings);
            rouletteDurationSeconds = Clamp(nameof(rouletteDurationSeconds), rouletteDurationSeconds, 1f, 15f, 4.5f, warnings);
            seekerMaxHealth = Clamp(nameof(seekerMaxHealth), seekerMaxHealth, 1f, 1000000f, 9999f, warnings);
            hiderMaxHealth = Clamp(nameof(hiderMaxHealth), hiderMaxHealth, 1f, 1000000f, 100f, warnings);
            roundEndDelaySeconds = Clamp(nameof(roundEndDelaySeconds), roundEndDelaySeconds, 0f, 60f, 5f, warnings);
            catchRangeMeters = Clamp(nameof(catchRangeMeters), catchRangeMeters, MinCatchRange, MaxCatchRange, 2.5f, warnings);
            hiderPushSpeedMetersPerSecond = Clamp(nameof(hiderPushSpeedMetersPerSecond), hiderPushSpeedMetersPerSecond, 0f, 30f, 6f, warnings);
        }

        public HideSeekConfig Clone() => (HideSeekConfig)MemberwiseClone();

        private static float Clamp(string field, float value, float min, float max, float fallback, List<string> warnings)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                warnings?.Add($"{field} was not a number; using {fallback}.");
                return fallback;
            }
            if (value < min || value > max)
            {
                float clamped = value < min ? min : max;
                warnings?.Add($"{field}={value} is outside {min}..{max}; using {clamped}.");
                return clamped;
            }
            return value;
        }
    }
}
