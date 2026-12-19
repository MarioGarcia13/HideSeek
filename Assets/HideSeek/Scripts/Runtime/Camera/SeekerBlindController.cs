using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Blinds the local player while they are the Seeker in the hiding phase. Two layers so it cannot be bypassed:
    /// a full-screen black UI overlay (raycast-blocking), and the camera itself rendering nothing but black.
    /// Both are re-asserted every frame while blind.
    /// </summary>
    public sealed class SeekerBlindController : MonoBehaviour
    {
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private Camera _playerCamera;
        [Tooltip("Full-screen black overlay on its own canvas.")]
        [SerializeField] private CanvasGroup _overlay;

        private int _savedCullingMask;
        private CameraClearFlags _savedClearFlags;
        private Color _savedBackground;

        public bool IsBlind { get; private set; }

        private void Awake() => SetOverlay(false);

        private void OnEnable()
        {
            if (_channel == null) return;
            _channel.PhaseChanged += OnPhaseChanged;
            _channel.SeekerAssigned += OnSeekerAssigned;
            _channel.MatchReset += Refresh;
            _channel.MatchStopped += OnMatchStopped;
        }

        private void OnDisable()
        {
            if (_channel != null)
            {
                _channel.PhaseChanged -= OnPhaseChanged;
                _channel.SeekerAssigned -= OnSeekerAssigned;
                _channel.MatchReset -= Refresh;
                _channel.MatchStopped -= OnMatchStopped;
            }
            SetBlind(false);
        }

        private void Start() => Refresh();

        private void OnPhaseChanged(MatchPhase previous, MatchPhase current) => Refresh();
        private void OnSeekerAssigned(ActorId seeker, SeekerReason reason) => Refresh();
        private void OnMatchStopped(string reason) => Refresh();

        private void Refresh()
        {
            var view = _channel != null ? _channel.View : null;
            bool blind = view != null
                         && view.Phase == MatchPhase.Hiding
                         && view.LocalActorId.IsValid
                         && view.Seeker == view.LocalActorId;
            SetBlind(blind);
        }

        private void LateUpdate()
        {
            if (!IsBlind) return;
            SetOverlay(true);
            if (_playerCamera != null)
            {
                _playerCamera.cullingMask = 0;
                _playerCamera.clearFlags = CameraClearFlags.SolidColor;
                _playerCamera.backgroundColor = Color.black;
            }
        }

        private void SetBlind(bool blind)
        {
            if (IsBlind == blind) return;
            IsBlind = blind;
            SetOverlay(blind);

            if (_playerCamera == null) return;
            if (blind)
            {
                _savedCullingMask = _playerCamera.cullingMask;
                _savedClearFlags = _playerCamera.clearFlags;
                _savedBackground = _playerCamera.backgroundColor;
                _playerCamera.cullingMask = 0;
                _playerCamera.clearFlags = CameraClearFlags.SolidColor;
                _playerCamera.backgroundColor = Color.black;
            }
            else
            {
                _playerCamera.cullingMask = _savedCullingMask;
                _playerCamera.clearFlags = _savedClearFlags;
                _playerCamera.backgroundColor = _savedBackground;
            }
        }

        private void SetOverlay(bool visible)
        {
            if (_overlay == null) return;
            _overlay.alpha = visible ? 1f : 0f;
            _overlay.blocksRaycasts = visible;
            if (_overlay.gameObject.activeSelf != visible) _overlay.gameObject.SetActive(visible);
        }
    }
}
