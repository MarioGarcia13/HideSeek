using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Makes the Windows build that goes to friends and raises the game version first (0.2.0 to 0.3.0). Online play
    /// compares that version, so a release made any other way must raise it by hand in Player Settings.
    /// </summary>
    public static class ReleaseBuilder
    {
        private const string Output = "Builds/HideSeek_Multiplayer/HideSeek.exe";

        // The main menu first: the build opens on the first scene.
        private static readonly string[] Scenes =
        {
            "Assets/HideSeek/Scenes/HideSeek_MainMenu.unity",
            "Assets/HideSeek/Scenes/HideSeek_MedicalPlaza.unity",
            "Assets/HideSeek/Scenes/HideSeek_SpiralPark.unity",
            "Assets/HideSeek/Scenes/HideSeek_Arena.unity",
        };

        [MenuItem("Tools/Hide and Seek/Build Release (Raises The Version)", priority = 200)]
        public static void BuildRelease()
        {
            string before = PlayerSettings.bundleVersion;
            PlayerSettings.bundleVersion = Next(before);
            bool succeeded = false;
            try
            {
                var summary = BuildPipeline.BuildPlayer(Scenes, Output, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
                succeeded = summary.result == BuildResult.Succeeded;
                if (!succeeded) throw new InvalidOperationException($"Release build {summary.result}: {summary.totalErrors} errors.");
                Debug.Log($"[Release] Built version {PlayerSettings.bundleVersion}: {summary.totalErrors} errors, {summary.totalWarnings} warnings.");
            }
            finally
            {
                if (!succeeded) PlayerSettings.bundleVersion = before;
                AssetDatabase.SaveAssets();
            }
        }

        private static string Next(string version)
        {
            var current = Version.Parse(version);
            return $"{current.Major}.{current.Minor + 1}.0";
        }
    }
}
