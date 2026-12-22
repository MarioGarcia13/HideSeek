using System;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Per-actor role state as applied in the scene (role, caught, controls enabled). The match director drives it;
    /// it forwards the physical effects to the actor's <see cref="IActorControl"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerRoleController : MonoBehaviour
    {
        private IActorControl _control;

        public Role Role { get; private set; } = Role.None;
        public bool IsCaught { get; private set; }
        public bool ControlEnabled { get; private set; } = true;
        public bool CanAttack => ControlEnabled && !IsCaught && Role == Role.Seeker;

        /// <summary>Fires after any change of role, caught state or control state.</summary>
        public event Action<PlayerRoleController> StateChanged;

        private void Awake()
        {
            _control = GetComponent<IActorControl>();
            if (_control == null)
                Debug.LogError($"{name} needs a component implementing {nameof(IActorControl)}.", this);
        }

        public void SetRole(Role role)
        {
            if (Role == role) return;
            Role = role;
            StateChanged?.Invoke(this);
        }

        public void SetCaught(bool caught)
        {
            if (IsCaught == caught) return;
            IsCaught = caught;
            _control?.SetCaught(caught);
            if (caught) ApplyControl(false);
            StateChanged?.Invoke(this);
        }

        public void SetControlEnabled(bool enabled)
        {
            enabled &= !IsCaught;
            if (ControlEnabled == enabled) return;
            ApplyControl(enabled);
            StateChanged?.Invoke(this);
        }

        public void TeleportTo(Vector3 position, float yawDegrees) => _control?.TeleportTo(position, yawDegrees);

        /// <summary>A shove from another Hider (velocity in metres per second).</summary>
        public void Push(Vector3 velocity) => _control?.Push(velocity);

        private void ApplyControl(bool enabled)
        {
            ControlEnabled = enabled;
            _control?.SetControlEnabled(enabled);
        }
    }
}
