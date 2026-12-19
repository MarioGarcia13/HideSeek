using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Carries out what was picked in the main menu once this map has loaded: solo closes the F2 menu and starts a
    /// match with bots; host and join start the session, with the F2 menu open to show the join code or progress.
    /// Without a request (scene opened directly in the editor) nothing changes.
    /// </summary>
    public sealed class LaunchApplier : MonoBehaviour
    {
        [SerializeField] private NetSession _session;
        [SerializeField] private MultiplayerMenu _menu;

        private void Start()
        {
            var mode = GameLaunch.Take(out string playerName, out string target);
            string name = NetProtocol.CleanName(playerName, string.Empty);
            switch (mode)
            {
                case GameLaunch.Mode.Solo:
                    if (!_session.Director.BotsEnabled) _session.Director.SetBotsEnabled(true);
                    _menu.SetOpen(false);
                    _session.Director.StartMatch();
                    break;
                case GameLaunch.Mode.HostOnline:
                    _menu.SetOpen(true);
                    _session.HostOnline(name.Length > 0 ? name : "Host");
                    break;
                case GameLaunch.Mode.HostDirect:
                    _menu.SetOpen(true);
                    _session.HostDirect(name.Length > 0 ? name : "Host");
                    break;
                case GameLaunch.Mode.JoinOnline:
                    _menu.SetOpen(true);
                    _session.JoinOnline(target, name.Length > 0 ? name : "Friend");
                    break;
                case GameLaunch.Mode.JoinDirect:
                    _menu.SetOpen(true);
                    _session.JoinDirect(target, name.Length > 0 ? name : "Friend");
                    break;
            }
        }
    }
}
