using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Source's player hull: an upright box that never turns with the view. Flat underside and square corners, so
    /// nothing can roll up onto a ledge the way a capsule's round bottom does. Positions are the feet, in metres.
    /// </summary>
    public sealed class BoxHull
    {
        private const float WalkableNormalY = 0.7f;
        // Casts use a box this much smaller on every side, so resting against a surface is never "inside" it.
        private const float Skin = 0.01f;

        public struct Contact
        {
            /// <summary>0..1: how much of the move was possible.</summary>
            public float Fraction;
            public Vector3 Normal;
            public bool Blocked;
            public bool Walkable => Blocked && Normal.y >= WalkableNormalY;
        }

        private readonly RaycastHit[] _hits = new RaycastHit[32];
        private readonly Collider[] _overlaps = new Collider[16];
        private readonly BoxCollider _self;
        private readonly float _halfWidth;

        public float Height { get; set; }

        /// <param name="self">The player's own collider: never blocks, and lends its shape to push-out tests.</param>
        public BoxHull(BoxCollider self, float width, float height)
        {
            _self = self;
            _halfWidth = width * 0.5f;
            Height = height;
        }

        /// <summary>How far the hull can move from <paramref name="feet"/> along <paramref name="move"/>.</summary>
        public Contact Cast(Vector3 feet, Vector3 move, LayerMask mask)
        {
            var half = new Vector3(_halfWidth - Skin, Height * 0.5f - Skin, _halfWidth - Skin);
            return Cast(feet + Vector3.up * (Height * 0.5f), half, move, mask);
        }

        private Contact Cast(Vector3 center, Vector3 half, Vector3 move, LayerMask mask)
        {
            var result = new Contact { Fraction = 1f };
            float distance = move.magnitude;
            if (distance < 1e-6f) return result;
            Vector3 direction = move / distance;

            int count = Physics.BoxCastNonAlloc(center, half, direction, _hits, Quaternion.identity,
                distance + Skin * 4f, mask, QueryTriggerInteraction.Ignore);
            float best = distance;
            for (int i = 0; i < count; i++)
            {
                // Distance 0 = already inside it (a door that closed on us). Never trap the player: let them walk out.
                if (_hits[i].distance <= 0f || _hits[i].collider == _self) continue;
                Vector3 normal = FaceNormal(_hits[i], direction);
                float into = -Vector3.Dot(direction, normal);
                if (into <= 1e-4f) continue;                            // sliding along it or moving away
                float allowed = Mathf.Max(0f, _hits[i].distance - Skin / into);
                if (allowed >= best) continue;
                best = allowed;
                result.Blocked = true;
                result.Normal = normal;
            }
            result.Fraction = best / distance;
            return result;
        }

        /// <summary>
        /// Where the hull meets an edge, the cast may report a diagonal that belongs to no face; sliding along that
        /// would lift the player over the edge. Look up the face that was actually run into instead.
        /// </summary>
        private static Vector3 FaceNormal(in RaycastHit hit, Vector3 direction)
        {
            Vector3 normal = hit.normal;
            if (Mathf.Abs(normal.y) > 0.999f || Mathf.Abs(normal.y) < 0.001f) return normal;
            var ray = new Ray(hit.point - direction * 0.02f - normal * 0.002f, direction);
            return hit.collider.Raycast(ray, out RaycastHit face, 0.06f) ? face.normal : normal;
        }

        /// <summary>
        /// Walkable ground within <paramref name="reach"/> below. Also checks each quarter of the base, so one corner
        /// on a steep rock does not hide the floor under the others (Source TracePlayerBBoxForGround).
        /// </summary>
        public bool FindGround(Vector3 feet, float reach, LayerMask mask, out Contact ground)
        {
            ground = Cast(feet, Vector3.down * reach, mask);
            if (!ground.Blocked || ground.Walkable) return ground.Blocked;

            float fraction = ground.Fraction;
            float quarter = _halfWidth * 0.5f;
            var half = new Vector3(quarter - Skin, Height * 0.5f - Skin, quarter - Skin);
            for (int i = 0; i < 4; i++)
            {
                var offset = new Vector3((i & 1) == 0 ? -quarter : quarter, Height * 0.5f, (i & 2) == 0 ? -quarter : quarter);
                Contact part = Cast(feet + offset, half, Vector3.down * reach, mask);
                if (!part.Walkable) continue;
                ground = part;
                ground.Fraction = fraction;             // rest on whatever touches first
                return true;
            }
            return false;
        }

        public bool Fits(Vector3 feet, float height, LayerMask mask)
        {
            return Overlaps(feet, height, mask) == 0;
        }

        private int Overlaps(Vector3 feet, float height, LayerMask mask)
        {
            var half = new Vector3(_halfWidth - Skin, height * 0.5f - Skin, _halfWidth - Skin);
            int count = Physics.OverlapBoxNonAlloc(feet + Vector3.up * (height * 0.5f), half, _overlaps,
                Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            int kept = 0;
            for (int i = 0; i < count; i++)
                if (_overlaps[i] != _self) _overlaps[kept++] = _overlaps[i];
            return kept;
        }

        /// <summary>Moves out of things that moved into the hull (doors), without being pushed through anything else.</summary>
        public Vector3 PushOut(Vector3 feet, LayerMask mask)
        {
            int count = Overlaps(feet, Height, mask);
            if (count == 0) return feet;

            Vector3 size = _self.size, center = _self.center;
            _self.size = new Vector3(_halfWidth * 2f, Height, _halfWidth * 2f);
            _self.center = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Transform other = _overlaps[i].transform;
                if (!Physics.ComputePenetration(_self, feet + Vector3.up * (Height * 0.5f), Quaternion.identity,
                        _overlaps[i], other.position, other.rotation, out Vector3 direction, out float depth)) continue;
                Vector3 push = direction * depth;
                feet += push * Cast(feet, push, mask).Fraction;
            }
            _self.size = size;
            _self.center = center;
            return feet;
        }
    }
}
