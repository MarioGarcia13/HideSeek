using Game.HideSeek.Core;
using TMPro;
using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// Kill-feed style log (top right): seeker announcements, catches, round results and blocked damage.
    /// Strings are built only when an event happens, never per frame.
    /// </summary>
    public sealed class AnnouncementFeedView : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [Tooltip("Lines from top (newest) to bottom.")]
        [SerializeField] private TMP_Text[] _lines = new TMP_Text[0];
        [SerializeField] private float _lineLifetime = 8f;
        [SerializeField] private float _fadeSeconds = 1f;

        private float[] _postedAt;

        private void Awake()
        {
            _postedAt = new float[_lines.Length];
            for (int i = 0; i < _lines.Length; i++)
            {
                _postedAt[i] = -100f;
                _lines[i].SetText(string.Empty);
            }
        }

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.SeekerAssigned += OnSeekerAssigned;
            _channel.HiderCaught += OnHiderCaught;
            _channel.RoundEnded += OnRoundEnded;
            _channel.MatchReset += OnMatchReset;
            _channel.MatchStopped += OnMatchStopped;
            _channel.ActorRemoved += OnActorRemoved;
            _channel.ActorJoined += OnActorJoined;
            _channel.DamageResolved += OnDamageResolved;
        }

        private void OnDisable()
        {
            if (_channel == null) return;
            _channel.SeekerAssigned -= OnSeekerAssigned;
            _channel.HiderCaught -= OnHiderCaught;
            _channel.RoundEnded -= OnRoundEnded;
            _channel.MatchReset -= OnMatchReset;
            _channel.MatchStopped -= OnMatchStopped;
            _channel.ActorRemoved -= OnActorRemoved;
            _channel.ActorJoined -= OnActorJoined;
            _channel.DamageResolved -= OnDamageResolved;
        }

        private string Name(ActorId id) => _channel.View != null ? _channel.View.NameOf(id) : id.ToString();

        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason)
        {
            string why = reason == SeekerReason.FirstCaught ? " (caught first last round)"
                       : reason == SeekerReason.Forced ? " (set by admin)" : string.Empty;
            int round = _channel.View != null ? _channel.View.Round : 0;
            Post($"<color=#ff5a50>{Name(seeker)}</color> is the Seeker for round {round}{why}");
        }

        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            Post(first
                ? $"<color=#ff5a50>{Name(seeker)}</color> caught <color=#6fa8ff>{Name(hider)}</color> - first catch, Seeker next round"
                : $"<color=#ff5a50>{Name(seeker)}</color> caught <color=#6fa8ff>{Name(hider)}</color>");
        }

        private void OnRoundEnded(RoundResult result)
        {
            string winner = result.Winner == RoundWinner.Seeker ? "Seeker wins"
                          : result.Winner == RoundWinner.Hiders ? "Hiders win" : "Round cancelled";
            string next = result.FirstCaught.IsValid ? $"next Seeker: {Name(result.FirstCaught)}" : "next Seeker by roulette";
            Post($"Round {result.Round}: {winner} ({result.CaughtCount} caught, {result.SurvivorCount} survived) - {next}");
        }

        private void OnMatchReset() => Post("Match reset");
        private void OnMatchStopped(string reason) => Post("Match stopped: " + reason);
        private void OnActorRemoved(ActorId id) => Post($"{Name(id)} left the match");

        private void OnActorJoined(ActorId id) => Post($"{Name(id)} joined");

        private void OnDamageResolved(ActorId target, DamageInfo info, DamageDecision decision)
        {
            if (decision != DamageDecision.Ignore || info.Type == DamageType.Melee) return;
            Post($"<color=#999999>{info.Type} damage on {Name(target)} ignored</color>");
        }

        private void Post(string message)
        {
            if (_lines.Length == 0) return;
            for (int i = _lines.Length - 1; i > 0; i--)
            {
                _lines[i].SetText(_lines[i - 1].text);
                _postedAt[i] = _postedAt[i - 1];
            }
            _lines[0].SetText(message);
            _postedAt[0] = Time.unscaledTime;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _lines.Length; i++)
            {
                float age = now - _postedAt[i];
                float alpha = age < _lineLifetime ? 1f : Mathf.Clamp01(1f - (age - _lineLifetime) / _fadeSeconds);
                if (!Mathf.Approximately(_lines[i].alpha, alpha)) _lines[i].alpha = alpha;
            }
        }
    }
}
