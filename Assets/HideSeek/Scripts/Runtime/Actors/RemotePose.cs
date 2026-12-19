using UnityEngine;

namespace Game.HideSeek
{
    public struct ActorPose
    {
        public Vector3 Position;
        public float Yaw;
        public float Pitch;
        /// <summary>Eye height above the feet; lower when crouched.</summary>
        public float EyeHeight;
    }

    /// <summary>
    /// Moves a body along positions received from the network. Shown slightly in the past
    /// (<see cref="_delaySeconds"/>) so there is nearly always a newer sample to glide towards.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public sealed class RemotePose : MonoBehaviour
    {
        private const int Capacity = 32;
        private const float SnapDistance = 3f;      // farther than anyone moves between two samples: a teleport
        private const float HeadRoom = 0.2f;        // top of the head above the eyes

        [SerializeField, Range(0.03f, 0.3f)] private float _delaySeconds = 0.1f;
        [SerializeField] private Transform _head;
        [Tooltip("Optional: made shorter when the player crouches. The model's own crouch follows the head.")]
        [SerializeField] private BoxCollider _body;

        private readonly double[] _times = new double[Capacity];
        private readonly ActorPose[] _poses = new ActorPose[Capacity];
        private int _count;
        private double _clockOffset;                // our clock minus the sender's, at the fastest delivery seen

        public ActorPose Current { get; private set; }

        private void Awake()
        {
            if (_head == null && TryGetComponent(out HideSeekActor actor)) _head = actor.ViewPoint;
        }

        private void OnDisable() => _count = 0;

        public void Push(double senderTime, in ActorPose pose)
        {
            double offset = Time.unscaledTimeAsDouble - senderTime;
            if (_count == 0) _clockOffset = offset;
            else if (senderTime <= _times[_count - 1]) return;
            else _clockOffset = System.Math.Min(_clockOffset + 0.0005, offset);

            if (_count == Capacity)
            {
                System.Array.Copy(_times, 1, _times, 0, Capacity - 1);
                System.Array.Copy(_poses, 1, _poses, 0, Capacity - 1);
                _count--;
            }
            _times[_count] = senderTime;
            _poses[_count++] = pose;
        }

        /// <summary>Jumps there now and forgets older samples.</summary>
        public void Snap(Vector3 position, float yaw)
        {
            _count = 0;
            Show(new ActorPose { Position = position, Yaw = yaw, EyeHeight = _head != null ? _head.localPosition.y : 1.6f });
        }

        private void Update()
        {
            if (_count == 0) return;
            double time = Time.unscaledTimeAsDouble - _clockOffset - _delaySeconds;

            int next = 0;
            while (next < _count && _times[next] <= time) next++;
            if (next == 0) { Show(_poses[0]); return; }
            if (next == _count) { Show(_poses[_count - 1]); return; }

            ActorPose a = _poses[next - 1], b = _poses[next];
            if ((a.Position - b.Position).sqrMagnitude > SnapDistance * SnapDistance) { Show(a); return; }
            float t = (float)((time - _times[next - 1]) / (_times[next] - _times[next - 1]));
            Show(new ActorPose
            {
                Position = Vector3.Lerp(a.Position, b.Position, t),
                Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t),
                Pitch = Mathf.LerpAngle(a.Pitch, b.Pitch, t),
                EyeHeight = Mathf.Lerp(a.EyeHeight, b.EyeHeight, t),
            });
        }

        private void Show(in ActorPose pose)
        {
            Current = pose;
            transform.SetPositionAndRotation(pose.Position, Quaternion.Euler(0f, pose.Yaw, 0f));
            if (_head != null) _head.localRotation = Quaternion.Euler(pose.Pitch, 0f, 0f);
            if (_body == null) return;                  // bots keep their own size

            float height = Mathf.Clamp(pose.EyeHeight + HeadRoom, 0.8f, 2f);
            _head.localPosition = new Vector3(0f, pose.EyeHeight, 0f);
            _body.size = new Vector3(_body.size.x, height, _body.size.z);
            _body.center = new Vector3(0f, height * 0.5f, 0f);
        }
    }
}
