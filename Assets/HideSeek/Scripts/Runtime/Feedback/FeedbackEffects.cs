using System.Collections.Generic;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// World-space effects seen by everyone: the burst where a catch lands and the flash on the caught player.
    /// One particle system emits every burst at its own spot (no objects are created or pooled per hit), and flashes
    /// use a MaterialPropertyBlock, so the shared character material is never copied.
    /// </summary>
    public sealed class FeedbackEffects : MonoBehaviour
    {
        private const int MaxFlashes = 4;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static FeedbackEffects s_instance;

        [SerializeField] private FeedbackProfile _profile;
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private ParticleSystem _burst;

        private readonly Dictionary<HideSeekActor, Renderer[]> _renderers = new Dictionary<HideSeekActor, Renderer[]>();
        private readonly List<Renderer> _found = new List<Renderer>(16);
        private readonly Renderer[][] _flashing = new Renderer[MaxFlashes][];
        private readonly float[] _flashStart = new float[MaxFlashes];
        private MaterialPropertyBlock _block;
        private HideSeekActor _lastFlashed;
        private float _lastFlashTime = -10f;

        /// <summary>Seconds a caught player stays visible so the flash can be seen. Set from the profile.</summary>
        public static float CaughtHideDelay { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => CaughtHideDelay = 0f;

        private void Awake()
        {
            s_instance = this;
            CaughtHideDelay = _profile.CaughtHideDelay;
            _block = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (s_instance != this) return;
            s_instance = null;
            CaughtHideDelay = 0f;
        }

        private void OnEnable()
        {
            if (_channel != null) _channel.HiderCaught += OnHiderCaught;
        }

        private void OnDisable()
        {
            if (_channel != null) _channel.HiderCaught -= OnHiderCaught;
        }

        // Every catch is visible to everyone who can see it, not only the Seeker.
        private void OnHiderCaught(ActorId hider, ActorId seeker, bool first)
        {
            if (!HideSeekActor.TryGet(hider, out var actor)) return;
            // The Seeker's own machine already showed this catch when the swing landed.
            if (actor == _lastFlashed && Time.unscaledTime - _lastFlashTime < 1.5f) return;
            Vector3 chest = Chest(actor);
            Vector3 from = HideSeekActor.TryGet(seeker, out var s) ? s.ViewPoint.position : chest + Vector3.up;
            Burst(chest, from);
            FlashActor(actor);
        }

        public static Vector3 Chest(HideSeekActor actor) => Vector3.Lerp(actor.transform.position, actor.ViewPoint.position, 0.72f);

        /// <summary>Sparks at a contact point, flying away from where the hit came from.</summary>
        public static void Burst(Vector3 at, Vector3 from)
        {
            if (s_instance == null || s_instance._burst == null) return;
            var me = s_instance;
            Vector3 away = (at - from).normalized;
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < me._profile.BurstParticles; i++)
            {
                emit.position = at;
                emit.velocity = (away * 2.5f + Random.insideUnitSphere * 2.2f + Vector3.up * 0.8f);
                me._burst.Emit(emit, 1);
            }
        }

        /// <summary>Lights the actor's body up for a moment. Calling it again while lit does nothing.</summary>
        public static void FlashActor(HideSeekActor actor)
        {
            if (s_instance == null || actor == null) return;
            s_instance.StartFlash(actor);
        }

        private void StartFlash(HideSeekActor actor)
        {
            _lastFlashed = actor;
            _lastFlashTime = Time.unscaledTime;
            if (!_renderers.TryGetValue(actor, out var list))
            {
                actor.GetComponentsInChildren(true, _found);
                list = _found.ToArray();          // once per actor, the first time it is flashed
                _renderers[actor] = list;
            }
            int free = -1;
            for (int i = 0; i < MaxFlashes; i++)
            {
                if (_flashing[i] == list) return;
                if (_flashing[i] == null && free < 0) free = i;
            }
            if (free < 0) return;
            _flashing[free] = list;
            _flashStart[free] = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < MaxFlashes; i++)
            {
                Renderer[] list = _flashing[i];
                if (list == null) continue;
                float k = (Time.unscaledTime - _flashStart[i]) / _profile.TargetFlashSeconds;
                if (k >= 1f)
                {
                    SetEmission(list, Color.black);       // only the flash: other values in the block stay
                    _flashing[i] = null;
                    continue;
                }
                float fade = (1f - k) * (1f - k);
                SetEmission(list, _profile.TargetFlashColor * (_profile.TargetFlashIntensity * fade));
            }
        }

        // Read, change one value, write back: renderers' blocks also carry their ToonModel look.
        private void SetEmission(Renderer[] list, Color color)
        {
            for (int r = 0; r < list.Length; r++)
            {
                if (list[r] == null) continue;
                list[r].GetPropertyBlock(_block);
                _block.SetColor(EmissionId, color);
                list[r].SetPropertyBlock(_block);
            }
        }
    }
}
