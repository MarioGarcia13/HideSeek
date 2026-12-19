using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Pillar C: being caught. The view is shoved away from the Seeker, the world goes quiet and muffled under the
    /// sting, the screen edges flash red and the spectator camera eases in after a moment (see SpectatorCameraController).
    /// Sits on the local player.
    /// </summary>
    public sealed class CaughtFeedback : MonoBehaviour
    {
        [SerializeField] private FeedbackProfile _profile;
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private CameraFeedback _camera;

        private Transform _view;

        private void Awake() => _view = _camera.transform;

        private void OnEnable() => _channel.HiderCaught += OnHiderCaught;
        private void OnDisable() => _channel.HiderCaught -= OnHiderCaught;

        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            var view = _channel.View;
            if (view == null || hider != view.LocalActorId) return;

            // Which side the Seeker is on: -1 left, +1 right. The head snaps the other way.
            float side = 0f;
            if (HideSeekActor.TryGet(seeker, out var s))
            {
                Vector3 local = _view.InverseTransformDirection(s.ViewPoint.position - _view.position);
                side = Mathf.Abs(local.x) < 0.05f ? 0f : Mathf.Sign(local.x);
            }
            float kick = _profile.CaughtKick;
            _camera.Kick(new Vector3(-kick * 0.35f, -side * kick, side * kick * 0.6f));
            _camera.AddShake(_profile.CaughtShake, new Vector2(-side * 2f, -0.5f));

            ScreenFeedback.Flash(_profile.CaughtFlash, _profile.CaughtFlashSeconds);
            ScreenFeedback.SlamVignette(_profile.CaughtVignette);
            GameAudio.Duck(_profile.CaughtDuckVolume, _profile.CaughtDuckCutoff, _profile.CaughtDuckSeconds);
            GameAudio.PlayOver(SoundId.Caught);
            GameAudio.PlayOver(SoundId.Hurt, 0.7f, 0.85f);
        }
    }
}
