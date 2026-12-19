using System;
using System.Collections.Generic;
using Game.HideSeek.Core;
using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// When the local player is caught, swaps to an orbit camera that follows the remaining active players.
    /// Mouse orbits, Attack / Next (2) / Previous (1) switch target. Purely presentational: never touches round state.
    /// </summary>
    public sealed class SpectatorCameraController : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private Camera _spectatorCamera;
        [SerializeField] private Camera _playerCamera;
        [Tooltip("Raw input for orbiting and switching (the gameplay input gate is blocked while caught).")]
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private float _distance = 4f;
        [SerializeField] private float _degreesPerCount = 0.08f;
        [SerializeField] private LayerMask _cameraCollision = 1;
        [Tooltip("Optional. Delay before spectating starts, and the glide to a new target.")]
        [SerializeField] private FeedbackProfile _profile;

        private float _startAt = -1f;
        private ActorId _startTarget;
        private float _glide = 1f;
        private Vector3 _glideFromPosition;
        private Quaternion _glideFromRotation;

        private readonly List<ActorId> _candidates = new List<ActorId>();
        private float _yaw;
        private float _pitch = 15f;

        public bool IsSpectating { get; private set; }
        public ActorId Target { get; private set; }

        /// <summary>Fires when spectating starts/stops or the target changes. ActorId.None when not spectating.</summary>
        public event Action<ActorId> TargetChanged;

        private void Awake()
        {
            if (_spectatorCamera != null) _spectatorCamera.enabled = false;
        }

        private void OnEnable()
        {
            if (_channel != null)
            {
                _channel.HiderCaught += OnHiderCaught;
                _channel.SeekerAssigned += OnSeekerAssigned;
                _channel.RouletteStarted += OnRouletteStarted;
                _channel.MatchReset += StopSpectating;
                _channel.MatchStopped += OnMatchStopped;
                _channel.ActorRemoved += OnActorRemoved;
            }
            if (_input != null)
            {
                _input.ClickPressed += Next;
                _input.NextPressed += Next;
                _input.PreviousPressed += Previous;
            }
        }

        private void OnDisable()
        {
            if (_channel != null)
            {
                _channel.HiderCaught -= OnHiderCaught;
                _channel.SeekerAssigned -= OnSeekerAssigned;
                _channel.RouletteStarted -= OnRouletteStarted;
                _channel.MatchReset -= StopSpectating;
                _channel.MatchStopped -= OnMatchStopped;
                _channel.ActorRemoved -= OnActorRemoved;
            }
            if (_input != null)
            {
                _input.ClickPressed -= Next;
                _input.NextPressed -= Next;
                _input.PreviousPressed -= Previous;
            }
        }

        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            var view = _channel.View;
            if (view == null) return;
            if (hider == view.LocalActorId)
            {
                // Stay in your own eyes for a moment, so the catch lands before the view leaves.
                float delay = _profile != null ? _profile.SpectateDelay : 0f;
                if (delay <= 0f) StartSpectating(seeker);
                else
                {
                    _startAt = Time.unscaledTime + delay;
                    _startTarget = seeker;
                }
            }
            else if (IsSpectating && hider == Target) Next();
        }

        private void OnActorRemoved(ActorId id)
        {
            if (IsSpectating && id == Target) Next();
        }

        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason) => StopSpectating();
        private void OnRouletteStarted(ActorId chosen, IReadOnlyList<ActorId> candidates, float duration) => StopSpectating();
        private void OnMatchStopped(string reason) => StopSpectating();

        private void StartSpectating(ActorId firstTarget)
        {
            _startAt = -1f;
            IsSpectating = true;
            if (_playerCamera != null && _spectatorCamera != null) BeginGlide(_playerCamera.transform);
            if (_playerCamera != null) _playerCamera.enabled = false;
            if (_spectatorCamera != null) _spectatorCamera.enabled = true;
            if (_playerCamera != null) _yaw = _playerCamera.transform.eulerAngles.y;
            SetTarget(IsValidTarget(firstTarget) ? firstTarget : ActorId.None);
            if (!Target.IsValid) Next();
        }

        private void StopSpectating()
        {
            _startAt = -1f;
            if (!IsSpectating) return;
            IsSpectating = false;
            if (_spectatorCamera != null) _spectatorCamera.enabled = false;
            if (_playerCamera != null) _playerCamera.enabled = true;
            SetTarget(ActorId.None);
        }

        public void Next() => Cycle(+1);
        public void Previous() => Cycle(-1);

        private void Cycle(int direction)
        {
            if (!IsSpectating) return;
            var view = _channel.View;
            if (view == null) return;

            _candidates.Clear();
            for (int i = 0; i < view.Actors.Count; i++)
                if (IsValidTarget(view.Actors[i].Id)) _candidates.Add(view.Actors[i].Id);

            if (_candidates.Count == 0)
            {
                SetTarget(ActorId.None);
                return;
            }

            int index = _candidates.IndexOf(Target);
            index = index < 0 ? 0 : (index + direction + _candidates.Count) % _candidates.Count;
            SetTarget(_candidates[index]);
        }

        private bool IsValidTarget(ActorId id)
        {
            var view = _channel.View;
            return view != null && id.IsValid && id != view.LocalActorId
                   && view.TryGetActor(id, out var entry)
                   && entry.Status == ActorStatus.Active && entry.Role != Role.None
                   && HideSeekActor.TryGet(id, out _);
        }

        private void SetTarget(ActorId id)
        {
            if (Target == id) return;
            if (Target.IsValid && id.IsValid && _spectatorCamera != null) BeginGlide(_spectatorCamera.transform);
            Target = id;
            TargetChanged?.Invoke(id);
        }

        private void BeginGlide(Transform from)
        {
            if (_profile == null || _profile.SpectateGlide <= 0f) return;
            _glideFromPosition = from.position;
            _glideFromRotation = from.rotation;
            _glide = 0f;
        }

        private void LateUpdate()
        {
            if (_startAt > 0f && Time.unscaledTime >= _startAt) StartSpectating(_startTarget);
            if (!IsSpectating || _spectatorCamera == null) return;

            if (_input != null)
            {
                Vector2 delta = _input.ReadLookDelta();
                _yaw += delta.x * _degreesPerCount;
                _pitch = Mathf.Clamp(_pitch - delta.y * _degreesPerCount, -30f, 70f);
            }

            if (!HideSeekActor.TryGet(Target, out var actor))
            {
                if (Target.IsValid) Next();
                return;
            }

            Vector3 pivot = actor.ViewPoint.position;
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 back = rotation * Vector3.back;
            float distance = _distance;
            if (Physics.SphereCast(pivot, 0.2f, back, out var hit, _distance, _cameraCollision, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0.3f, hit.distance - 0.1f);

            Transform cam = _spectatorCamera.transform;
            Vector3 position = pivot + back * distance;
            if (_glide < 1f)
            {
                _glide = Mathf.Min(1f, _glide + Time.unscaledDeltaTime / _profile.SpectateGlide);
                float k = _glide * _glide * (3f - 2f * _glide);
                position = Vector3.Lerp(_glideFromPosition, position, k);
                rotation = Quaternion.Slerp(_glideFromRotation, rotation, k);
            }
            cam.SetPositionAndRotation(position, rotation);
        }
    }
}
