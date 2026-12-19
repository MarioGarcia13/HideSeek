using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>A slider that sets one of the <see cref="SoundSettings"/> volumes, or the screen shake, and shows it in percent.</summary>
    [RequireComponent(typeof(Slider))]
    public sealed class VolumeSlider : MonoBehaviour, IPointerUpHandler
    {
        public enum Channel { Main, Music, Shake }

        [SerializeField] private Channel _channel;
        [SerializeField] private TMP_Text _percent;

        private Slider _slider;

        private void Awake()
        {
            _slider = GetComponent<Slider>();
            _slider.onValueChanged.AddListener(OnMoved);
        }

        private void OnEnable()
        {
            _slider.SetValueWithoutNotify(_channel == Channel.Main ? SoundSettings.Main
                : _channel == Channel.Music ? SoundSettings.Music : ViewSettings.Shake);
            ShowPercent();
        }

        private void OnMoved(float value)
        {
            if (_channel == Channel.Main) SoundSettings.Main = value;
            else if (_channel == Channel.Music) SoundSettings.Music = value;
            else ViewSettings.Shake = value;
            ShowPercent();
        }

        /// <summary>Letting go of the main slider clicks, so the new volume can be heard. The background is always audible.</summary>
        public void OnPointerUp(PointerEventData eventData)
        {
            PlayerPrefs.Save();
            if (_channel == Channel.Main) GameAudio.Play(SoundId.Click);
            else if (_channel == Channel.Shake) ViewSettings.Preview();
        }

        private void ShowPercent() => _percent.SetText("{0}%", Mathf.RoundToInt(_slider.value * 100f));
    }
}
