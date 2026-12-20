using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// Puts a ToonProfile on every renderer under this model with a MaterialPropertyBlock, so models can share one
    /// material and still look different. Only does work when enabled, when the profile is edited, or when the
    /// renderers under it change (the first-person view adds copies at start-up). No per-frame work. Other values already in a
    /// renderer's block, such as the hit flash, are kept.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ToonModel : MonoBehaviour
    {
        [SerializeField] private ToonProfile _profile;

        // Not serialized, so a script reload in the editor starts these fresh instead of keeping half of them.
        [System.NonSerialized] private readonly List<Renderer> _renderers = new List<Renderer>(4);
        [System.NonSerialized] private MaterialPropertyBlock _block;
        [System.NonSerialized] private System.Action<ToonProfile> _onChanged;
        [System.NonSerialized] private ToonProfile _listening;

        public ToonProfile Profile
        {
            get => _profile;
            set
            {
                if (_profile == value) return;
                _profile = value;
                if (isActiveAndEnabled) { Listen(); Apply(); }
            }
        }

        private void Awake() => Prepare();

        // Also from OnEnable: after a script reload in the editor, Unity calls OnEnable without Awake.
        private void Prepare()
        {
            if (_block != null) return;
            _block = new MaterialPropertyBlock();
            _onChanged = OnProfileChanged;
        }

        // Collects renderers again each time: the model may have been switched off (role change) before Start, while
        // something added renderers under it. Filling a kept list allocates nothing.
        private void OnEnable()
        {
            Prepare();
            Listen();
            OnTransformChildrenChanged();
        }

        // Other components' Awake may add renderers under the model (the first-person view splits the body into
        // copies), and Unity sends no children-changed message during scene load. Start runs after every Awake.
        private void Start() => OnTransformChildrenChanged();

        private void OnDisable() => StopListening();

        // Renderers were added or removed under the model.
        private void OnTransformChildrenChanged()
        {
            Prepare();
            GetComponentsInChildren(true, _renderers);
            Apply();
        }

#if UNITY_EDITOR
        // A different profile picked in the inspector.
        private void OnValidate()
        {
            if (_block == null || !isActiveAndEnabled) return;
            Listen();
            Apply();
        }
#endif

        /// <summary>Writes the profile onto every renderer under the model.</summary>
        public void Apply()
        {
            if (_profile == null || _block == null) return;
            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer target = _renderers[i];
                if (target == null) continue;
                target.GetPropertyBlock(_block);
                _profile.Write(_block);
                target.SetPropertyBlock(_block);
            }
        }

        private void OnProfileChanged(ToonProfile profile) => Apply();

        private void Listen()
        {
            if (_listening == _profile) return;
            StopListening();
            _listening = _profile;
            if (_listening != null) _listening.Changed += _onChanged;
        }

        private void StopListening()
        {
            if (_listening != null) _listening.Changed -= _onChanged;
            _listening = null;
        }
    }
}
