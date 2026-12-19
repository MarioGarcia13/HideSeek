using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// The Seeker and Hider standing in the main menu. The Seeker looks around and now and then swipes at nothing,
    /// with a bobbing question mark; the Hider ducks down every few seconds and peeks back up.
    /// </summary>
    public sealed class MenuCharacter : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlayRateId = Animator.StringToHash("PlayRate");
        private static readonly int CrouchId = Animator.StringToHash("Crouch");
        private static readonly int CatchId = Animator.StringToHash("Catch");

        public enum Kind { Seeker, Hider }

        [SerializeField] private Kind _kind;
        [SerializeField] private Animator _animator;
        [Tooltip("Optional: the question mark over the Seeker's head.")]
        [SerializeField] private RectTransform _question;
        [SerializeField] private float _lookAngle = 40f;
        [SerializeField] private float _actionEvery = 5f;

        private float _baseYaw, _nextAction, _crouch, _crouchUntil;
        private Vector2 _questionHome;

        private void Awake()
        {
            _baseYaw = transform.localEulerAngles.y;
            _nextAction = Time.time + _actionEvery * 0.6f;
            if (_question != null) _questionHome = _question.anchoredPosition;
            _animator.SetFloat(SpeedId, 0f);
            _animator.SetFloat(PlayRateId, 1f);
        }

        private void Update()
        {
            float t = Time.time;
            if (_kind == Kind.Seeker)
            {
                // Look one way, pause, look the other.
                float look = Mathf.Sin(t * 0.7f);
                look = Mathf.Sign(look) * Mathf.Pow(Mathf.Abs(look), 0.5f);
                transform.localRotation = Quaternion.Euler(0f, _baseYaw + look * _lookAngle, 0f);
                if (t >= _nextAction)
                {
                    _nextAction = t + _actionEvery + Random.value * 2f;
                    _animator.SetTrigger(CatchId);
                }
                if (_question != null)
                {
                    _question.anchoredPosition = _questionHome + new Vector2(0f, Mathf.Sin(t * 3f) * 10f);
                    _question.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f) * 12f);
                }
            }
            else
            {
                if (t >= _nextAction)
                {
                    _nextAction = t + _actionEvery + Random.value * 2f;
                    _crouchUntil = t + 1.6f;
                }
                _crouch = Mathf.MoveTowards(_crouch, t < _crouchUntil ? 1f : 0f, Time.deltaTime * 4f);
                _animator.SetFloat(CrouchId, _crouch);
                transform.localRotation = Quaternion.Euler(0f, _baseYaw + Mathf.Sin(t * 0.5f) * 8f, 0f);
            }
        }
    }
}
