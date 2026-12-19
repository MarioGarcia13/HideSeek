using System;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Every playable map, in the order the menu shows them. To add a map: add its scene to the build list, then add an
    /// entry here (Assets/HideSeek/UI/MapCatalog).
    /// </summary>
    [CreateAssetMenu(menuName = "Hide and Seek/Map Catalog", fileName = "MapCatalog")]
    public sealed class MapCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Map
        {
            public string DisplayName;
            [Tooltip("Scene file name without .unity. The scene must be in the build list.")]
            public string Scene;
            [TextArea] public string Description;
            public Sprite Preview;
            public Color Accent = Color.white;
        }

        public Map[] Maps = new Map[0];
    }
}
