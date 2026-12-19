using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Pillar A (and D1): how close the Seeker feels, for a hider during the seek. Honest senses only: the Seeker counts
    /// when you could see them (in front of you with nothing in the way) or hear them running, never through a radar.
    /// Flat distance and height difference are weighed apart, so a Seeker one floor down feels far less close than one
    /// across the room. Checked a few times a second; the result drives a heartbeat, a pulsing vignette, a slight
    /// widening of the view and a gentle muffle. When the danger passes after a close call, a breath and the screen clears.
    /// Sits on the local player.
    /// </summary>
    public sealed class ThreatSense : MonoBehaviour
    {
        private const float RunningSpeed = 4f;      // same as the footsteps' running speed
        private const float OpenCutoff = 22000f;

        [SerializeField] private FeedbackProfile _profile;
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private HideSeekActor _actor;
        [SerializeField] private CameraFeedback _camera;
        [Tooltip("What blocks sight and dampens sound: walls, secret walls, closed doors.")]
        [SerializeField] private LayerMask _blockers = 1 | (1 << 9) | (1 << 10);

        private Transform _view;
        private ActorId _seekerId;
        private HideSeekActor _seeker;
        private CharacterModel _seekerModel;
        private float _target, _threat, _peak, _calmTime, _nextSense, _nextBeat;
        private bool _active;

        /// <summary>0..1 how close the Seeker feels right now.</summary>
        public float Threat => _threat;

        private void Awake() => _view = _camera.transform;

        private void OnDisable()
        {
            _threat = _target = _peak = 0f;
            Output(0f);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now >= _nextSense)
            {
                _nextSense = now + _profile.SenseInterval;
                _target = Sense();
            }

            float rate = _target > _threat ? _profile.ThreatRise : _active ? _profile.ThreatFall : 3f;
            _threat = Mathf.MoveTowards(_threat, _target, rate * Time.unscaledDeltaTime);
            Output(_threat);
            Heartbeat(now);
            Escape();
        }

        private float Sense()
        {
            var view = _channel.View;
            _active = view != null && view.Phase == MatchPhase.Seeking && view.LocalActorId == _actor.Id
                      && _actor.RoleController.Role == Role.Hider && !_actor.RoleController.IsCaught;
            if (!_active || !FindSeeker(view.Seeker)) return 0f;

            Vector3 eye = _view.position;
            Vector3 head = _seeker.ViewPoint.position;
            Vector3 chest = FeedbackEffects.Chest(_seeker);
            Vector3 to = head - eye;
            float flat = new Vector2(to.x, to.z).magnitude;
            float closeness = _profile.ByDistance.Evaluate(flat) * _profile.ByHeight.Evaluate(Mathf.Abs(to.y));
            if (closeness <= 0f) return 0f;

            bool clear = !Physics.Linecast(eye, head, _blockers, QueryTriggerInteraction.Ignore)
                         || !Physics.Linecast(eye, chest, _blockers, QueryTriggerInteraction.Ignore);
            float distance = to.magnitude;
            bool inView = distance < _profile.AlwaysNoticed || Vector3.Angle(_view.forward, to) < _profile.SightAngle;
            float seen = clear && inView ? closeness : 0f;

            float heard = 0f;
            if (_seekerModel != null && _seekerModel.Speed > RunningSpeed && !_seekerModel.IsAirborne && distance < _profile.HearingRange)
                heard = closeness * _profile.HeardWeight * (clear ? 1f : _profile.ThroughWalls);

            return Mathf.Max(seen, heard);
        }

        private bool FindSeeker(ActorId id)
        {
            if (id != _seekerId || _seeker == null)
            {
                _seekerId = id;
                _seekerModel = null;
                if (!HideSeekActor.TryGet(id, out _seeker)) return false;
                _seekerModel = _seeker.GetComponentInChildren<CharacterModel>(true);   // only when the Seeker changes
            }
            return _seeker != null && _seeker != _actor;
        }

        private void Output(float threat)
        {
            ScreenFeedback.Tension = threat * _profile.TensionVignette;
            if (_camera != null) _camera.SetFovCreep(threat * _profile.TensionFovCreep);
            GameAudio.SetTensionCutoff(threat <= 0.01f ? OpenCutoff : Mathf.Lerp(OpenCutoff, _profile.TensionCutoff, threat));
        }

        private void Heartbeat(float now)
        {
            float from = _profile.HeartbeatFrom;
            if (_threat < from)
            {
                _nextBeat = now;
                return;
            }
            if (now < _nextBeat) return;
            float k = Mathf.InverseLerp(from, 1f, _threat);
            _nextBeat = now + 60f / Mathf.Lerp(_profile.HeartbeatSlowBpm, _profile.HeartbeatFastBpm, k);
            GameAudio.PlayOver(SoundId.Heartbeat, _profile.HeartbeatVolume * Mathf.Lerp(0.35f, 1f, k));
            ScreenFeedback.HeartPulse = Mathf.Lerp(0.4f, 1f, k);
            _camera.Kick(new Vector3(_profile.HeartbeatSway * k, 0f, 0f));
        }

        private void Escape()
        {
            _peak = Mathf.Max(_peak, _threat);
            if (!_active)
            {
                _peak = 0f;
                return;
            }
            if (_peak < _profile.EscapeAfterThreat || _threat > _profile.EscapeBelow)
            {
                _calmTime = 0f;
                return;
            }
            _calmTime += Time.unscaledDeltaTime;
            if (_calmTime < _profile.EscapeHoldSeconds) return;
            _peak = 0f;
            _calmTime = 0f;
            GameAudio.PlayOver(SoundId.Breath);
            ScreenFeedback.Escape();
        }
    }
}
