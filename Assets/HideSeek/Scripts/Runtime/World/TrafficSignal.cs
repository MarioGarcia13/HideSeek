using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// One traffic light pole. Every pole in the map runs off the same clock, so the two roads take turns:
    /// group 0 is green while group 1 is red, then amber, then they swap. Only looks: nothing is blocked.
    /// </summary>
    public sealed class TrafficSignal : MonoBehaviour
    {
        private const float Green = 9f, Amber = 2.5f, AllRed = 1.5f;
        private const float Half = Green + Amber + AllRed;

        [SerializeField] private int _group;
        [SerializeField] private Renderer[] _red, _amber, _green;
        [SerializeField] private Material _redOn, _amberOn, _greenOn, _off;

        private int _shown = -1;

        private void Update()
        {
            float t = Mathf.Repeat(Time.time + _group * Half, Half * 2f);
            int state = t < Green ? 2 : t < Green + Amber ? 1 : 0;      // 2 green, 1 amber, 0 red
            if (state == _shown) return;
            _shown = state;
            Show(_red, state == 0 ? _redOn : _off);
            Show(_amber, state == 1 ? _amberOn : _off);
            Show(_green, state == 2 ? _greenOn : _off);
        }

        private static void Show(Renderer[] lamps, Material material)
        {
            if (lamps == null) return;
            foreach (var lamp in lamps)
                if (lamp != null) lamp.sharedMaterial = material;
        }
    }
}
