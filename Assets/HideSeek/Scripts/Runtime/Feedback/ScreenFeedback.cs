using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// What the screen overlay should show. Gameplay listeners write here; the overlay (UI) reads it each frame.
    /// Nothing here allocates.
    /// </summary>
    public static class ScreenFeedback
    {
        /// <summary>(colour with alpha, seconds to fade)</summary>
        public static event Action<Color, float> Flashed;
        /// <summary>A dark vignette that hits at this strength and fades.</summary>
        public static event Action<float> VignetteSlammed;
        public static event Action HitConfirmed;
        /// <summary>The danger fades after a close call.</summary>
        public static event Action Escaped;

        /// <summary>0..1 how close the Seeker feels. Drives the lasting vignette.</summary>
        public static float Tension;
        /// <summary>Set to 1 on each heartbeat; the overlay lets it fade.</summary>
        public static float HeartPulse;
        public static bool InsideWall;

        public static void Flash(Color color, float seconds) => Flashed?.Invoke(color, seconds);
        public static void SlamVignette(float strength) => VignetteSlammed?.Invoke(strength);
        public static void ConfirmHit() => HitConfirmed?.Invoke();
        public static void Escape() => Escaped?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Flashed = null;
            VignetteSlammed = null;
            HitConfirmed = null;
            Escaped = null;
            Tension = HeartPulse = 0f;
            InsideWall = false;
        }
    }
}
