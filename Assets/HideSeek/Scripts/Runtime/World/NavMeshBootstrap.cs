using Unity.AI.Navigation;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>Builds the arena navmesh when the scene loads, before any bot enables its agent (in Start).</summary>
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(NavMeshSurface))]
    public sealed class NavMeshBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            var surface = GetComponent<NavMeshSurface>();
            if (surface.navMeshData == null) surface.BuildNavMesh();
        }
    }
}
