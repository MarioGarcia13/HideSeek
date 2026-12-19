using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// A wall that looks solid but players walk straight through. Its collider stays (so it still blocks bot sight,
    /// melee and the use-key ray), and the layer pair is told not to collide with the listed actor layers.
    /// It sits on its own layer, which the navmesh ignores, so bots can path through it too.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SecretWall : MonoBehaviour
    {
        [Tooltip("Layers that pass through (the Player layer: humans and bots).")]
        [SerializeField] private LayerMask _passableBy = 1 << 8;

        private void Awake()
        {
            int self = gameObject.layer;
            for (int layer = 0; layer < 32; layer++)
                if ((_passableBy.value & (1 << layer)) != 0) Physics.IgnoreLayerCollision(self, layer, true);
        }
    }
}
