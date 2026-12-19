using System.Collections.Generic;
using Game.HideSeek.Core;
using TMPro;
using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// Local player's role line, health and the score line. Updates only when something changes.
    /// </summary>
    public sealed class PlayerStatusView : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private SpectatorCameraController _spectator;
        [SerializeField] private TMP_Text _roleText;
        [SerializeField] private TMP_Text _healthText;
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private Color _seekerColor = new Color(1f, 0.35f, 0.3f);
        [SerializeField] private Color _hiderColor = new Color(0.45f, 0.65f, 1f);
        [SerializeField] private Color _neutralColor = Color.white;

        private HideSeekActor _local;

        private void OnEnable()
        {
            if (_channel != null)
            {
                _channel.PhaseChanged += OnPhaseChanged;
                _channel.SeekerAssigned += OnSeekerAssigned;
                _channel.HiderCaught += OnHiderCaught;
                _channel.RoundEnded += OnRoundEnded;
                _channel.MatchReset += Refresh;
                _channel.RouletteStarted += OnRouletteStarted;
            }
            if (_spectator != null) _spectator.TargetChanged += OnSpectatorTarget;
        }

        private void OnDisable()
        {
            if (_channel != null)
            {
                _channel.PhaseChanged -= OnPhaseChanged;
                _channel.SeekerAssigned -= OnSeekerAssigned;
                _channel.HiderCaught -= OnHiderCaught;
                _channel.RoundEnded -= OnRoundEnded;
                _channel.MatchReset -= Refresh;
                _channel.RouletteStarted -= OnRouletteStarted;
            }
            if (_spectator != null) _spectator.TargetChanged -= OnSpectatorTarget;
            if (_local != null) _local.Health.Changed -= OnHealthChanged;
        }

        private void Start()
        {
            var view = _channel != null ? _channel.View : null;
            if (view != null && HideSeekActor.TryGet(view.LocalActorId, out _local))
            {
                _local.Health.Changed += OnHealthChanged;
                OnHealthChanged(_local.Health.Current, _local.Health.Max);
            }
            Refresh();
        }

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current) => Refresh();
        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason) => Refresh();
        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first) => Refresh();
        private void OnRoundEnded(RoundResult result) => Refresh();
        private void OnRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration) => Refresh();
        private void OnSpectatorTarget(ActorId target) => Refresh();

        private void OnHealthChanged(float current, float max)
        {
            _healthText.SetText("HP {0:0} / {1:0}", current, max);
        }

        private void Refresh()
        {
            var view = _channel != null ? _channel.View : null;
            if (view == null) return;

            _scoreText.SetText("Round {0}   Seeker wins {1}   Hider wins {2}", view.Round, view.SeekerWins, view.HiderWins);

            if (!view.TryGetActor(view.LocalActorId, out var me))
            {
                SetRole("SPECTATING", _neutralColor);
                return;
            }

            if (me.Status == ActorStatus.Caught)
            {
                string target = _spectator != null && _spectator.Target.IsValid ? view.NameOf(_spectator.Target) : "nobody";
                SetRole($"CAUGHT - watching {target}  [1 / 2]", _neutralColor);
                return;
            }

            switch (me.Role)
            {
                case Role.Seeker:
                    SetRole(view.Phase == MatchPhase.Hiding ? "YOU ARE THE SEEKER - wait..." : "YOU ARE THE SEEKER - left click to catch", _seekerColor);
                    break;
                case Role.Hider:
                    SetRole("YOU ARE A HIDER - don't get caught", _hiderColor);
                    break;
                default:
                    SetRole(view.Phase == MatchPhase.Idle
                            ? view.IsHost ? "WARM-UP  -  F5 start match, F2 multiplayer" : "WARM-UP  -  waiting for the host to start"
                            : view.Phase == MatchPhase.Roulette ? "WAITING FOR ROULETTE" : "YOU JOIN IN THE NEXT ROUND", _neutralColor);
                    break;
            }
        }

        private void SetRole(string text, Color color)
        {
            _roleText.SetText(text);
            _roleText.color = color;
        }
    }
}
