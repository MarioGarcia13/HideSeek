using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Body of a player on another machine. That machine does the freezing and walking; this one hides the body when
    /// caught and passes teleports on.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RemotePose))]
    public sealed class RemoteActorControl : MonoBehaviour, IActorControl
    {
        [SerializeField] private Collider[] _colliders = new Collider[0];
        [SerializeField] private Renderer[] _renderers = new Renderer[0];

        /// <summary>(feet position, yaw) The host moved this player; their machine must be told.</summary>
        public event Action<Vector3, float> Teleported;
        /// <summary>(velocity, metres per second) The host shoved this player; their machine must be told.</summary>
        public event Action<Vector3> Pushed;

        public void Push(Vector3 velocity) => Pushed?.Invoke(velocity);

        public void SetControlEnabled(bool enabled) { }

        public void SetCaught(bool caught)
        {
            for (int i = 0; i < _colliders.Length; i++) _colliders[i].enabled = !caught;
            CancelInvoke(nameof(HideBody));
            if (!caught || FeedbackEffects.CaughtHideDelay <= 0f) ShowBody(!caught);
            else Invoke(nameof(HideBody), FeedbackEffects.CaughtHideDelay);
        }

        public void TeleportTo(Vector3 feetPosition, float yawDegrees)
        {
            GetComponent<RemotePose>().Snap(feetPosition, yawDegrees);
            Teleported?.Invoke(feetPosition, yawDegrees);
        }

        // A caught player stays visible for a moment so everyone sees the catch flash.
        private void HideBody() => ShowBody(false);

        private void ShowBody(bool visible)
        {
            for (int i = 0; i < _renderers.Length; i++) _renderers[i].enabled = visible;
        }
    }
}
