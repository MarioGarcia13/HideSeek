using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Owns the online session from the main menu, through the lobby, into the match and back. The host keeps the
    /// <see cref="LobbyState"/>, sends every change to all friends and takes their requests. When the countdown ends each
    /// copy loads the chosen map by itself; <see cref="NetSession"/> in that map then runs the match over this connection.
    /// Lives in the main menu scene and survives scene loads.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LobbyManager : MonoBehaviour
    {
        public enum SessionState { Offline, Connecting, Connected, Leaving }

        public const ushort DefaultPort = 7777;
        public const int MaxPlayers = NetProtocol.MaxPlayers;

        private const int MaxFriends = NetProtocol.MaxPlayers - 1;
        // Relay cuts off anyone beyond its slots before the host can answer. These let the host tell a friend that the
        // game is full or needs an update, even when every seat is taken.
        private const int SlotsForRefusals = 4;

        private readonly Dictionary<ulong, string> _approvedNames = new Dictionary<ulong, string>();
        private readonly HashSet<ulong> _loaded = new HashSet<ulong>();
        private readonly List<LobbyPlayer> _received = new List<LobbyPlayer>();
        private NetworkManager _net;
        private string _leaveReason;
        private int _attempt;                           // tells a cancelled web request from the current one
        private ushort _scene;                          // match number of the map that is loaded (or loading); 0 = the menu
        private AsyncOperation _loading;

        public static LobbyManager Instance { get; private set; }

        public SessionState State { get; private set; } = SessionState.Offline;
        public bool IsHost { get; private set; }
        /// <summary>What to tell the player: progress, or why they are no longer in a lobby.</summary>
        public string Status { get; private set; } = string.Empty;
        public LobbyState Lobby { get; private set; } = new LobbyState();
        public LobbyPlayer LocalPlayer => _net != null ? Lobby.Find(_net.LocalClientId) : null;

        /// <summary>Anything above changed.</summary>
        public event Action Changed;

        // ------------------------------------------------------------ for the match (NetSession)

        internal NetworkManager Net => _net;
        internal event Action<ulong> FriendLeft;
        internal bool HasLoaded(ulong id) => _loaded.Contains(id);

        /// <summary>A friend's copy has the map open and is listening.</summary>
        internal void ReportLoaded()
        {
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe(_scene);
            _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Loaded, NetworkManager.ServerClientId, writer, NetProtocol.Reliable);
        }

        // ------------------------------------------------------------ lifecycle

        private void Awake()
        {
            // Coming back to the menu loads this scene's copy again; the first one keeps the session.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            switch (State)
            {
                case SessionState.Leaving:
                    if (_net == null || !_net.ShutdownInProgress) FinishLeaving();
                    return;
                case SessionState.Connecting:
                    return;
                case SessionState.Connected when IsHost:
                    if (Lobby.Tick(Time.unscaledDeltaTime))
                    {
                        _loaded.Clear();
                        Sync();
                    }
                    break;
                case SessionState.Connected:
                    Lobby.TickDisplay(Time.unscaledDeltaTime);
                    break;
            }
            FollowScene();
        }

        /// <summary>
        /// Opens the map while a match runs and the menu otherwise. In the background, so the connection stays alive on a
        /// slow PC; if the host changes its mind meanwhile, the next load follows.
        /// </summary>
        private void FollowScene()
        {
            if (_loading != null && !_loading.isDone) return;
            _loading = null;
            ushort wanted = Lobby.Phase == LobbyPhase.Match ? Lobby.MatchNumber : (ushort)0;
            if (wanted == _scene) return;
            string scene = wanted != 0 ? Lobby.Map : GameLaunch.MenuScene;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Leave("This copy doesn't have the map the host picked. Get the latest version.");
                return;
            }
            _scene = wanted;
            _loading = SceneManager.LoadSceneAsync(scene);
        }

        // ------------------------------------------------------------ host or join

        public async void HostOnline(string playerName)
        {
            if (!Begin("Getting an invite code...")) return;
            int attempt = _attempt;
            try
            {
                var (server, code) = await RelayLink.Host(MaxFriends + SlotsForRefusals);
                if (!IsCurrent(attempt)) return;
                CreateNetworkManager(playerName).SetRelayServerData(server);
                StartHosting(playerName, code);
            }
            catch (Exception e) { if (IsCurrent(attempt)) Fail(RelayLink.Explain(e)); }
        }

        public async void JoinOnline(string joinCode, string playerName)
        {
            joinCode = (joinCode ?? string.Empty).Trim().ToUpperInvariant();
            if (joinCode.Length == 0)
            {
                SetStatus("Type the invite code first.");
                return;
            }
            if (!Begin("Joining " + joinCode + "...")) return;
            int attempt = _attempt;
            try
            {
                var server = await RelayLink.Join(joinCode);
                if (!IsCurrent(attempt)) return;
                CreateNetworkManager(playerName).SetRelayServerData(server);
                StartJoining();
            }
            catch (Exception e) { if (IsCurrent(attempt)) Fail(RelayLink.Explain(e)); }
        }

        public void HostDirect(string playerName, ushort port = DefaultPort)
        {
            if (!Begin("Starting...")) return;
            CreateNetworkManager(playerName).SetConnectionData("127.0.0.1", port, "0.0.0.0");
            StartHosting(playerName, null);
        }

        public void JoinDirect(string address, string playerName, ushort port = DefaultPort)
        {
            address = (address ?? string.Empty).Trim();
            if (!System.Net.IPAddress.TryParse(address, out _))
            {
                SetStatus("Type the host's IP address, like 192.168.1.20.");
                return;
            }
            if (!Begin("Connecting to " + address + "...")) return;
            CreateNetworkManager(playerName).SetConnectionData(address, port);
            StartJoining();
        }

        private bool Begin(string status)
        {
            if (State != SessionState.Offline) return false;
            _attempt++;
            State = SessionState.Connecting;
            SetStatus(status);
            return true;
        }

        /// <summary>False if the player cancelled, or stopped Play, while a web request was running.</summary>
        private bool IsCurrent(int attempt) => this != null && State == SessionState.Connecting && _attempt == attempt;

        private UnityTransport CreateNetworkManager(string playerName)
        {
            var go = new GameObject("NetworkManager");
            go.SetActive(false);                        // configure before its Awake runs
            var transport = go.AddComponent<UnityTransport>();
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 12;
            transport.DisconnectTimeoutMS = 20000;      // a slow PC may freeze for a while when a map opens
            _net = go.AddComponent<NetworkManager>();
            _net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ConnectionData = NetProtocol.PackJoin(playerName, Application.version),
            };
            _net.RunInBackground = true;
            go.SetActive(true);
            return transport;
        }

        private void StartHosting(string playerName, string joinCode)
        {
            _approvedNames.Clear();
            _net.ConnectionApprovalCallback = Approve;
            _net.OnClientConnectedCallback += OnFriendConnected;
            _net.OnClientDisconnectCallback += OnFriendDisconnected;
            _net.OnTransportFailure += OnTransportFailure;
            if (!_net.StartHost())
            {
                Fail("Could not start hosting. Is another copy already hosting on this PC?");
                return;
            }
            _net.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.Ready, OnReady);
            _net.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.Loaded, OnLoaded);
            IsHost = true;
            Lobby = new LobbyState(MatchSettingsData.From(HideSeekConfigLoader.Load(out _, new List<string>())), joinCode);
            Lobby.Add(NetworkManager.ServerClientId, NetProtocol.CleanName(playerName, "Host"));
            State = SessionState.Connected;
            SetStatus(string.Empty);
        }

        private void StartJoining()
        {
            _net.OnClientDisconnectCallback += OnLostHost;
            _net.OnTransportFailure += OnTransportFailure;
            if (!_net.StartClient())
            {
                Fail("Could not start connecting.");
                return;
            }
            _net.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.Lobby, OnLobby);
        }

        // ------------------------------------------------------------ lobby buttons

        public void ToggleReady()
        {
            var me = LocalPlayer;
            if (State != SessionState.Connected || me == null) return;
            if (IsHost)
            {
                Lobby.SetReady(me.Id, !me.Ready);
                Sync();
                return;
            }
            using var writer = NetProtocol.Writer(16);
            writer.WriteValueSafe(!me.Ready);
            _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Ready, NetworkManager.ServerClientId, writer, NetProtocol.Reliable);
        }

        /// <summary>Host only: the scene name of a map in the catalog.</summary>
        public void PickMap(string scene)
        {
            if (State == SessionState.Connected && IsHost && Lobby.SetMap(scene)) Sync();
        }

        /// <summary>Host only.</summary>
        public void ChangeSettings(MatchSettingsData settings)
        {
            if (State == SessionState.Connected && IsHost && Lobby.SetSettings(settings)) Sync();
        }

        /// <summary>Host only: ends the match and brings everyone back to the lobby, with the same code.</summary>
        public void ReturnToLobby()
        {
            if (State != SessionState.Connected || !IsHost || Lobby.Phase != LobbyPhase.Match) return;
            Lobby.ReturnToLobby();
            Sync();
        }

        public void Leave() => Leave(string.Empty);

        /// <summary>Forgets why the last lobby ended, once the player has moved on.</summary>
        public void ClearStatus()
        {
            if (State == SessionState.Offline) Status = string.Empty;
        }

        // ------------------------------------------------------------ host side

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Approved = false;
            string versionProblem = NetProtocol.VersionProblem(request.Payload, Application.version);
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
            }
            else if (versionProblem != null)
            {
                response.Reason = versionProblem;
            }
            else if (!NetProtocol.TryUnpackJoin(request.Payload, out string playerName))
            {
                response.Reason = "The host could not read the join request. Please try again.";
            }
            else if (_approvedNames.Count >= MaxFriends)      // approved, not connected: two may ask in one frame
            {
                response.Reason = "The game is full.";
            }
            else
            {
                _approvedNames[request.ClientNetworkId] = playerName;
                response.Approved = true;
            }
        }

        private void OnFriendConnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId || State != SessionState.Connected) return;
            Lobby.Add(clientId, _approvedNames.TryGetValue(clientId, out string playerName) ? playerName : "Friend");
            Sync();
        }

        private void OnFriendDisconnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId || State != SessionState.Connected) return;
            // Quitting the game: Netcode reports everyone as leaving after it has stopped sending. Nobody is left to tell.
            if (_net.ShutdownInProgress || _net.CustomMessagingManager == null) return;
            _approvedNames.Remove(clientId);
            _loaded.Remove(clientId);
            Lobby.Remove(clientId);
            FriendLeft?.Invoke(clientId);
            Sync();
        }

        private void OnReady(ulong clientId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out bool ready);
            if (State != SessionState.Connected) return;
            Lobby.SetReady(clientId, ready);
            Sync();
        }

        private void OnLoaded(ulong clientId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out ushort match);
            if (Lobby.Phase != LobbyPhase.Match || match != Lobby.MatchNumber || Lobby.Find(clientId) == null) return;
            _loaded.Add(clientId);
        }

        /// <summary>Sends the whole lobby to every friend (it is small) and tells this copy's screens.</summary>
        private void Sync()
        {
            using (var writer = NetProtocol.Writer())
            {
                NetProtocol.WriteLobby(writer, Lobby);
                foreach (var player in Lobby.Players)
                    if (player.Id != NetworkManager.ServerClientId)
                        _net.CustomMessagingManager.SendNamedMessage(NetProtocol.Lobby, player.Id, writer, NetProtocol.Reliable);
            }
            Changed?.Invoke();
        }

        // ------------------------------------------------------------ friend side

        private void OnLobby(ulong sender, FastBufferReader reader)
        {
            if (State != SessionState.Connecting && State != SessionState.Connected) return;
            NetProtocol.ReadLobby(reader, Lobby, _received);
            State = SessionState.Connected;
            SetStatus(string.Empty);
        }

        private void OnLostHost(ulong clientId)
        {
            string reason = _net != null ? NetProtocol.CorrectOldRefusal(_net.DisconnectReason, Application.version) : null;
            // Without an answer from the host, Netcode fills in its own words.
            bool shutDown = reason != null && reason.StartsWith("Disconnected due to host");
            if (string.IsNullOrEmpty(reason) || shutDown || reason.StartsWith("[Disconnect Event]"))
            {
                bool closed = shutDown || (_net != null
                    && _net.NetworkConfig.NetworkTransport.DisconnectEvent == NetworkTransport.DisconnectEvents.ClosedByRemote);
                reason = State == SessionState.Connected ? closed ? "The host closed the lobby." : "Lost the connection to the host."
                    : closed ? "The host closed the connection. Check that you both have the latest version, then try again."
                    : "Could not reach the host.";
            }
            Leave(reason);
        }

        // ------------------------------------------------------------ leaving

        private void OnTransportFailure() => Leave("The connection failed. Please try again.");

        private void Fail(string reason)
        {
            Debug.LogWarning("[HideSeek] Multiplayer: " + reason);
            Leave(reason);
        }

        /// <summary>Safe to call from network callbacks: the teardown itself happens in Update.</summary>
        private void Leave(string reason)
        {
            if (State == SessionState.Offline || State == SessionState.Leaving) return;
            _leaveReason = reason;
            State = SessionState.Leaving;
            SetStatus("Leaving...");                    // the match lets go of the connection before it closes
            if (_net != null) _net.Shutdown();
        }

        private void FinishLeaving()
        {
            if (_net != null) Destroy(_net.gameObject);
            _net = null;
            IsHost = false;
            _approvedNames.Clear();
            _loaded.Clear();
            Lobby = new LobbyState();                   // no match: the menu opens again if a map was open
            State = SessionState.Offline;
            SetStatus(_leaveReason);
        }

        private void SetStatus(string status)
        {
            Status = status;
            Changed?.Invoke();
        }
    }
}
