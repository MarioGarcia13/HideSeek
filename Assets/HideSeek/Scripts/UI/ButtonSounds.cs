using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>Click and hover sounds for every button in the scene, so new buttons need no setup.</summary>
    public sealed class ButtonSounds : MonoBehaviour
    {
        private void Start()
        {
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include))
            {
                button.onClick.AddListener(Click);
                if (!button.TryGetComponent(out Hoverable _)) button.gameObject.AddComponent<Hoverable>();
            }
        }

        private static void Click() => GameAudio.Play(SoundId.Click);

        private sealed class Hoverable : MonoBehaviour, IPointerEnterHandler
        {
            public void OnPointerEnter(PointerEventData eventData)
            {
                if (GetComponent<Button>().interactable) GameAudio.Play(SoundId.Hover);
            }
        }
    }
}
