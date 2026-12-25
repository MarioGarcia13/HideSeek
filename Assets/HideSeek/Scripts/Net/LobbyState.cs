using System;
using System.Collections.Generic;
using Game.HideSeek.Core;

namespace Game.HideSeek.Net
{
    public enum LobbyPhase : byte { Waiting, Countdown, Match }

    public sealed class LobbyPlayer
    {
        public ulong Id;
        public string Name;
        public bool Ready;
    }

    /// <summary>
    /// The lobby and its rules: who is in it, who is ready, the map, the settings and the countdown. Only the host's copy
    /// decides anything; friends hold a copy the host sends them. No networking or Unity in here.
    /// </summary>
    public sealed class LobbyState
    {
        public const float CountdownSeconds = 5f;

        private readonly List<LobbyPlayer> _players = new List<LobbyPlayer>();

        public IReadOnlyList<LobbyPlayer> Players => _players;
        public LobbyPhase Phase { get; private set; }
        public float CountdownLeft { get; private set; }
        /// <summary>Counts matches started from this lobby, so a message about an earlier one can be told apart.</summary>
        public ushort MatchNumber { get; private set; }
        /// <summary>Scene name of the chosen map; empty until the host picks one.</summary>
        public string Map { get; private set; } = string.Empty;
        public MatchSettingsData Settings { get; private set; } = new MatchSettingsData();
        /// <summary>Empty for a lobby on the local network, which is joined by IP address.</summary>
        public string JoinCode { get; private set; } = string.Empty;

        public bool HasMap => Map.Length > 0;
        /// <summary>A match needs two; bots count.</summary>
        public bool EnoughPlayers => _players.Count > 1 || Settings.Bots;

        public bool EveryoneReady
        {
            get
            {
                foreach (var player in _players) if (!player.Ready) return false;
                return _players.Count > 0;
            }
        }

        public LobbyState() { }

        public LobbyState(MatchSettingsData settings, string joinCode)
        {
            Settings = settings;
            JoinCode = joinCode ?? string.Empty;
        }

        public LobbyPlayer Find(ulong id)
        {
            foreach (var player in _players) if (player.Id == id) return player;
            return null;
        }

        // ------------------------------------------------------------ host

        /// <summary>A newcomer is not ready, so they also stop a countdown.</summary>
        public void Add(ulong id, string name)
        {
            string unique = name;
            for (int n = 2; _players.Exists(p => string.Equals(p.Name, unique, StringComparison.OrdinalIgnoreCase)); n++)
                unique = $"{name} ({n})";
            _players.Add(new LobbyPlayer { Id = id, Name = unique });
            Refresh();
        }

        public void Remove(ulong id)
        {
            _players.RemoveAll(p => p.Id == id);
            Refresh();
        }

        public void SetReady(ulong id, bool ready)
        {
            var player = Find(id);
            if (player == null || Phase == LobbyPhase.Match) return;
            player.Ready = ready;
            Refresh();
        }

        /// <summary>The map and settings are fixed once the countdown runs: everyone said ready to what they saw.</summary>
        public bool SetMap(string scene)
        {
            if (Phase != LobbyPhase.Waiting || string.IsNullOrEmpty(scene)) return false;
            Map = scene;
            Refresh();
            return true;
        }

        public bool SetSettings(MatchSettingsData settings)
        {
            if (Phase != LobbyPhase.Waiting) return false;
            Settings = settings.Clone();
            Refresh();
            return true;
        }

        /// <summary>True in the moment the countdown ends and the match begins.</summary>
        public bool Tick(float deltaTime)
        {
            TickDisplay(deltaTime);
            if (Phase != LobbyPhase.Countdown || CountdownLeft > 0f) return false;
            Phase = LobbyPhase.Match;
            MatchNumber++;
            if (MatchNumber == 0) MatchNumber = 1;      // 0 means "no match"
            return true;
        }

        public void ReturnToLobby()
        {
            Phase = LobbyPhase.Waiting;
            CountdownLeft = 0f;
            foreach (var player in _players) player.Ready = false;
        }

        private void Refresh()
        {
            if (Phase == LobbyPhase.Match) return;
            bool start = EveryoneReady && HasMap && EnoughPlayers;
            if (start == (Phase == LobbyPhase.Countdown)) return;
            Phase = start ? LobbyPhase.Countdown : LobbyPhase.Waiting;
            CountdownLeft = start ? CountdownSeconds : 0f;
        }

        // ------------------------------------------------------------ friends

        /// <summary>Friends count along between messages; only the host's countdown starts the match.</summary>
        public void TickDisplay(float deltaTime)
        {
            if (Phase == LobbyPhase.Countdown) CountdownLeft = Math.Max(0f, CountdownLeft - deltaTime);
        }

        internal void Replace(LobbyPhase phase, float countdownLeft, ushort matchNumber, string map, string joinCode,
            MatchSettingsData settings, List<LobbyPlayer> players)
        {
            Phase = phase;
            CountdownLeft = countdownLeft;
            MatchNumber = matchNumber;
            Map = map;
            JoinCode = joinCode;
            Settings = settings;
            _players.Clear();
            _players.AddRange(players);
        }
    }
}
