using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.HideSeek
{
    /// <summary>
    /// A request carried into the next scene, which reads it once when it starts (<see cref="Take"/>): the main menu asks
    /// a map to play solo, and a map's F2 menu asks the main menu to host or join a lobby. Opening a map scene directly in
    /// the editor leaves it empty, and the F2 menu opens.
    /// </summary>
    public static class GameLaunch
    {
        public enum Mode { None, Solo, HostOnline, HostDirect, JoinOnline, JoinDirect }

        public const string MenuScene = "HideSeek_MainMenu";
        public const string NameKey = "hideseek.playerName";

        private static Mode s_mode;
        private static string s_target, s_name;

        /// <summary>Remembers the request and loads the scene. Target is the join code or IP address.</summary>
        public static void Start(Mode mode, string scene, string playerName = null, string target = null)
        {
            s_mode = mode;
            s_name = playerName;
            s_target = target;
            PlayerPrefs.Save();
            SceneManager.LoadScene(scene);
        }

        /// <summary>The pending request, cleared once read.</summary>
        public static Mode Take(out string playerName, out string target)
        {
            Mode mode = s_mode;
            playerName = s_name;
            target = s_target;
            s_mode = Mode.None;
            s_name = s_target = null;
            return mode;
        }

        public static bool HasMenu => Application.CanStreamedLevelBeLoaded(MenuScene);

        public static void BackToMenu()
        {
            s_mode = Mode.None;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(MenuScene);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            s_mode = Mode.None;
            s_name = s_target = null;
        }
    }
}
