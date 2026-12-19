using System;
using System.Collections.Generic;

namespace Game.HideSeek.Core
{
    /// <summary>One participant's match-level state. Owned and mutated only by the match rules.</summary>
    public sealed class ActorEntry
    {
        public ActorId Id { get; }
        public string DisplayName { get; private set; }
        public Role Role { get; internal set; }
        public ActorStatus Status { get; internal set; }
        public int TotalCatches { get; internal set; }
        public int RoundsSurvived { get; internal set; }

        public bool IsActiveHider => Role == Role.Hider && Status == ActorStatus.Active;

        public ActorEntry(ActorId id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public void Rename(string displayName)
        {
            if (!string.IsNullOrEmpty(displayName)) DisplayName = displayName;
        }

        /// <summary>Client side of a networked match: copies what the host decided. The rules never call this.</summary>
        public void ApplyReplicated(Role role, ActorStatus status)
        {
            Role = role;
            Status = status;
        }
    }

    /// <summary>Everyone currently in the match, in join order (deterministic iteration).</summary>
    public sealed class ActorRoster
    {
        private readonly List<ActorEntry> _actors = new List<ActorEntry>();
        private readonly Dictionary<int, string> _leftNames = new Dictionary<int, string>();

        public event Action<ActorEntry> Added;
        public event Action<ActorEntry> Removed;

        public IReadOnlyList<ActorEntry> Actors => _actors;
        public int Count => _actors.Count;

        public ActorEntry Add(ActorId id, string displayName)
        {
            if (!id.IsValid) throw new ArgumentException("ActorId 0 is reserved for 'nobody'.", nameof(id));
            if (Contains(id)) throw new InvalidOperationException($"Actor {id} is already in the roster.");

            var entry = new ActorEntry(id, string.IsNullOrEmpty(displayName) ? $"Player {id}" : displayName);
            _actors.Add(entry);
            Added?.Invoke(entry);
            return entry;
        }

        public bool Remove(ActorId id)
        {
            for (int i = 0; i < _actors.Count; i++)
            {
                if (_actors[i].Id != id) continue;
                var entry = _actors[i];
                _actors.RemoveAt(i);
                _leftNames[id.Value] = entry.DisplayName;
                Removed?.Invoke(entry);
                return true;
            }
            return false;
        }

        public bool Contains(ActorId id) => TryGet(id, out _);

        public bool TryGet(ActorId id, out ActorEntry entry)
        {
            for (int i = 0; i < _actors.Count; i++)
            {
                if (_actors[i].Id == id)
                {
                    entry = _actors[i];
                    return true;
                }
            }
            entry = null;
            return false;
        }

        /// <summary>Also answers for players who already left, so "X left the match" can name them.</summary>
        public string NameOf(ActorId id)
        {
            if (TryGet(id, out var entry)) return entry.DisplayName;
            return _leftNames.TryGetValue(id.Value, out string name) ? name : "Nobody";
        }

        public int CountActiveHiders()
        {
            int count = 0;
            for (int i = 0; i < _actors.Count; i++)
                if (_actors[i].IsActiveHider) count++;
            return count;
        }

        public int CountRole(Role role)
        {
            int count = 0;
            for (int i = 0; i < _actors.Count; i++)
                if (_actors[i].Role == role) count++;
            return count;
        }
    }
}
