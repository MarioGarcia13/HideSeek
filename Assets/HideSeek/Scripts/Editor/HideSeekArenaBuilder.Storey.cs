using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>One storey of a practice building: a north-south corridor with rooms, stairs and hidden spaces beside it.</summary>
    public static partial class HideSeekArenaBuilder
    {
        /// <summary>A stretch of one side of the corridor, listed north to south.</summary>
        private struct Slot
        {
            public RoomKind Kind;
            public float Top;           // north edge; the next slot's Top (or the building's edge) is the south edge
            public string Title;
            public int Fake;            // Secret and Stairs: +1 = the hidden space opens into the room north of it, -1 = south
            public Material Floor;
        }

        private static Slot S(RoomKind kind, float top, Material floor, string title = null, int fake = 0)
            => new Slot { Kind = kind, Top = top, Floor = floor, Title = title, Fake = fake };

        private sealed class Storey
        {
            private const float StairDepth = 5.05f;         // corridor edge to the far side of the landing
            private const float StairEnd = 5.25f;           // and the wall behind it
            private const float StairWidth = 3.2f;

            private readonly Transform _root;
            private readonly string _id;
            private readonly Rect[] _floors;
            private readonly Rect _foot, _hatch;
            private readonly Rect? _overhead;               // hatch in the ceiling
            private readonly int _level;
            private readonly float _cw, _ce, _y;            // corridor wall centres
            private readonly PlazaMaterials _m;
            private readonly Material _brick;
            private readonly List<Rect> _floorHoles = new List<Rect>(), _ceilingHoles = new List<Rect>();

            private bool IsTop => _level == 2;
            private float FloorThickness => _level == 0 ? 0.2f : 0.05f;

            public Storey(Transform building, string id, Rect[] floors, Rect[] hatches, int level, float cw, float ce, PlazaMaterials m, Material brick)
            {
                _root = Group(building, id);
                (_id, _floors, _foot, _level, _cw, _ce, _y, _m, _brick) = (id, floors, floors[level], level, cw, ce, level * StoreyHeight, m, brick);
                _hatch = hatches[level];
                _floorHoles.Add(_hatch);
                if (IsTop) return;
                _overhead = hatches[level + 1];
                _ceilingHoles.Add(hatches[level + 1]);
            }

            /// <summary>West may be null: the corridor then runs along the outside wall.</summary>
            public void Build(Slot[] west, Slot[] east)
            {
                List<Hole> outerWest = new List<Hole>(), outerEast = new List<Hole>();
                float corridorX = ((west == null ? _foot.xMin + 0.25f : _cw) + _ce) * 0.5f;
                if (west != null) BuildSide(west, -1f, _cw, _foot.xMin, outerWest);
                else
                {
                    if (_level == 1) outerWest.Add(DoorAt(BridgeDoorZ));
                    for (float z = _foot.yMax - 3f; z > _foot.yMin + 2f; z -= 4.2f)
                        if (_level != 1 || Mathf.Abs(z - BridgeDoorZ) > 2f) outerWest.Add(WindowAt(z, 2f));
                    for (float z = _foot.yMax - 5.1f; z > _foot.yMin + 3f; z -= 8.4f)
                        if (_level != 1 || Mathf.Abs(z - BridgeDoorZ) > 1.5f) Prop(_root, "Plant", new Vector3(_foot.xMin + 0.55f, _y, z), z * 31f);
                }
                BuildSide(east, 1f, _ce, _foot.xMax, outerEast);

                Floor(_root, Rect.MinMaxRect(west == null ? _foot.xMin : _cw, _foot.yMin, _ce, _foot.yMax), _m.Corridor);
                for (float z = _foot.yMax - 3.5f; z > _foot.yMin + 1f; z -= 8f) CeilingLight(_root, new Vector3(corridorX, _y + CeilingHeight, z), 8f, 1.5f, false, _m);

                OuterWalls(outerWest, outerEast, new List<Hole> { DoorAt(corridorX) });
                if (!IsTop)
                {
                    FloorWithHoles(_root, "Ceiling", _foot, Clip(_ceilingHoles, _foot).ToArray(), _y + StoreyHeight - 0.05f, 0.25f, _m.Ceiling);
                    FloorWithHoles(_root, "Terrace", _foot, new[] { _floors[_level + 1] }, _y + StoreyHeight, 0.05f, _m.Terrace);
                }

                // The hatch matches the floor it sits in, so it is hard to spot.
                bool onWest = west != null && _hatch.center.x < _cw;
                Material floor = _m.Corridor;
                foreach (var slot in onWest ? west : east)
                    if (_hatch.center.y < slot.Top) floor = slot.Floor;
                Trapdoor(_root, $"{_id}_Trapdoor", _hatch, floor, _y);
            }

            private void Floor(Transform parent, Rect area, Material material)
                => FloorWithHoles(parent, "Floor", area, Clip(_floorHoles, area).ToArray(), _y, FloorThickness, material);

            /// <summary>Brick outside, painted inside. Only the inner layer gets the doors and glass.</summary>
            private void OuterWalls(List<Hole> west, List<Hole> east, List<Hole> ends)
            {
                var shell = Group(_root, "OuterWalls");
                foreach (bool inner in new[] { false, true })
                {
                    float inset = inner ? 0.19f : 0.065f, thickness = inner ? 0.12f : 0.13f, trim = inner ? 0.13f : 0f;
                    var material = inner ? _m.Inside : _brick;
                    string n = inner ? "Inside" : "Brick";
                    Wall(shell, n + "_West", true, _foot.xMin + inset, _foot.yMin + 0.25f, _foot.yMax - 0.25f, _y, thickness, material, west, !inner, _id);
                    Wall(shell, n + "_East", true, _foot.xMax - inset, _foot.yMin + 0.25f, _foot.yMax - 0.25f, _y, thickness, material, east, !inner, _id);
                    Wall(shell, n + "_North", false, _foot.yMax - inset, _foot.xMin + trim, _foot.xMax - trim, _y, thickness, material, ends, !inner, _id);
                    Wall(shell, n + "_South", false, _foot.yMin + inset, _foot.xMin + trim, _foot.xMax - trim, _y, thickness, material, ends, !inner, _id);
                }
            }

            /// <summary>A hidden space: a Secret slot, or the gap between a stairwell and the outside wall if it is deep enough.</summary>
            private static bool IsHidden(Slot slot, float depth)
                => slot.Fake != 0 && (slot.Kind == RoomKind.Secret || slot.Kind == RoomKind.Stairs && depth - StairEnd > 1.2f);

            /// <summary><paramref name="s"/> = direction away from the corridor, <paramref name="outer"/> = the building's edge.</summary>
            private void BuildSide(Slot[] slots, float s, float wallX, float outer, List<Hole> outside)
            {
                float edge = wallX + s * 0.1f, depth = Mathf.Abs(outer - s * 0.25f - edge);
                var corridorHoles = new List<Hole>();
                string side = s < 0f ? "W" : "E";

                // Axis-aligned piece between two depths, whichever way the side faces.
                GameObject Piece(Transform parent, string name, float d0, float d1, float z0, float z1, float height, Material material)
                    => Block(parent, name, Mathf.Min(edge + s * d0, edge + s * d1), Mathf.Max(edge + s * d0, edge + s * d1), z0, z1, _y, _y + height, material);

                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    bool first = i == 0, last = i == slots.Length - 1;
                    float north = first ? _foot.yMax : slot.Top, south = last ? _foot.yMin : slots[i + 1].Top;
                    float z1 = north - (first ? 0.25f : 0.1f), z0 = south + (last ? 0.25f : 0.1f), mid = (z0 + z1) * 0.5f, length = z1 - z0;
                    var area = Rect.MinMaxRect(Mathf.Min(wallX, outer), south, Mathf.Max(wallX, outer), north);
                    var room = Group(_root, $"{_id}_{side}{i + 1}_{slot.Kind}");

                    if (slot.Kind == RoomKind.Stairs) StairSlot();
                    else if (slot.Kind == RoomKind.Secret)
                    {
                        HidingSpotAt(room, $"Spot_{_id}_{side}{i + 1}_Secret", new Vector3(edge + s * depth * 0.6f, _y, mid), true);
                        PointLight(room, "Light_Hidden", new Vector3(edge + s * depth * 0.5f, _y + 2.4f, mid), 4f, 0.6f, new Color(0.6f, 0.75f, 1f));
                    }
                    else RoomSlot();

                    Floor(room, area, slot.Floor);
                    if (!last) Divider();

                    void StairSlot()
                    {
                        // Same place and size on every storey, so the flights line up. They hug the south end of the slot.
                        float stairBase = last ? z0 + 0.15f : z0, stairTop = stairBase + StairWidth;     // outside walls are thicker
                        var well = Rect.MinMaxRect(Mathf.Min(edge + s * 1.2f, edge + s * StairDepth), stairBase, Mathf.Max(edge + s * 1.2f, edge + s * StairDepth), stairTop);
                        if (_level > 0) _floorHoles.Add(well);
                        if (!IsTop)
                        {
                            _ceilingHoles.Add(well);
                            Staircase(room, "Stairs", edge, s, stairBase, stairTop, _y, _m.Steps, _m.Inside);
                        }
                        else
                        {
                            float half = (stairBase + stairTop) * 0.5f;        // no flight goes up from here: rail off the hole
                            Piece(room, "Guard", 1.1f, 1.2f, z0, half + 0.06f, 1f, _m.Steps);
                            Piece(room, "Guard", 1.2f, 3.6f, half - 0.06f, half + 0.06f, 1f, _m.Steps);
                        }
                        if (z1 - stairTop > 0.05f) Piece(room, "StairSide", 1.2f, StairDepth, stairTop, z1, CeilingHeight, _m.Inside);
                        corridorHoles.Add(GapAt(mid, length - 0.2f));
                        CeilingLight(room, new Vector3(edge + s * 0.6f, _y + CeilingHeight, mid), 6f, 1.4f, false, _m);
                        if (_level == 0) HidingSpotAt(room, $"Spot_{_id}_{side}{i + 1}_UnderStairs", new Vector3(edge + s * 2.3f, _y, stairTop - 0.8f), false);

                        if (depth - StairEnd < 0.3f) return;
                        Piece(room, "StairEnd", StairDepth, StairEnd, z0, z1, CeilingHeight, _m.Inside);
                        if (!IsHidden(slot, depth)) return;
                        float x = edge + s * (StairEnd + depth) * 0.5f;
                        HidingSpotAt(room, $"Spot_{_id}_{side}{i + 1}_BehindStairs", new Vector3(x, _y, mid), true);
                        PointLight(room, "Light_Hidden", new Vector3(x, _y + 2.4f, mid), 4f, 0.6f, new Color(0.6f, 0.75f, 1f));
                    }

                    void RoomSlot()
                    {
                        bool open = slot.Kind == RoomKind.Lobby || slot.Kind == RoomKind.Lounge || slot.Kind == RoomKind.Entrance;
                        float exit = slot.Kind == RoomKind.Lobby ? mid : BridgeDoorZ;
                        corridorHoles.Add(open ? GapAt(mid, length - 1.2f) : DoorAt(mid));
                        if (open) outside.Add(slot.Kind == RoomKind.Lounge ? DoorAt(exit) : GlassDoorsAt(exit));
                        bool window = !open && slot.Kind != RoomKind.Closet && slot.Kind != RoomKind.Restroom && length > 3f;
                        if (window) outside.Add(WindowAt(mid, Mathf.Min(2.6f, length - 1.6f)));

                        var r = new Room
                        {
                            Kind = slot.Kind, Parent = room, Edge = edge, S = s, Depth = depth, Z0 = z0, Z1 = z1, Y = _y, DoorZ = mid, Open = open, Window = window,
                            FakeNorth = !first && slots[i - 1].Fake < 0 && IsHidden(slots[i - 1], depth),
                            FakeSouth = !last && slots[i + 1].Fake > 0 && IsHidden(slots[i + 1], depth),
                            StallWall = _m.Mint,
                        };
                        var hatches = new List<Rect> { _hatch };
                        if (_overhead.HasValue) hatches.Add(_overhead.Value);
                        r.Reserve(Clip(hatches, area));
                        if (open) r.Blocked.Add(Rect.MinMaxRect(area.xMin, exit - 1.3f, area.xMax, exit + 1.3f));
                        else if (depth > 4f && length > 2.5f)
                            HidingSpotAt(room, $"Spot_{_id}_{side}{i + 1}_{slot.Kind}", r.HidingCorner(i % 2 == 0), false);
                        r.Furnish();

                        bool warm = slot.Kind == RoomKind.Law || slot.Kind == RoomKind.Therapy || slot.Kind == RoomKind.Library;
                        CeilingLight(room, new Vector3(edge + s * depth * 0.5f, _y + CeilingHeight, mid), Mathf.Max(depth, length) * 0.7f + 2.5f, 1.9f, warm, _m);
                        if (slot.Title != null)
                            Sign(room, slot.Title, new Vector3(wallX - s * 0.15f, _y + 2.78f, mid), Vector3.left * s, Mathf.Min(2.5f, length - 0.1f), 0.42f, _m.Board, Color.white);
                    }

                    // Wall to the next slot. Where a hidden space touches its room, that part is a phase wall facing the room.
                    void Divider()
                    {
                        var next = slots[i + 1];
                        bool faceSouth = slot.Fake < 0 && IsHidden(slot, depth), faceNorth = next.Fake > 0 && IsHidden(next, depth);
                        float solid = depth;
                        if (faceSouth || faceNorth) solid = (faceSouth ? slot : next).Kind == RoomKind.Secret ? 0f : StairEnd;
                        if (solid > 0f) Piece(room, "Divider", 0f, solid, south - 0.1f, south + 0.1f, CeilingHeight, _m.Inside);
                        if (solid < depth)
                            PhaseWall(room, $"PhaseWall_{_id}_{side}{i + 1}",
                                new Vector3(edge + s * (solid + depth) * 0.5f, _y + CeilingHeight * 0.5f, south + (faceNorth ? 0.1f : -0.1f)),
                                faceNorth ? Vector3.forward : Vector3.back, depth - solid, CeilingHeight, _m.Inside);
                    }
                }
                Wall(_root, "CorridorWall_" + side, true, wallX, _foot.yMin + 0.25f, _foot.yMax - 0.25f, _y, 0.2f, _m.Inside, corridorHoles, false, _id);
            }
        }

        /// <summary>Cuts holes down to the part inside <paramref name="area"/>.</summary>
        private static List<Rect> Clip(IEnumerable<Rect> holes, Rect area)
        {
            var result = new List<Rect>();
            foreach (var h in holes)
            {
                var c = Rect.MinMaxRect(Mathf.Max(h.xMin, area.xMin), Mathf.Max(h.yMin, area.yMin), Mathf.Min(h.xMax, area.xMax), Mathf.Min(h.yMax, area.yMax));
                if (c.width > 0.01f && c.height > 0.01f) result.Add(c);
            }
            return result;
        }
    }
}
