using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Pillar B: landing a catch, felt the instant the swing connects (the host confirms about one round trip later).
    /// The view and hands hold for a few hundredths of a second (local only; the match never slows), the view lunges
    /// toward the target, sparks burst from the contact point, the target flashes and a tick shows by the crosshair.
    /// Sits on the local player.
    /// </summary>
    public sealed class CatchFeedback : MonoBehaviour
    {
        [SerializeField] private FeedbackProfile _profile;
        [SerializeField] private MeleeAttack _melee;
        [SerializeField] private CameraFeedback _camera;
        [SerializeField] private FirstPersonView _hands;

        private Transform _view;

        private void Awake() => _view = _camera.transform;

        private void OnEnable() => _melee.Hit += OnHit;
        private void OnDisable() => _melee.Hit -= OnHit;

        private void OnHit(HideSeekActor target)
        {
            Vector3 chest = FeedbackEffects.Chest(target);
            Vector3 local = _view.InverseTransformDirection(chest - _view.position);
            float side = Mathf.Clamp(local.x * 2f, -1f, 1f);

            _camera.Hold(_profile.CatchHold);
            if (_hands != null) _hands.Freeze(_profile.CatchHold);
            float kick = _profile.CatchKick;
            _camera.Kick(new Vector3(kick * 0.6f, side * kick * 0.5f, -side * kick * 0.4f));
            _camera.AddShake(_profile.CatchShake, Vector2.zero);
            _camera.PopFov(-_profile.CatchFovPop, _profile.CatchFovSeconds);

            GameAudio.PlayOver(SoundId.CatchHit);
            FeedbackEffects.Burst(chest, _view.position);
            FeedbackEffects.FlashActor(target);
            ScreenFeedback.ConfirmHit();
        }
    }
}
