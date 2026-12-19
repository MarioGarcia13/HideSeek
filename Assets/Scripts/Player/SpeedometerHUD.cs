using UnityEngine;

namespace Game.Player
{
    /// <summary>Debug speedometer: horizontal speed in units/s, white on the ground, yellow in the air.</summary>
    public class SpeedometerHUD : MonoBehaviour
    {
        private static readonly Color AirColor = new Color(1f, 0.85f, 0.3f);

        [SerializeField] private SourceMotor _motor;
        [SerializeField, Range(10, 60)] private int _fontSize = 28;
        [Tooltip("Vertical position as a fraction of screen height.")]
        [SerializeField, Range(0f, 1f)] private float _screenY = 0.62f;

        private GUIStyle _style;
        private int _shownSpeed = -1;
        private string _speedText = string.Empty;

        private void Awake()
        {
            if (_motor == null) _motor = GetComponent<SourceMotor>();
        }

        private void Update()
        {
            if (_motor == null) return;
            int speed = Mathf.RoundToInt(_motor.HorizontalSpeed);
            if (speed != _shownSpeed)
            {
                _shownSpeed = speed;
                _speedText = speed.ToString();     // only allocates when the number changes
            }
        }

        private void OnGUI()
        {
            if (_motor == null) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = _fontSize,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            _style.normal.textColor = _motor.IsGrounded ? Color.white : AirColor;
            GUI.Label(new Rect(0f, Screen.height * _screenY, Screen.width, 40f), _speedText, _style);
        }
    }
}
