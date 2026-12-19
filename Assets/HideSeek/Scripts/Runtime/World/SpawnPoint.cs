using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Where an actor of the given role is placed at the start of each round (feet position, facing).</summary>
    public sealed class SpawnPoint : MonoBehaviour
    {
        [SerializeField] private Role _role = Role.Hider;

        public Role Role => _role;

        private void OnDrawGizmos()
        {
            Gizmos.color = _role == Role.Seeker ? Color.red : Color.cyan;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.4f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.9f + transform.forward);
        }
    }
}
