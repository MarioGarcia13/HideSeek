using TMPro;
using UnityEngine;

namespace Game.HideSeek.UI
{
    /// <summary>"[E] Open door" under the crosshair while the player looks at something usable. Updates only on change.</summary>
    public sealed class InteractPromptView : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor _interactor;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private string _format = "<color=#ffd75a>[E]</color> {0}";

        private IInteractable _shown;

        private void OnEnable()
        {
            if (_interactor != null) _interactor.FocusChanged += Show;
            Show(_interactor != null ? _interactor.Focus : null);
        }

        private void OnDisable()
        {
            if (_interactor != null) _interactor.FocusChanged -= Show;
            Show(null);
        }

        private void Show(IInteractable focus)
        {
            if (_shown != null) _shown.StateChanged -= Refresh;
            _shown = focus;
            if (_shown != null) _shown.StateChanged += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            if (_label == null) return;
            bool visible = _shown != null;
            if (_label.enabled != visible) _label.enabled = visible;
            if (visible) _label.SetText(string.Format(_format, _shown.Prompt));
        }
    }
}
