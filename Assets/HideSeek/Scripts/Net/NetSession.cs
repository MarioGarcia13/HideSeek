using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using Unity.Netcode;
using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Runs the online match in a map. The connection, the players and the settings come from the
    /// <see cref="LobbyManager"/>; without one, or outside a match, the map is offline (solo or practice).
    /// The host starts the match when every friend has the map open.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class NetSession : MonoBehaviour
    {
        public enum SessionState { Offline, Loading, Hosting, Joined, Leaving }

        // A friend who takes longer (or has crashed) joins from the next round instead.
        private const float LongestWait = 30f;

        [SerializeField] private MatchDirector _director;
        [Tooltip("Inactive bodies for players on other machines, one per possible friend.")]
        [SerializeField] private HideSeekActor[] _remoteBodies = new HideSeekActor[0];

        private readonly HashSet<ulong> _inMatch = new HashSet<ulong>();
        private LobbyManager _lobby;
        private HostReplicator _host;
        private ClientReplicator _client;
        private bool _started;
        private float _waited;

        public SessionState State { get; private set; } = SessionState.Offline;
        public string JoinCode => _lobby != null ? _lobby.Lobby.JoinCode : string.Empty;
        public string Status { get; private set; } = string.Empty;
        public MatchDirector Director => _director;

        public event Action Changed;

        private void Awake()
        {
            var lobby = LobbyManager.Instance;
            if (lobby == null || lobby.State != LobbyManager.SessionState.Connected || lobby.Lobby.Phase != LobbyPhase.Match) return;
            _lobby = lobby;
            _lobby.Changed += OnLobbyChanged;
            State = SessionState.Loading;
            Status = "Loading...";
        }

        // After the director's Start, which sets everyone up with the rules from this PC's file.
        private void Start()
        {
            if (State != SessionState.Loading) return;
            NetworkManager net = _lobby.Net;
            if (!_lobby.IsHost)
            {
                _director.IsReplica = true;
                _client = new ClientReplicator(net, _director, _remoteBodies);
                _lobby.ReportLoaded();
                return;
            }
            _director.ApplySettings(_lobby.Lobby.Settings);
            _director.RenameLocalActor(_lobby.LocalPlayer.Name);
            _host = new HostReplicator(net, _director, _remoteBodies);
            _lobby.FriendLeft += OnFriendLeft;
            State = SessionState.Hosting;
        }

        private void OnDestroy()
        {
            LetGo();
            if (_lobby != null) _lobby.Changed -= OnLobbyChanged;
        }

        // ------------------------------------------------------------ commands

        public void Leave()
        {
            if (_lobby != null) _lobby.Leave();
        }

        /// <summary>Host only: everyone goes back to the lobby.</summary>
        public void ReturnToLobby()
        {
            if (_lobby != null) _lobby.ReturnToLobby();
        }

        // ------------------------------------------------------------ running

        private void Update()
        {
            switch (State)
            {
                case SessionState.Loading:
                    if (_client == null || !_client.Joined) break;
                    State = SessionState.Joined;
                    break;
                case SessionState.Hosting:
                    AddLoadedFriends();
                    if (!_started) StartWhenLoaded();
                    else SetStatus(MatchRunning ? string.Empty : "No match is running. Go back to the lobby to start one.");
                    _host.Tick(Time.unscaledDeltaTime);
                    break;
                case SessionState.Joined:
                    _client.Tick(Time.unscaledDeltaTime);
                    SetStatus(MatchRunning ? string.Empty : "Waiting for the host to start...");
                    break;
            }
        }

        // The host's match, also on a friend's copy.
        private bool MatchRunning => _director.Channel.View != null && _director.Channel.View.Phase != MatchPhase.Idle;

        private void AddLoadedFriends()
        {
            foreach (var player in _lobby.Lobby.Players)
                if (_lobby.HasLoaded(player.Id) && _inMatch.Add(player.Id))
                    _host.AddFriend(player.Id, player.Name);
        }

        private void StartWhenLoaded()
        {
            int all = _lobby.Lobby.Players.Count, here = _inMatch.Count + 1;
            _waited += Time.unscaledDeltaTime;
            if (here < all && _waited < LongestWait)
            {
                SetStatus($"Waiting for everyone to load ({here}/{all})...");
                return;
            }
            _started = true;
            _director.StartMatch();
        }

        private void OnFriendLeft(ulong clientId)
        {
            if (_inMatch.Remove(clientId)) _host?.RemoveFriend(clientId);
            Changed?.Invoke();
        }

        /// <summary>The session is closing, or the lobby is calling everyone back: stop using the connection at once.</summary>
        private void OnLobbyChanged()
        {
            if (State == SessionState.Leaving) return;
            if (_lobby.State == LobbyManager.SessionState.Connected && _lobby.Lobby.Phase == LobbyPhase.Match) return;
            LetGo();
            State = SessionState.Leaving;
            SetStatus(_lobby.State == LobbyManager.SessionState.Connected ? "Back to the lobby..." : "Leaving...");
        }

        private void LetGo()
        {
            if (_lobby != null) _lobby.FriendLeft -= OnFriendLeft;
            _host?.Dispose();
            _client?.Dispose();
            _host = null;
            _client = null;
        }

        private void SetStatus(string status)
        {
            if (Status == status) return;
            Status = status;
            Changed?.Invoke();
        }
    }
}
