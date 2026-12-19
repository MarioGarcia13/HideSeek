using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>The player's comfort choices, remembered on this computer. Shake scales every camera shake, kick and FOV change.</summary>
    public static class ViewSettings
    {
        private const string ShakeKey = "hideseek.view.shake";
        private static float s_shake = 1f;

        /// <summary>Fires when the shake slider is let go, so the new strength can be felt.</summary>
        public static event Action PreviewRequested;

        public static float Shake
        {
            get => s_shake;
            set
            {
                s_shake = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(ShakeKey, s_shake);
            }
        }

        public static void Preview() => PreviewRequested?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Load()
        {
            PreviewRequested = null;
            s_shake = Mathf.Clamp01(PlayerPrefs.GetFloat(ShakeKey, 1f));
        }
    }
}
