using UnityEngine;

namespace Game.HideSeek
{
    /// <summary>
    /// Bots press "E" too: a few times per second, opens a closed door or trapdoor that lies on the path the bot is
    /// about to walk. Doors are not baked into the navmesh, so without this bots would ghost through them.
    /// </summary>
    [RequireComponent(typeof(BotActorControl))]
    public sealed class BotDoorOpener : MonoBehaviour
    {
        [SerializeField, Range(0.5f, 4f)] private float _reach = 1.8f;
        [SerializeField] private LayerMask _interactableMask = 1 << 10;
        [SerializeField, Range(0.05f, 1f)] private float _interval = 0.15f;

        private readonly Collider[] _hits = new Collider[8];
        private BotActorControl _control;
        private float _timer;

        private void Awake()
        {
            _control = GetComponent<BotActorControl>();
            _timer = Random.value * _interval;
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = _interval;
            if (!_control.CanNavigate || !_control.Agent.hasPath) return;

            Vector3 origin = transform.position + Vector3.up * 0.5f;
            Vector3 toNext = _control.Agent.steeringTarget + Vector3.up * 0.5f - origin;
            if (toNext.sqrMagnitude < 0.0001f) return;
            var ray = new Ray(origin, toNext.normalized);

            int count = Physics.OverlapSphereNonAlloc(origin, _reach, _hits, _interactableMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hinged = _hits[i].GetComponentInParent<HingedInteractable>();
                if (hinged == null || hinged.IsOpen) continue;
                Bounds bounds = _hits[i].bounds;
                bounds.Expand(0.6f);
                if (bounds.IntersectRay(ray, out float distance) && distance <= _reach) hinged.Interact(transform.position);
            }
        }
    }
}
