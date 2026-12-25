using UnityEngine;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// Where a map's grass and flowers may grow: a small map of the ground seen from above, one byte a square (0 none,
    /// 255 full). Made by the map builder; every plant's place is worked out from it when the map loads.
    /// </summary>
    public sealed class FoliageData : ScriptableObject
    {
        public Rect Area;
        [Tooltip("Metres per square.")]
        public float Cell = 0.25f;
        public int Width, Depth;
        [Tooltip("Height of the ground the plants stand on.")]
        public float Ground;
        [HideInInspector] public byte[] Density = new byte[0];

        public float At(float x, float z)
        {
            int i = (int)((x - Area.xMin) / Cell), j = (int)((z - Area.yMin) / Cell);
            return i < 0 || j < 0 || i >= Width || j >= Depth ? 0f : Density[j * Width + i] / 255f;
        }
    }
}
