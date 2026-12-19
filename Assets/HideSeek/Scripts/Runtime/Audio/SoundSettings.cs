using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// The player's own volume choices, 0 to 1, remembered on this computer. Music covers the background loops and any
    /// music added later; Main covers everything.
    /// </summary>
    public static class SoundSettings
    {
        private const string MainKey = "hideseek.volume.main";
        private const string MusicKey = "hideseek.volume.music";

        private static float s_main = 1f, s_music = 1f;

        public static event Action Changed;

        public static float Main { get => s_main; set => Change(ref s_main, MainKey, value); }
        public static float Music { get => s_music; set => Change(ref s_music, MusicKey, value); }

        /// <summary>What to multiply a volume by. Squared, because half the loudness power still sounds nearly full.</summary>
        public static float MainGain => s_main * s_main;
        public static float MusicGain => s_music * s_music;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Load()
        {
            Changed = null;
            s_main = Mathf.Clamp01(PlayerPrefs.GetFloat(MainKey, 1f));
            s_music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        }

        private static void Change(ref float current, string key, float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(current, value)) return;
            current = value;
            PlayerPrefs.SetFloat(key, value);
            Changed?.Invoke();
        }
    }
}
