using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>Furnishes rooms. Positions are relative to the room: u = metres in from the corridor, v = along the corridor.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private enum RoomKind
        {
            Dental, Ortho, Chiro, Therapy, GroupTherapy, PhysicalTherapy, Law, LawReception, Conference, Library, Surgery, Ward, EyeCare,
            Pediatrics, Dermatology, Consult, XRay, Restroom, Closet, Lockers, Lobby, Lounge, Entrance, Stairs, Secret,
        }

        private sealed class Room
        {
            public RoomKind Kind;
            public Transform Parent;
            public float Edge, S, Depth, Z0, Z1, Y, DoorZ;
            public bool FakeNorth, FakeSouth, Window, Open;
            public Material StallWall;
            public readonly List<Rect> Blocked = new List<Rect>();
            private readonly List<Rect> _hung = new List<Rect>();

            /// <summary>Props left out because something was in the way (reported after building).</summary>
            public static int Skipped;

            public float Length => Z1 - Z0;
            private float Mid => (Z0 + Z1) * 0.5f;
            public float X(float u) => Edge + S * u;

            private float Yaw(char facing) => facing == 'N' ? 0f : facing == 'S' ? 180f : (facing == 'X') == (S > 0f) ? 90f : -90f;

            private Rect Span(float u0, float u1, float z0, float z1)
                => Rect.MinMaxRect(Mathf.Min(X(u0), X(u1)), z0, Mathf.Max(X(u0), X(u1)), z1);

            /// <summary>Space that must stay walkable: the doorway, hatches, and the strip in front of a phase wall.</summary>
            public void Reserve(IEnumerable<Rect> hatches)
            {
                if (!Open) Blocked.Add(Span(0f, 1.3f, DoorZ - 0.75f, DoorZ + 0.75f));
                if (FakeNorth) Blocked.Add(Span(0f, Depth, Z1 - 0.95f, Z1));
                if (FakeSouth) Blocked.Add(Span(0f, Depth, Z0, Z0 + 0.95f));
                foreach (var hatch in hatches)
                    Blocked.Add(Rect.MinMaxRect(hatch.xMin - 0.35f, hatch.yMin - 0.35f, hatch.xMax + 0.35f, hatch.yMax + 0.35f));
            }

            public Vector3 HidingCorner(bool north)
            {
                if (north && FakeNorth) north = false;
                else if (!north && FakeSouth) north = true;
                float z = north ? Z1 - 0.6f : Z0 + 0.6f;
                Blocked.Add(Span(Depth - 1.05f, Depth, z - 0.45f, z + 0.45f));
                return new Vector3(X(Depth - 0.6f), Y, z);
            }

            private static Rect Footprint(string prop, Vector3 position, float yaw, float scale)
            {
                Bounds b = PropMesh(prop).bounds;
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 c = position + turn * (b.center * scale), e = turn * (b.extents * scale);
                return Rect.MinMaxRect(c.x - Mathf.Abs(e.x), c.z - Mathf.Abs(e.z), c.x + Mathf.Abs(e.x), c.z + Mathf.Abs(e.z));
            }

            private bool Fits(Rect r, List<Rect> taken)
            {
                var inside = Span(0f, Depth, Z0, Z1);
                if (r.xMin < inside.xMin - 0.01f || r.xMax > inside.xMax + 0.01f || r.yMin < inside.yMin - 0.01f || r.yMax > inside.yMax + 0.01f) return false;
                foreach (var other in taken)
                    if (other.Overlaps(r)) return false;
                return true;
            }

            /// <summary>Puts a prop down if nothing is in the way. Facing: N, S, C (towards the corridor) or X (towards the outside).</summary>
            private bool Put(string prop, float u, float v, char facing)
            {
                var position = new Vector3(X(u), Y, Mid + v);
                float yaw = Yaw(facing);
                var r = Footprint(prop, position, yaw, 1f);
                if (!Fits(r, Blocked)) { Skipped++; return false; }
                Blocked.Add(r);
                Prop(Parent, prop, position, yaw);
                return true;
            }

            /// <summary>Back against a wall: N, S, C (corridor) or X (outside). <paramref name="hang"/> = height for wall pieces.</summary>
            private bool Against(char wall, string prop, float along, float hang = -1f)
            {
                if (wall == 'N' && FakeNorth || wall == 'S' && FakeSouth || hang >= 0f && wall == 'X' && Window) return false;
                if (Open && wall == 'C') return false;
                float back = 0.01f - PropMesh(prop).bounds.min.z;
                float yaw = Yaw(wall == 'N' ? 'S' : wall == 'S' ? 'N' : wall == 'C' ? 'X' : 'C');
                Vector3 p = wall == 'N' ? new Vector3(X(along), Y, Z1 - back)
                    : wall == 'S' ? new Vector3(X(along), Y, Z0 + back)
                    : new Vector3(X(wall == 'C' ? back : Depth - back), Y, Mid + along);
                var r = Footprint(prop, p, yaw, 1f);
                if (hang < 0f)
                {
                    if (!Fits(r, Blocked)) { Skipped++; return false; }
                    Blocked.Add(r);
                    Prop(Parent, prop, p, yaw);
                    return true;
                }
                if (wall == 'C' && Mathf.Abs(Mid + along - DoorZ) < 1.4f || !Fits(r, _hung)) return false;
                _hung.Add(r);
                Prop(Parent, prop, p + Vector3.up * hang, yaw, false);
                return true;
            }

            /// <summary>Against whichever side wall is real, trying north (or south) first.</summary>
            private bool Side(string prop, float u, float hang = -1f) => Against('N', prop, u, hang) || Against('S', prop, u, hang);
            private bool OtherSide(string prop, float u, float hang = -1f) => Against('S', prop, u, hang) || Against('N', prop, u, hang);

            private void Plants(float half)
            {
                if (!Against('X', "Plant", half - 0.35f)) Against('X', "Plant", -half + 0.35f);
            }

            private void Stall(float z)
            {
                if (z < Z0 + 0.5f || z > Z1 - 0.5f) return;
                var r = Span(Depth - 1.5f, Depth, z - 0.03f, z + 0.03f);
                Blocked.Add(r);
                Block(Parent, "Stall", r.xMin, r.xMax, r.yMin, r.yMax, Y + 0.15f, Y + 2.1f, StallWall);
            }

            public void Furnish()
            {
                float d = Depth, half = Length * 0.5f;
                switch (Kind)
                {
                    case RoomKind.Dental:
                    case RoomKind.Ortho:
                        bool two = d > 7.5f;
                        Put("DentalChair", two ? d * 0.72f : d * 0.6f, 0f, 'C');
                        if (two) Put("DentalChair", d * 0.36f, half > 3f ? half * 0.3f : 0.35f, 'C');
                        Side("SinkCounter", d * 0.62f);
                        OtherSide("MedCabinet", d * 0.35f);
                        OtherSide("XrayScreen", d * 0.6f, 1.3f);
                        if (Kind == RoomKind.Ortho)
                        {
                            Side("Braces", d * 0.3f, 1.5f);
                            Against('C', "WaitingChairs", half - 1f);
                        }
                        else
                        {
                            Against('C', "BigTooth", half - 0.6f);
                            Side("Painting_A", d * 0.25f, 1.4f);
                        }
                        Against('X', "FilingCabinet", -half + 0.35f);
                        OtherSide("Diploma", d * 0.2f, 1.6f);
                        break;
                    case RoomKind.Chiro:
                        Put("ChiroTable", d * 0.42f, half * 0.2f, 'C');
                        if (d > 7.5f) Put("ChiroTable", d * 0.75f, half * 0.2f, 'C');
                        OtherSide("Desk", d * 0.6f);
                        Side("Skeleton", d * 0.3f);
                        Side("Bookshelf", d * 0.62f);
                        Side("Painting_C", d * 0.4f, 1.4f);
                        OtherSide("Diploma", d * 0.35f, 1.6f);
                        Against('C', "WaitingChairs", half - 1f);
                        Plants(half);
                        break;
                    case RoomKind.Therapy:
                        Side("Sofa", d * 0.5f);
                        Put("CoffeeTable", d * 0.5f, FakeNorth ? -half + 1.7f : half - 1.7f, 'S');
                        Put("OfficeChair", d * 0.5f, FakeNorth ? 0.6f : -0.6f, FakeNorth ? 'S' : 'N');
                        OtherSide("Bookshelf", d * 0.65f);
                        Side("Painting_B", d * 0.5f, 1.45f);
                        OtherSide("Diploma", d * 0.35f, 1.6f);
                        Plants(half);
                        Against('X', "Desk", 0f);
                        break;
                    case RoomKind.GroupTherapy:
                        for (int i = 0; i < 7; i++)
                        {
                            float a = i * Mathf.PI * 2f / 7f;
                            char facing = Mathf.Abs(Mathf.Sin(a)) > 0.7f ? (a < Mathf.PI ? 'S' : 'N') : Mathf.Cos(a) > 0f ? 'C' : 'X';
                            Put("OfficeChair", d * 0.55f + Mathf.Cos(a) * 1.5f, Mathf.Sin(a) * 1.6f, facing);
                        }
                        Side("Whiteboard", d * 0.5f, 1.1f);
                        OtherSide("Painting_A", d * 0.5f, 1.4f);
                        Side("Bookshelf", d * 0.8f);
                        OtherSide("WaterCooler", d * 0.25f);
                        Plants(half);
                        break;
                    case RoomKind.PhysicalTherapy:
                        Put("ExamTable", d * 0.75f, half * 0.45f, 'C');
                        Put("ChiroTable", d * 0.75f, -half * 0.1f, 'C');
                        Side("Lockers", d * 0.4f);
                        OtherSide("Whiteboard", d * 0.5f, 1.1f);
                        Against('C', "WaitingChairs", half - 1f);
                        OtherSide("Skeleton", d * 0.3f);
                        break;
                    case RoomKind.Law:
                        Put("Desk", d * 0.62f, 0f, 'C');
                        Put("OfficeChair", d * 0.62f + 0.85f, 0f, 'C');
                        Put("OfficeChair", d * 0.62f - 1.0f, 0.45f, 'X');
                        Put("OfficeChair", d * 0.62f - 1.0f, -0.45f, 'X');
                        Side("Bookshelf", d * 0.45f);
                        Side("Bookshelf", d * 0.45f + 1.25f);
                        OtherSide("JusticeScales", d * 0.8f);
                        OtherSide("FilingCabinet", d * 0.4f);
                        OtherSide("FilingCabinet", d * 0.4f + 0.5f);
                        OtherSide("Diploma", d * 0.6f, 1.6f);
                        OtherSide("Diploma", d * 0.6f - 0.8f, 1.6f);
                        Plants(half);
                        break;
                    case RoomKind.LawReception:
                        Put("Reception", d * 0.62f, 0f, 'C');
                        Put("OfficeChair", d * 0.62f + 0.95f, 0f, 'C');
                        Side("Sofa", d * 0.2f);
                        OtherSide("WaitingChairs", d * 0.2f);
                        Side("Painting_C", d * 0.4f, 1.4f);
                        OtherSide("JusticeScales", d * 0.75f);
                        Plants(half);
                        break;
                    case RoomKind.Conference:
                        Put("ConferenceTable", d * 0.55f, 0f, 'C');
                        foreach (float v in new[] { -1f, 0f, 1f })
                        {
                            Put("OfficeChair", d * 0.55f - 1.0f, v, 'X');
                            Put("OfficeChair", d * 0.55f + 1.0f, v, 'C');
                        }
                        Side("Whiteboard", d * 0.55f, 1.1f);
                        OtherSide("WaterCooler", d * 0.3f);
                        OtherSide("Painting_B", d * 0.55f, 1.4f);
                        Plants(half);
                        break;
                    case RoomKind.Library:
                        for (float v = -half + 1.9f; v < half - 1.6f; v += 1.9f)
                            foreach (float u in new[] { d * 0.5f, d * 0.5f + 1.25f })
                                Put("Bookshelf", u, v, 'S');
                        Side("Bookshelf", d * 0.5f);
                        Side("Bookshelf", d * 0.5f + 1.25f);
                        OtherSide("Desk", d * 0.55f);
                        Against('C', "JusticeScales", half - 0.6f);
                        break;
                    case RoomKind.Surgery:
                        Put("SurgeryTable", d * 0.55f, 0f, 'C');
                        Prop(Parent, "SurgeryLamp", new Vector3(X(d * 0.55f), Y + CeilingHeight, Mid), Yaw('C'), false);
                        Put("IVStand", d * 0.55f + 1.4f, 0.7f, 'C');
                        Side("SinkCounter", d * 0.35f);
                        Side("MedCabinet", d * 0.6f);
                        OtherSide("XrayScreen", d * 0.5f, 1.3f);
                        OtherSide("StorageShelf", d * 0.75f);
                        Put("ScreenDivider", d * 0.22f, half * 0.6f, 'C');
                        break;
                    case RoomKind.Ward:
                        for (float v = -half + 1.0f; v < half - 0.6f; v += 2.1f)
                        {
                            Put("HospitalBed", d - 1.1f, v, 'C');
                            Put("IVStand", d - 0.5f, v + 0.75f, 'C');
                            Put("ScreenDivider", d - 1.2f, v + 1.05f, 'N');
                        }
                        Put("HospitalBed", d * 0.35f, half - 1.6f, 'C');
                        Against('C', "MedCabinet", -half + 0.7f);
                        OtherSide("SinkCounter", d * 0.4f);
                        break;
                    case RoomKind.EyeCare:
                        OtherSide("EyeChart", d * 0.35f, 1.2f);
                        Put("DentalChair", d * 0.34f, half * 0.45f, 'X');
                        Put("OfficeChair", d * 0.35f, -half * 0.45f, 'S');
                        Against('X', "Desk", half - 1.2f);
                        OtherSide("WaitingChairs", d * 0.72f);
                        Side("Bookshelf", d * 0.7f);
                        Plants(half);
                        break;
                    case RoomKind.Pediatrics:
                        Put("ToyTable", d * 0.35f, half * 0.3f, 'C');
                        Put("ExamTable", d * 0.7f, 0f, 'C');
                        Side("Sofa", d * 0.3f);
                        Side("Painting_A", d * 0.3f, 1.4f);
                        OtherSide("SinkCounter", d * 0.6f);
                        OtherSide("Painting_B", d * 0.3f, 1.4f);
                        Side("BigTooth", d * 0.6f);
                        break;
                    case RoomKind.Dermatology:
                    case RoomKind.Consult:
                        Put("ExamTable", d * 0.72f, half * 0.25f, 'C');
                        Put("ScreenDivider", d * 0.5f, half * 0.25f, 'C');
                        OtherSide("SinkCounter", d * 0.7f);
                        Side("Desk", d * 0.35f);
                        OtherSide("EyeChart", d * 0.3f, 1.2f);
                        Side("Diploma", d * 0.35f, 1.6f);
                        Against('C', "WaitingChairs", -half + 1f);
                        if (Kind == RoomKind.Consult) Side("Skeleton", d * 0.6f);
                        Plants(half);
                        break;
                    case RoomKind.XRay:
                        Put("ExamTable", d * 0.5f, 0f, 'C');
                        Side("XrayScreen", d * 0.4f, 1.3f);
                        Side("XrayScreen", d * 0.4f + 1.2f, 1.3f);
                        Put("ScreenDivider", d * 0.26f, -half + 0.8f, 'C');
                        Side("FilingCabinet", d * 0.7f);
                        break;
                    case RoomKind.Restroom:
                        if (d < 4f)
                        {
                            Against('X', "Toilet", half - 0.7f);
                            Stall(Z1 - 1.4f);
                            Against('X', "Toilet", half - 2.1f);
                            Against('S', "BathSink", d * 0.5f);
                            break;
                        }
                        for (float u = d - 0.75f; u > 2.2f; u -= 1.4f)
                        {
                            if (!Against('S', "Toilet", u)) continue;
                            var r = Span(u - 0.73f, u - 0.67f, Z0, Z0 + 1.5f);
                            Blocked.Add(r);
                            Block(Parent, "Stall", r.xMin, r.xMax, r.yMin, r.yMax, Y + 0.15f, Y + 2.1f, StallWall);
                        }
                        for (int i = 0; i < 3; i++) Against('N', "BathSink", d * 0.3f + i * 0.9f);
                        break;
                    case RoomKind.Closet:
                        Against('X', "StorageShelf", 0f);
                        Side("StorageShelf", d * 0.5f);
                        OtherSide("StorageShelf", d * 0.5f + 1.6f);
                        Against('X', "BoxStack", -half + 0.8f);
                        OtherSide("FilingCabinet", d * 0.4f);
                        break;
                    case RoomKind.Lockers:
                        Against('X', "Lockers", half - 0.9f);
                        Against('X', "Lockers", half - 2.6f);
                        Against('X', "Bench", -half + 1.1f);
                        Against('S', "WaterCooler", d * 0.5f);
                        break;
                    case RoomKind.Lobby:                                  // main entrance, desk along the north wall
                        Put("Reception", d * 0.4f, half - (half > 3f ? 1.4f : 0.9f), 'S');
                        Put("OfficeChair", d * 0.4f, half - 0.42f, 'S');
                        Side("WaitingChairs", d * 0.8f);
                        OtherSide("WaitingChairs", d * 0.7f);
                        OtherSide("WaitingChairs", d * 0.42f);
                        OtherSide("Painting_A", d * 0.6f, 1.4f);
                        Side("Painting_C", d * 0.7f, 1.4f);
                        Plants(half);
                        Against('X', "Plant", -half + 0.35f);
                        OtherSide("WaterCooler", d * 0.22f);
                        break;
                    case RoomKind.Lounge:
                        Side("Sofa", d * 0.55f);
                        Put("CoffeeTable", d * 0.55f, half - 1.75f, 'S');
                        OtherSide("Sofa", d * 0.5f);
                        OtherSide("WaterCooler", d * 0.75f);
                        Side("Painting_B", d * 0.55f, 1.45f);
                        OtherSide("Painting_A", d * 0.5f, 1.45f);
                        Against('X', "Plant", half - 0.35f);
                        break;
                    case RoomKind.Entrance:
                        Side("WaitingChairs", d * 0.5f);
                        OtherSide("WaitingChairs", d * 0.5f);
                        Side("Painting_C", d * 0.5f, 1.4f);
                        Against('X', "Plant", half - 0.35f);
                        break;
                }
            }
        }
    }
}
