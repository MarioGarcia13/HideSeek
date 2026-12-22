using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// The bhop stamina bar under the crosshair. Shows while the bar is not full, and fades away a moment after it
    /// fills. Turns red while the empty bar holds the player to walking speed.
    /// </summary>
    public sealed class StaminaBarView : MonoBehaviour
    {
        [SerializeField] private SourceMotor _motor;
        [SerializeField] private CanvasGroup _group;
        [Tooltip("Stretched from the left by the stamina left.")]
        [SerializeField] private RectTransform _fill;
        [SerializeField] private Image _fillImage;
        [SerializeField] private Color _fullColour = new Color(1f, 0.85f, 0.4f);
        [SerializeField] private Color _lowColour = new Color(1f, 0.5f, 0.15f);
        [SerializeField] private Color _exhaustedColour = new Color(0.9f, 0.2f, 0.15f);
        [Tooltip("Below this share the bar turns orange.")]
        [SerializeField, Range(0f, 1f)] private float _lowShare = 0.3f;
        [SerializeField, Range(0f, 5f)] private float _hideAfterFullSeconds = 1.2f;
        [SerializeField, Range(0.5f, 20f)] private float _fadeSpeed = 5f;

        private float _fullTimer;
        private float _shown = -1f;

        private void Update()
        {
            bool active = _motor != null && _motor.isActiveAndEnabled && _motor.Settings != null && _motor.Settings.StaminaEnabled;
            float stamina = active ? _motor.Stamina : 1f;
            bool exhausted = active && _motor.IsExhausted;

            if (stamina < 0.999f || exhausted) _fullTimer = _hideAfterFullSeconds;
            else _fullTimer -= Time.unscaledDeltaTime;
            float targetAlpha = active && _fullTimer > 0f ? 1f : 0f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, targetAlpha, _fadeSpeed * Time.unscaledDeltaTime);

            if (Mathf.Abs(stamina - _shown) > 0.001f)
            {
                _shown = stamina;
                _fill.anchorMax = new Vector2(stamina, 1f);
            }
            _fillImage.color = exhausted ? _exhaustedColour : stamina < _lowShare ? _lowColour : _fullColour;
        }
    }
}
