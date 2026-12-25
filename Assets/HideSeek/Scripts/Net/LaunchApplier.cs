using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Carries out what was picked in the main menu once this map has loaded: solo closes the F2 menu and starts a match
    /// with bots. Without a request (scene opened directly in the editor, or an online match) nothing changes.
    /// </summary>
    public sealed class LaunchApplier : MonoBehaviour
    {
        [SerializeField] private NetSession _session;
        [SerializeField] private MultiplayerMenu _menu;

        private void Start()
        {
            if (GameLaunch.Take(out _, out _) != GameLaunch.Mode.Solo) return;
            if (!_session.Director.BotsEnabled) _session.Director.SetBotsEnabled(true);
            _menu.SetOpen(false);
            _session.Director.StartMatch();
        }
    }
}
