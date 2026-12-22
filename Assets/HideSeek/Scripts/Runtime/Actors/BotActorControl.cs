using UnityEngine;
using UnityEngine.AI;

namespace Game.HideSeek
{
    /// <summary>
    /// Freezes, removes and teleports a bot. The NavMeshAgent starts disabled in the scene and is enabled in Start,
    /// after <see cref="NavMeshBootstrap"/> has built the navmesh in Awake.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class BotActorControl : MonoBehaviour, IActorControl
    {
        [SerializeField] private NavMeshAgent _agent;
        [SerializeField] private Collider[] _colliders = new Collider[0];
        [SerializeField] private Renderer[] _renderers = new Renderer[0];

        private bool _started;
        private bool _caught;
        private bool _puppet;
        private NavMeshPath _path;
        private Vector3 _push;                          // metres per second, slowed like a player's ground friction

        private const float PushFriction = 5.2f;        // CS2 sv_friction, so bots slide as far as players
        private const float PushStopSpeed = 0.1f;

        public NavMeshAgent Agent => _agent;
        public bool ControlEnabled { get; private set; } = true;
        /// <summary>True when the agent can take path requests right now.</summary>
        public bool CanNavigate => _started && !_caught && ControlEnabled && _agent.enabled && _agent.isOnNavMesh;

        private void Awake()
        {
            if (_agent == null) _agent = GetComponent<NavMeshAgent>();
        }

        private void Start()
        {
            _started = true;
            RefreshAgent();
        }

        /// <summary>On a friend's machine the host moves this bot: no navigation and no thinking here.</summary>
        public void MakePuppet()
        {
            _puppet = true;
            _agent.enabled = false;
            if (TryGetComponent(out BotHiderBehaviour hider)) hider.enabled = false;
            if (TryGetComponent(out BotSeekerBehaviour seeker)) seeker.enabled = false;
            if (TryGetComponent(out BotDoorOpener opener)) opener.enabled = false;
        }

        public void SetControlEnabled(bool enabled)
        {
            ControlEnabled = enabled;
            RefreshAgent();
        }

        public void SetCaught(bool caught)
        {
            _caught = caught;
            for (int i = 0; i < _colliders.Length; i++) _colliders[i].enabled = !caught;
            CancelInvoke(nameof(HideBody));
            if (!caught || FeedbackEffects.CaughtHideDelay <= 0f) ShowBody(!caught);
            else Invoke(nameof(HideBody), FeedbackEffects.CaughtHideDelay);
            RefreshAgent();
        }

        public void TeleportTo(Vector3 feetPosition, float yawDegrees)
        {
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            if (_agent.enabled && _agent.isOnNavMesh) _agent.Warp(feetPosition);
            else transform.position = feetPosition;
        }

        public void Push(Vector3 velocity)
        {
            velocity.y = 0f;
            _push += velocity;
        }

        private void Update()
        {
            if (_push.sqrMagnitude < PushStopSpeed * PushStopSpeed)
            {
                _push = Vector3.zero;
                return;
            }
            float dt = Time.deltaTime;
            if (!_caught && _agent.enabled && _agent.isOnNavMesh) _agent.Move(_push * dt);   // stays on the navmesh
            _push *= Mathf.Max(0f, 1f - PushFriction * dt);
        }

        public void MoveTo(Vector3 destination)
        {
            if (CanNavigate) _agent.SetDestination(destination);
        }

        /// <summary>False when no complete path leads there (for example a player standing on a roof edge).</summary>
        public bool CanReach(Vector3 destination)
        {
            if (!CanNavigate) return false;
            _path ??= new NavMeshPath();
            return NavMesh.SamplePosition(destination, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)
                   && _agent.CalculatePath(hit.position, _path) && _path.status == NavMeshPathStatus.PathComplete;
        }

        private void RefreshAgent()
        {
            if (!_started) return;
            bool wantAgent = !_caught && !_puppet;
            if (_agent.enabled != wantAgent) _agent.enabled = wantAgent;
            if (_agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = !ControlEnabled;
                if (!ControlEnabled) _agent.ResetPath();
            }
        }

        // A caught player stays visible for a moment so everyone sees the catch flash.
        private void HideBody() => ShowBody(false);

        private void ShowBody(bool visible)
        {
            for (int i = 0; i < _renderers.Length; i++) _renderers[i].enabled = visible;
        }
    }
}
