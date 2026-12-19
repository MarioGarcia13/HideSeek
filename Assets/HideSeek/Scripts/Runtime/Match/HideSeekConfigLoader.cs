using System;
using System.Collections.Generic;
using System.IO;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Loads <see cref="HideSeekConfig"/> without recompiling. Lookup order:
    /// 1. persistentDataPath/hideseek_config.json (per-machine override),
    /// 2. StreamingAssets/hideseek_config.json (shipped with the build),
    /// 3. built-in defaults.
    /// Keys missing from the file keep their defaults; every value is clamped to a safe range.
    /// </summary>
    public static class HideSeekConfigLoader
    {
        public const string FileName = "hideseek_config.json";

        public static HideSeekConfig Load(out string source, List<string> warnings)
        {
            var config = new HideSeekConfig();
            source = "built-in defaults";

            foreach (string path in CandidatePaths())
            {
                if (!File.Exists(path)) continue;
                try
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path), config);
                    source = path;
                    break;
                }
                catch (Exception e)
                {
                    warnings.Add($"Could not read {path}: {e.Message}. Trying the next location.");
                    config = new HideSeekConfig();
                }
            }

            config.Sanitize(warnings);
            return config;
        }

        private static IEnumerable<string> CandidatePaths()
        {
            yield return Path.Combine(Application.persistentDataPath, FileName);
            // Note: on Android/WebGL StreamingAssets is not a plain folder and needs UnityWebRequest instead.
            yield return Path.Combine(Application.streamingAssetsPath, FileName);
        }
    }
}
