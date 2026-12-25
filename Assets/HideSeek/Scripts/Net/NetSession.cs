using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.HideSeek.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.HideSeek.Net
{
    /// <summary>
    /// Starts, joins and leaves online games. Two ways to connect: online through Unity Relay (the host gets a join
    /// code, no router setup), or directly by IP address (same network, or a forwarded UDP port).
    /// Leaving reloads the scene, which returns it to a clean offline state.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class NetSession : MonoBehaviour
    {
        public enum SessionState { Offline, Connecting, Hosting, Joined, Leaving }

        public const ushort DefaultPort = 7777;

        private const int MaxFriends = NetProtocol.MaxPlayers - 1;
        // Relay cuts off anyone beyond its slots before the host can answer. These let the host tell a friend that the
        // game is full or needs an update, even when every seat is taken.
        private const int SlotsForRefusals = 4;

        [SerializeField] private MatchDirector _director;
        [Tooltip("Inactive bodies for players on other machines, one per possible friend.")]
        [SerializeField] private HideSeekActor[] _remoteBodies = new HideSeekActor[0];

        // Survives the scene reload after leaving, so the menu can say why.
        private static string s_notice;

        private readonly Dictionary<ulong, string> _approvedNames = new Dictionary<ulong, string>();
        private NetworkManager _net;
        private HostReplicator _host;
        private ClientReplicator _client;
        private string _leaveReason;
        private bool _reloadAfterLeaving;
        private string _redirectMap;
        private GameLaunch.Mode _joinMode;
        private string _joinTarget, _joinName;

        public SessionState State { get; private set; } = SessionState.Offline;
        /// <summary>Set while hosting online.</summary>
        public string JoinCode { get; private set; }
        public string Status { get; private set; } = string.Empty;
        public MatchDirector Director => _director;

        public event Action Changed;

        private void Awake()
        {
            if (string.IsNullOrEmpty(s_notice)) return;
            Status = s_notice;
            s_notice = null;
        }

        private void OnDestroy()
        {
            _host?.Dispose();
            _client?.Dispose();
            _host = null;
            _client = null;
            State = SessionState.Offline;
            if (_net == null) return;
            _net.Shutdown();
            Destroy(_net.gameObject);
        }

        // ------------------------------------------------------------ commands

        public async void HostOnline(string playerName)
        {
            if (!Begin("Getting a join code...")) return;
            try
            {
                await SignIn();
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxFriends + SlotsForRefusals);
                string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if (!StillConnecting()) return;
                CreateNetworkManager(playerName).SetRelayServerData(allocation.ToRelayServerData("dtls"));
                JoinCode = code;
                StartHosting(playerName, "Copy the code and send it to your friend. Start when everyone is here.");
            }
            catch (Exception e) { Fail(Explain(e)); }
        }

        public async void JoinOnline(string joinCode, string playerName)
        {
            joinCode = (joinCode ?? string.Empty).Trim().ToUpperInvariant();
            if (joinCode.Length == 0)
            {
                SetStatus("Type the host's join code first.");
                return;
            }
            if (!Begin("Joining " + joinCode + "...")) return;
            try
            {
                await SignIn();
                JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
                if (!StillConnecting()) return;
                CreateNetworkManager(playerName).SetRelayServerData(allocation.ToRelayServerData("dtls"));
                RememberJoin(GameLaunch.Mode.JoinOnline, joinCode, playerName);
                StartJoining();
            }
            catch (Exception e) { Fail(Explain(e)); }
        }

        public void HostDirect(string playerName, ushort port = DefaultPort)
        {
            if (!Begin("Starting...")) return;
            CreateNetworkManager(playerName).SetConnectionData("127.0.0.1", port, "0.0.0.0");
            StartHosting(playerName, $"Friends on your network join this lobby with this PC's IP address (UDP port {port}). Start when everyone is here.");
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
            RememberJoin(GameLaunch.Mode.JoinDirect, address, playerName);
            StartJoining();
        }

        public void Leave() => Leave("You left the game.");

        // ------------------------------------------------------------ connecting

        private bool Begin(string status)
        {
            if (State != SessionState.Offline) return false;
            if (_director.Phase != MatchPhase.Idle) _director.ResetMatch();
            State = SessionState.Connecting;
            SetStatus(status);
            return true;
        }

        /// <summary>False if the player cancelled, or stopped Play, while a web request was running.</summary>
        private bool StillConnecting() => this != null && State == SessionState.Connecting;

        private static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                // Two copies on one PC need separate identities: start the second with  -profile two
                string profile = CommandLineValue("-profile");
                if (profile != null) options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private UnityTransport CreateNetworkManager(string playerName)
        {
            var go = new GameObject("NetworkManager");
            go.SetActive(false);                        // configure before its Awake runs
            var transport = go.AddComponent<UnityTransport>();
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 12;
            transport.DisconnectTimeoutMS = 10000;
            _net = go.AddComponent<NetworkManager>();
            _net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ConnectionData = NetProtocol.PackJoin(playerName, gameObject.scene.name, Application.version),
            };
            _net.RunInBackground = true;
            go.SetActive(true);
            return transport;
        }

        private void StartHosting(string playerName, string status)
        {
            _net.ConnectionApprovalCallback = Approve;
            _net.OnClientConnectedCallback += OnHostClientConnected;
            _net.OnClientDisconnectCallback += OnHostClientDisconnected;
            _net.OnTransportFailure += OnTransportFailure;
            if (!_net.StartHost())
            {
                Fail("Could not start hosting. Is another copy already hosting on this PC?");
                return;
            }
            _director.RenameLocalActor(playerName);
            _host = new HostReplicator(_net, _director, _remoteBodies);
            State = SessionState.Hosting;
            SetStatus(status);
        }

        private void StartJoining()
        {
            _net.OnClientDisconnectCallback += OnJoinedClientDisconnected;
            _net.OnTransportFailure += OnTransportFailure;
            if (!_net.StartClient())
            {
                Fail("Could not start connecting.");
                return;
            }
            _director.IsReplica = true;
            _client = new ClientReplicator(_net, _director, _remoteBodies);
        }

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
                response.Reason = versionProblem;       // first of all: another version may not even have the same maps
            }
            else if (!NetProtocol.TryUnpackJoin(request.Payload, out string playerName, out string map))
            {
                response.Reason = "The host could not read the join request. Please try again.";
            }
            else if (map != gameObject.scene.name)
            {
                response.Reason = NetProtocol.WrongMapPrefix + gameObject.scene.name;   // the friend switches maps and tries again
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

        private void OnHostClientConnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId || _host == null) return;
            if (!_approvedNames.TryGetValue(clientId, out string playerName)) playerName = "Friend";
            _host.AddFriend(clientId, playerName);
            Changed?.Invoke();
        }

        private void OnHostClientDisconnected(ulong clientId)
        {
            if (State != SessionState.Hosting) return;
            _approvedNames.Remove(clientId);
            _host?.RemoveFriend(clientId);
            Changed?.Invoke();
        }

        private void RememberJoin(GameLaunch.Mode mode, string target, string playerName)
        {
            _joinMode = mode;
            _joinTarget = target;
            _joinName = playerName;
        }

        private void OnJoinedClientDisconnected(ulong clientId)
        {
            string reason = _net != null ? NetProtocol.CorrectOldRefusal(_net.DisconnectReason, Application.version) : null;
            if (reason != null && reason.StartsWith(NetProtocol.WrongMapPrefix))
            {
                string map = reason.Substring(NetProtocol.WrongMapPrefix.Length);
                if (Application.CanStreamedLevelBeLoaded(map) && map != gameObject.scene.name)
                {
                    _redirectMap = map;
                    Leave("The host is on another map. Switching...");
                    return;
                }
                reason = "The host is playing a map this copy doesn't have. Get the host's latest build.";
            }
            // Without an answer from the host, Netcode fills in a technical description.
            if (string.IsNullOrEmpty(reason) || reason.StartsWith("[Disconnect Event]"))
            {
                bool closed = _net != null
                    && _net.NetworkConfig.NetworkTransport.DisconnectEvent == NetworkTransport.DisconnectEvents.ClosedByRemote;
                reason = State == SessionState.Joined ? "Lost the connection to the host."
                    : closed ? "The host closed the connection. Check that you both have the latest version, then try again."
                    : "Could not reach the host.";
            }
            Leave(reason);
        }

        private void OnTransportFailure() => Leave("The connection failed. Please try again.");

        // ------------------------------------------------------------ running and leaving

        private void Update()
        {
            switch (State)
            {
                case SessionState.Connecting:
                    if (_client == null || !_client.Joined) break;
                    State = SessionState.Joined;
                    SetStatus("In the lobby. Waiting for the host to start...");
                    break;
                case SessionState.Hosting:
                    _host.Tick(Time.unscaledDeltaTime);
                    break;
                case SessionState.Joined:
                    _client.Tick(Time.unscaledDeltaTime);
                    break;
                case SessionState.Leaving:
                    if (_net == null || !_net.ShutdownInProgress) FinishLeaving();
                    break;
            }
        }

        private void Fail(string reason)
        {
            if (this == null) return;
            Debug.LogWarning("[HideSeek] Multiplayer: " + reason);
            Leave(reason);
        }

        /// <summary>Safe to call from network callbacks: the teardown itself happens in Update.</summary>
        private void Leave(string reason)
        {
            if (State == SessionState.Offline || State == SessionState.Leaving) return;
            _reloadAfterLeaving = State == SessionState.Hosting || (_client != null && _client.Joined);
            _leaveReason = reason;
            State = SessionState.Leaving;
            _host?.Dispose();
            _client?.Dispose();
            _host = null;
            _client = null;
            if (_net != null) _net.Shutdown();
            SetStatus("Leaving...");
        }

        private void FinishLeaving()
        {
            if (_net != null) Destroy(_net.gameObject);
            _net = null;
            JoinCode = null;
            State = SessionState.Offline;
            _director.IsReplica = false;
            if (_redirectMap != null)
            {
                GameLaunch.Start(_joinMode, _redirectMap, _joinName, _joinTarget);
                return;
            }
            if (_reloadAfterLeaving)
            {
                s_notice = _leaveReason;
                SceneManager.LoadScene(gameObject.scene.name);
                return;
            }
            SetStatus(_leaveReason);
        }

        private void SetStatus(string status)
        {
            Status = status;
            Changed?.Invoke();
        }

        private static string Explain(Exception e)
        {
            Debug.LogException(e);
            if (e is RelayServiceException relay)
            {
                switch (relay.Reason)
                {
                    case RelayExceptionReason.JoinCodeNotFound:
                    case RelayExceptionReason.InvalidRequest:
                        return "No game found with that code. Check it, and that the host is still hosting.";
                    case RelayExceptionReason.NetworkError:
                        return "Could not reach Unity's online service. Check the internet connection.";
                }
            }
            return "Online service error: " + e.Message;
        }

        private static string CommandLineValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
