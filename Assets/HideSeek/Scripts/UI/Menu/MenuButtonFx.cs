using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>Cartoon button feel: grows and tilts on hover, squashes when pressed, springs back. Purely visual.</summary>
    public sealed class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float _hoverScale = 1.07f;
        [SerializeField] private float _hoverTilt = -2.5f;
        [SerializeField] private float _pressScale = 0.93f;
        [SerializeField] private float _stiffness = 380f;
        [SerializeField] private float _damping = 18f;

        private RectTransform _rect;
        private Selectable _selectable;
        private float _baseTilt, _scale = 1f, _scaleVelocity, _tilt, _tiltVelocity;
        private bool _hover, _down;

        /// <summary>Stays raised, for the menu entry whose screen is open.</summary>
        public bool Selected { get; set; }

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _selectable = GetComponent<Selectable>();
            _baseTilt = _rect.localEulerAngles.z;
            if (_baseTilt > 180f) _baseTilt -= 360f;
            _tilt = _baseTilt;
        }

        private void OnDisable()
        {
            _hover = _down = false;
            _scale = 1f;
            _scaleVelocity = _tiltVelocity = 0f;
            _tilt = _baseTilt;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hover = _selectable == null || _selectable.interactable;
            if (_hover) _scaleVelocity += 2.5f;     // a little pop
        }

        public void OnPointerExit(PointerEventData eventData) => _hover = _down = false;
        public void OnPointerDown(PointerEventData eventData) => _down = _hover;
        public void OnPointerUp(PointerEventData eventData) => _down = false;

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool raised = _hover || Selected;
            float wantScale = _down ? _pressScale : raised ? _hoverScale : 1f;
            float wantTilt = _baseTilt + (raised ? _hoverTilt : 0f);
            Spring(ref _scale, ref _scaleVelocity, wantScale, dt);
            Spring(ref _tilt, ref _tiltVelocity, wantTilt, dt);
            Apply();
        }

        private void Spring(ref float value, ref float velocity, float target, float dt)
        {
            velocity += ((target - value) * _stiffness - velocity * _damping) * dt;
            value += velocity * dt;
        }

        private void Apply()
        {
            if (_rect == null) return;
            _rect.localScale = new Vector3(_scale, _scale, 1f);
            _rect.localRotation = Quaternion.Euler(0f, 0f, _tilt);
        }
    }
}
