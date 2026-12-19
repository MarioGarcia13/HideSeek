using System.Collections.Generic;
using System.Text;
using Game.HideSeek.Core;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.HideSeek.DebugTools
{
    /// <summary>
    /// Admin/debug panel. Hotkeys work whether or not the panel is open:
    /// F1 panel, F5 StartMatch, F6 ResetMatch, F7 SkipHideTimer, F8 SetSeeker (next player), F9 RemoveActor (id field or last bot).
    /// Opening the panel frees the cursor so its buttons can be clicked.
    /// </summary>
    public sealed class DebugCommandPanel : MonoBehaviour
    {
        [Tooltip("Component implementing IMatchCommands (the MatchDirector).")]
        [SerializeField] private MonoBehaviour _commandTarget;
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private TMP_InputField _actorIdInput;
        [SerializeField] private TMP_Text _resultText;
        [SerializeField] private TMP_Text _actorsText;
        [SerializeField] private TMP_Text _hotkeyHint;
        [SerializeField] private CursorLockController _cursorLock;

        private readonly StringBuilder _builder = new StringBuilder(512);
        private IMatchCommands _commands;

        private void Awake()
        {
            _commands = _commandTarget as IMatchCommands;
            if (_commands == null) Debug.LogError($"{name}: command target must implement {nameof(IMatchCommands)}.", this);
            _panelRoot.SetActive(false);
            if (_hotkeyHint != null) _hotkeyHint.SetText("F1 debug  F2 multiplayer  F5 start  F6 reset  F7 skip hide  F8 set seeker  F9 remove");
        }

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.PhaseChanged += OnPhaseChanged;
            _channel.HiderCaught += OnHiderCaught;
            _channel.ActorRemoved += OnActorChanged;
            _channel.MatchReset += RefreshActors;
        }

        private void OnDisable()
        {
            if (_channel == null) return;
            _channel.PhaseChanged -= OnPhaseChanged;
            _channel.HiderCaught -= OnHiderCaught;
            _channel.ActorRemoved -= OnActorChanged;
            _channel.MatchReset -= RefreshActors;
        }

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current) => RefreshActors();
        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first) => RefreshActors();
        private void OnActorChanged(ActorId id) => RefreshActors();

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.f1Key.wasPressedThisFrame) TogglePanel();
            if (keyboard.f5Key.wasPressedThisFrame) StartMatch();
            if (keyboard.f6Key.wasPressedThisFrame) ResetMatch();
            if (keyboard.f7Key.wasPressedThisFrame) SkipHideTimer();
            if (keyboard.f8Key.wasPressedThisFrame) SetSeekerNext();
            if (keyboard.f9Key.wasPressedThisFrame) RemoveActor();
        }

        // ---------------------------------------------------------------- button handlers (wired in the scene)

        public void StartMatch() => Show(_commands?.StartMatch());
        public void ResetMatch() => Show(_commands?.ResetMatch());
        public void SkipHideTimer() => Show(_commands?.SkipHideTimer());

        /// <summary>Uses the id typed in the panel; with an empty field, picks the next player after the current Seeker.</summary>
        public void SetSeeker()
        {
            if (TryReadId(out int id)) Show(_commands?.SetSeeker(id));
            else SetSeekerNext();
        }

        public void RemoveActor()
        {
            if (TryReadId(out int id))
            {
                Show(_commands?.RemoveActor(id));
                return;
            }

            // No id typed: remove the last bot still in the match (a real friend only goes by typed id).
            var view = _channel != null ? _channel.View : null;
            if (view == null) return;
            for (int i = view.Actors.Count - 1; i >= 0; i--)
            {
                if (view.Actors[i].Id == view.LocalActorId) continue;
                if (HideSeekActor.TryGet(view.Actors[i].Id, out var actor) && actor.IsHuman) continue;
                Show(_commands?.RemoveActor(view.Actors[i].Id.Value));
                return;
            }
            Show("No bots left to remove. Type a player's id to remove them.");
        }

        public void TogglePanel()
        {
            bool open = !_panelRoot.activeSelf;
            _panelRoot.SetActive(open);
            if (_cursorLock != null)
            {
                _cursorLock.enabled = !open;           // stop clicks on the panel from re-locking the cursor
                if (open) _cursorLock.Unlock();
                else _cursorLock.Lock();
            }
            if (open) RefreshActors();
        }

        private void SetSeekerNext()
        {
            var view = _channel != null ? _channel.View : null;
            if (view == null || view.Actors.Count == 0) return;
            int index = 0;
            for (int i = 0; i < view.Actors.Count; i++)
                if (view.Actors[i].Id == view.Seeker) index = (i + 1) % view.Actors.Count;
            Show(_commands?.SetSeeker(view.Actors[index].Id.Value));
        }

        private bool TryReadId(out int id)
        {
            id = 0;
            return _actorIdInput != null && int.TryParse(_actorIdInput.text, out id);
        }

        private void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Debug.Log("[HideSeek debug] " + message);
            if (_resultText != null) _resultText.SetText(message);
            RefreshActors();
        }

        private void RefreshActors()
        {
            var view = _channel != null ? _channel.View : null;
            if (_actorsText == null || view == null || !_panelRoot.activeSelf) return;

            _builder.Clear();
            _builder.Append("Phase: ").Append(view.Phase).Append("   Round ").Append(view.Round).Append('\n');
            IReadOnlyList<ActorEntry> actors = view.Actors;
            for (int i = 0; i < actors.Count; i++)
            {
                var a = actors[i];
                _builder.Append('[').Append(a.Id.Value).Append("] ").Append(a.DisplayName)
                        .Append("  ").Append(a.Role).Append(a.Status == ActorStatus.Caught ? " (caught)" : string.Empty)
                        .Append(a.Id == view.LocalActorId ? "  <- you" : string.Empty).Append('\n');
            }
            _actorsText.SetText(_builder);
        }
    }
}
