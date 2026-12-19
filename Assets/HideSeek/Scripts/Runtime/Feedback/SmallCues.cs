using Game.HideSeek.Core;
using Game.Player;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Pillar D: the small moments. Fall damage (red flash, thud, dip by how hard), a swing that is not allowed yet
    /// (dull thud), use with nothing to use (soft tick), crouching (cloth) and hard landings (dip).
    /// Sits on the local player.
    /// </summary>
    public sealed class SmallCues : MonoBehaviour
    {
        [SerializeField] private FeedbackProfile _profile;
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private CameraFeedback _camera;
        [SerializeField] private MeleeAttack _melee;
        [SerializeField] private PlayerInteractor _interactor;
        [SerializeField] private SourceMotor _motor;

        private float _nextDenied;

        private void OnEnable()
        {
            _channel.DamageResolved += OnDamage;
            _melee.Declined += OnDeclined;
            _interactor.UsedNothing += OnUsedNothing;
            _motor.CrouchChanged += OnCrouch;
            _motor.Landed += OnLanded;
        }

        private void OnDisable()
        {
            _channel.DamageResolved -= OnDamage;
            _melee.Declined -= OnDeclined;
            _interactor.UsedNothing -= OnUsedNothing;
            _motor.CrouchChanged -= OnCrouch;
            _motor.Landed -= OnLanded;
        }

        private void OnDamage(ActorId target, DamageInfo info, DamageDecision decision)
        {
            var view = _channel.View;
            if (view == null || target != view.LocalActorId || decision != DamageDecision.ApplyToHealth
                || info.Type == DamageType.Melee || info.Amount <= 0f) return;

            float k = Mathf.Clamp01(info.Amount / _profile.HurtFull);
            Color flash = _profile.HurtFlash;
            flash.a *= Mathf.Lerp(0.45f, 1f, k);
            ScreenFeedback.Flash(flash, _profile.HurtFlashSeconds);
            _camera.Kick(new Vector3(_profile.HurtDip * Mathf.Lerp(0.4f, 1f, k), 0f, 0f));
            _camera.AddShake(0.35f * k, Vector2.zero);
            GameAudio.PlayOver(SoundId.Hurt, Mathf.Lerp(0.55f, 1f, k));
        }

        private void OnDeclined()
        {
            if (Time.unscaledTime < _nextDenied) return;   // mashing the button stays quiet
            _nextDenied = Time.unscaledTime + 0.15f;
            GameAudio.PlayOver(SoundId.Denied, 0.8f, 0.8f);
            _camera.AddShake(_profile.DeniedShake, Vector2.zero);
        }

        private void OnUsedNothing()
        {
            if (Time.unscaledTime < _nextDenied) return;
            _nextDenied = Time.unscaledTime + 0.15f;
            GameAudio.PlayOver(SoundId.Denied, 0.45f, 1.25f);
        }

        private void OnCrouch(bool crouched)
            => GameAudio.PlayAt(SoundId.Cloth, _motor.transform.position + Vector3.up * 0.8f, crouched ? 1f : 0.7f);

        private void OnLanded(float unitsPerSecond)
        {
            float dip = (unitsPerSecond - _profile.LandDipFrom) * _profile.LandDipPerSpeed;
            if (dip <= 0f) return;
            _camera.Kick(new Vector3(Mathf.Min(dip, _profile.LandDipMax), 0f, 0f));
        }
    }
}
