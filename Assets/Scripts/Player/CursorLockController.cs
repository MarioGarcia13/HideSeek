using UnityEngine;

namespace Game.Player
{
    /// <summary>Locks the cursor for gameplay. Cancel (Escape) releases it, a click locks it again.</summary>
    public class CursorLockController : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader _input;
        [SerializeField] private bool _lockOnStart = true;

        private void Awake()
        {
            if (_input == null) _input = GetComponent<PlayerInputReader>();
        }

        private void OnEnable()
        {
            if (_input == null) return;
            _input.CancelPressed += Unlock;
            _input.ClickPressed += Lock;
        }

        private void OnDisable()
        {
            if (_input == null) return;
            _input.CancelPressed -= Unlock;
            _input.ClickPressed -= Lock;
        }

        private void Start()
        {
            if (_lockOnStart) Lock();
        }

        public void Lock()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void Unlock()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
