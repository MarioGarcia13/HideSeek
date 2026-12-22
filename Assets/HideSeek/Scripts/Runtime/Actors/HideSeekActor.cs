using System.Collections.Generic;
using Game.HideSeek.Core;
using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Identity of one participant (human or bot) and its entry point for damage.
    /// Keeps a static registry so systems can look actors up by id without scene searches.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerRoleController), typeof(HealthComponent))]
    public sealed class HideSeekActor : MonoBehaviour
    {
        private static readonly List<HideSeekActor> s_all = new List<HideSeekActor>();

        [SerializeField] private string _displayName = "Player";
        [SerializeField] private bool _isHuman;
        [Tooltip("Eye/head point used by spectator cameras and line-of-sight checks.")]
        [SerializeField] private Transform _viewPoint;

        private IDamageAuthority _authority;

        /// <summary>Enabled actors in the scene.</summary>
        public static IReadOnlyList<HideSeekActor> All => s_all;

        public ActorId Id { get; private set; }
        public string DisplayName => _displayName;
        public bool IsHuman => _isHuman;
        public Transform ViewPoint => _viewPoint != null ? _viewPoint : transform;
        public PlayerRoleController RoleController { get; private set; }
        public HealthComponent Health { get; private set; }

        public static bool TryGet(ActorId id, out HideSeekActor actor)
        {
            for (int i = 0; i < s_all.Count; i++)
            {
                if (s_all[i].Id == id)
                {
                    actor = s_all[i];
                    return true;
                }
            }
            actor = null;
            return false;
        }

        private void Awake()
        {
            RoleController = GetComponent<PlayerRoleController>();
            Health = GetComponent<HealthComponent>();
        }

        private void OnEnable() => s_all.Add(this);
        private void OnDisable() => s_all.Remove(this);

        /// <summary>Called once by the match director when it registers this actor.</summary>
        public void Initialize(ActorId id, IDamageAuthority authority)
        {
            Id = id;
            _authority = authority;
        }

        public void SetDisplayName(string displayName) => _displayName = displayName;

        /// <summary>Report a hit. The match rules decide whether it is a catch, health damage or ignored.</summary>
        public void ReceiveDamage(in DamageInfo info)
        {
            _authority?.SubmitDamage(this, info);
        }

        /// <summary>Report that another Hider clicked this one. The host decides whether it shoves.</summary>
        public void RequestPush(ActorId source)
        {
            _authority?.SubmitPush(this, source);
        }
    }
}
