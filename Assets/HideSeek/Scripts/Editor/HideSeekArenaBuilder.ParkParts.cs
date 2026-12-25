using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Pieces for outdoor maps: curved roads and paths (ribbons), flat shapes, fences with gates, signs on posts,
    /// traffic lights, and a frame for building turned to any angle.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        // ------------------------------------------------------------------ curves

        /// <summary>A smooth line through points on the ground (x, z), sampled about every metre, measured along its length.</summary>
        private sealed class Curve
        {
            public readonly List<Vector2> P = new List<Vector2>();
            public readonly List<float> S = new List<float>();

            public Curve(Vector2[] control, float step = 1f, bool raw = false)
            {
                if (raw) { foreach (var p in control) Add(p); return; }
                for (int i = 0; i < control.Length - 1; i++)
                {
                    Vector2 p0 = control[Mathf.Max(i - 1, 0)], p1 = control[i], p2 = control[i + 1], p3 = control[Mathf.Min(i + 2, control.Length - 1)];
                    int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2) / step));
                    for (int k = i == 0 ? 0 : 1; k <= n; k++)
                    {
                        float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                        Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                    }
                }
            }

            private void Add(Vector2 p)
            {
                S.Add(P.Count == 0 ? 0f : S[S.Count - 1] + Vector2.Distance(P[P.Count - 1], p));
                P.Add(p);
            }

            public float Length => S[S.Count - 1];

            private int Span(float s)
            {
                int i = 0;
                while (i < S.Count - 2 && S[i + 1] < s) i++;
                return i;
            }

            public Vector2 At(float s)
            {
                s = Mathf.Clamp(s, 0f, Length);
                int i = Span(s);
                float t = Mathf.InverseLerp(S[i], S[i + 1], s);
                return Vector2.Lerp(P[i], P[i + 1], t);
            }

            public Vector2 Tangent(float s)
            {
                int i = Span(Mathf.Clamp(s, 0f, Length));
                return (P[i + 1] - P[i]).normalized;
            }

            /// <summary>Left of the direction of travel.</summary>
            public Vector2 Left(float s) { var t = Tangent(s); return new Vector2(-t.y, t.x); }

            public Vector3 World(float s, float offset, float y = 0f)
            {
                var p = At(s) + Left(s) * offset;
                return new Vector3(p.x, y, p.y);
            }

            public float Nearest(Vector2 q)
            {
                float best = float.MaxValue, at = 0f;
                for (int i = 0; i < P.Count - 1; i++)
                {
                    Vector2 a = P[i], ab = P[i + 1] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float d = (a + ab * t - q).sqrMagnitude;
                    if (d < best) { best = d; at = Mathf.Lerp(S[i], S[i + 1], t); }
                }
                return at;
            }

            public float Distance(Vector2 q) => Vector2.Distance(At(Nearest(q)), q);

            /// <summary>Arc lengths from s0 to s1: every sample in between, plus both ends.</summary>
            public List<float> Steps(float s0, float s1)
            {
                var list = new List<float> { s0 };
                for (int i = 0; i < S.Count; i++) if (S[i] > s0 + 0.05f && S[i] < s1 - 0.05f) list.Add(S[i]);
                list.Add(s1);
                return list;
            }
        }

        // ------------------------------------------------------------------ meshes made here

        private sealed class MeshMaker
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<int> _t = new List<int>();

            /// <summary>Quad a-b-c-d (in order round its edge), turned so it faces <paramref name="facing"/>.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f) { var x = b; b = d; d = x; }
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f) { var x = b; b = c; c = x; }
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            public GameObject Make(Transform parent, string name, Material material, bool collider, bool shadows = false)
            {
                var mesh = new Mesh { name = name, indexFormat = _v.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(_v);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (!shadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                return go;
            }
        }

        /// <summary>
        /// A band along a curve between two side offsets (left is positive), from arc length s0 to s1. Flat paint when
        /// <paramref name="y0"/> equals <paramref name="y1"/>; otherwise a raised strip with sides (kerbs, rims).
        /// </summary>
        private static GameObject Ribbon(Transform parent, string name, Curve c, float s0, float s1, float off0, float off1,
            float y0, float y1, Material material, bool collider)
        {
            if (s1 - s0 < 0.05f) return null;
            var m = new MeshMaker();
            var steps = c.Steps(s0, s1);
            bool raised = y1 - y0 > 0.001f;
            for (int i = 0; i < steps.Count - 1; i++)
            {
                float a = steps[i], b = steps[i + 1];
                Vector3 a0 = c.World(a, off0, y1), a1 = c.World(a, off1, y1), b0 = c.World(b, off0, y1), b1 = c.World(b, off1, y1);
                m.Quad(a0, a1, b1, b0, Vector3.up);
                if (!raised) continue;
                Vector3 down = Vector3.down * (y1 - y0);
                Vector3 side0 = new Vector3(c.Left(a).x, 0f, c.Left(a).y) * Mathf.Sign(off0 - off1);
                m.Quad(a0, b0, b0 + down, a0 + down, side0);
                m.Quad(a1, b1, b1 + down, a1 + down, -side0);
            }
            if (raised)
            {
                foreach (float s in new[] { s0, s1 })
                {
                    Vector3 p0 = c.World(s, off0, y1), p1 = c.World(s, off1, y1), down = Vector3.down * (y1 - y0);
                    var t = c.Tangent(s);
                    m.Quad(p0, p1, p1 + down, p0 + down, new Vector3(t.x, 0f, t.y) * (s == s0 ? -1f : 1f));
                }
            }
            return m.Make(parent, name, material, collider);
        }

        /// <summary>A flat shape on the ground from its outline (x, z), any simple polygon. No collider.</summary>
        private static GameObject Shape(Transform parent, string name, IList<Vector2> outline, float y, Material material)
        {
            var pts = new List<Vector2>(outline);
            float area = 0f;
            for (int i = 0; i < pts.Count; i++) { var a = pts[i]; var b = pts[(i + 1) % pts.Count]; area += a.x * b.y - b.x * a.y; }
            if (area < 0f) pts.Reverse();
            var m = new MeshMaker();
            var idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    Vector2 a = pts[idx[(k + idx.Count - 1) % idx.Count]], b = pts[idx[k]], c = pts[idx[(k + 1) % idx.Count]];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 0f) continue;   // reflex corner
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        var p = pts[j];
                        if (p == a || p == b || p == c) continue;
                        if (InTriangle(p, a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    m.Tri(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(c.x, y, c.y), Vector3.up);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3)
            {
                Vector2 a = pts[idx[0]], b = pts[idx[1]], c = pts[idx[2]];
                m.Tri(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(c.x, y, c.y), Vector3.up);
            }
            return m.Make(parent, name, material, false);
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        private static List<Vector2> Ellipse(Vector2 centre, float rx, float rz, int n = 48, float wobble = 0f, int seed = 1)
        {
            var random = new System.Random(seed);
            var list = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, k = 1f + wobble * ((float)random.NextDouble() - 0.5f);
                list.Add(centre + new Vector2(Mathf.Cos(a) * rx * k, Mathf.Sin(a) * rz * k));
            }
            return list;
        }

        /// <summary>A thin turned rectangle of paint (lane marks, crossings). No collider.</summary>
        private static void Stripe(Transform parent, string name, Vector3 centre, Vector2 tangent, float length, float width, float top, Material material)
        {
            float yaw = Mathf.Atan2(tangent.x, tangent.y) * Mathf.Rad2Deg;
            var go = Box(parent, name, new Vector3(centre.x, top - 0.005f, centre.z), new Vector3(width, 0.01f, length), yaw, material);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        // ------------------------------------------------------------------ fences and gates

        /// <summary>Yaw that turns local +X along <paramref name="dir"/> (x, z).</summary>
        private static float YawAlongX(Vector3 dir) => -Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;

        /// <summary>Fence panels (2 m each, stretched to fit) from a to b, with one collider for the run.</summary>
        private static void FenceRun(Transform parent, Vector3 a, Vector3 b, string prop, float height)
        {
            var d = b - a;
            d.y = 0f;
            float length = d.magnitude;
            if (length < 0.1f) return;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 2f));
            float stretch = length / (2f * n), yaw = YawAlongX(d);
            var dir = d / length;
            for (int i = 0; i < n; i++)
            {
                Prop(parent, prop, a + dir * (stretch * 2f * (i + 0.5f)), yaw, false, new Vector3(stretch, 1f, 1f));
            }
            var wall = new GameObject(prop + "_Collider");
            wall.transform.SetParent(parent, false);
            wall.transform.SetPositionAndRotation((a + b) * 0.5f + Vector3.up * height * 0.5f, Quaternion.Euler(0f, yaw, 0f));
            wall.AddComponent<BoxCollider>().size = new Vector3(length, height, 0.14f);
            GameObjectUtility.SetStaticEditorFlags(wall, StaticEditorFlags.BatchingStatic);
        }

        private static bool s_gateFlip;
        private static bool s_gateFlipKnown;

        /// <summary>One gate leaf on a hinge at <paramref name="hinge"/>, running 1.16 m along local +X. The game's door, wearing a fence prop.</summary>
        private static HingedInteractable GateLeaf(Transform parent, string name, Vector3 hinge, float yaw, string prop, float height)
        {
            if (!s_gateFlipKnown) { s_gateFlip = PropBounds("GateIron").center.x < 0f; s_gateFlipKnown = true; }
            var door = Door(parent, name, hinge, yaw, s_gateMaterial, height);
            var pivot = Hinge(door);
            Object.DestroyImmediate(pivot.GetComponentInChildren<MeshRenderer>());
            var look = new GameObject(prop);
            look.transform.SetParent(pivot, false);
            if (s_gateFlip) look.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            look.transform.localPosition = look.transform.localRotation * PropPivot(prop);      // the gate is drawn from its hinge
            var leaf = PropMesh(prop);
            look.AddComponent<MeshFilter>().sharedMesh = leaf;
            look.AddComponent<MeshRenderer>().sharedMaterial = PropMaterialFor(leaf);
            return door;
        }

        /// <summary>Two leaves meeting in the middle of a 2.4 m opening from a to b.</summary>
        private static void GatePair(Transform parent, string name, Vector3 a, Vector3 b, string prop, float height)
        {
            var dir = (b - a);
            dir.y = 0f;
            dir.Normalize();
            float yaw = YawAlongX(dir);
            var left = GateLeaf(parent, name + "_L", a + dir * 0.02f, yaw, prop, height);
            var right = GateLeaf(parent, name + "_R", b - dir * 0.02f, yaw + 180f, prop, height);
            Set(left, "_partner", right);
            Set(right, "_partner", left);
            var reach = left.GetComponentInChildren<BoxCollider>();
            reach.center = new Vector3(0.03f, 0f, 0f);
            reach.size = new Vector3(1.06f, 1f, 1f);
        }

        private struct FenceGate
        {
            public float At;          // distance along the fence line
            public bool Double;
            public string Prop;
        }

        private static FenceGate GateOn(float at, string prop, bool pair = false) => new FenceGate { At = at, Prop = prop, Double = pair };

        /// <summary>A fence along a line of points, with gates at distances along it.</summary>
        private static void FenceLine(Transform parent, string name, IList<Vector3> points, string prop, float height, params FenceGate[] gates)
        {
            var group = Group(parent, name);
            var gaps = new List<Vector2>();
            foreach (var g in gates) { float w = g.Double ? 2.4f : 1.2f; gaps.Add(new Vector2(g.At - w * 0.5f, g.At + w * 0.5f)); }
            float run = 0f;
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                float length = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z));
                float cursor = 0f;
                var cuts = new List<Vector2>();
                foreach (var gap in gaps)
                    if (gap.y > run && gap.x < run + length) cuts.Add(new Vector2(Mathf.Max(0f, gap.x - run), Mathf.Min(length, gap.y - run)));
                cuts.Sort((p, q) => p.x.CompareTo(q.x));
                Vector3 P(float d) => Vector3.Lerp(a, b, d / length);
                foreach (var cut in cuts)
                {
                    FenceRun(group, P(cursor), P(cut.x), prop, height);
                    cursor = cut.y;
                }
                FenceRun(group, P(cursor), P(length), prop, height);
                run += length;
            }
            int number = 0;
            foreach (var g in gates)
            {
                float w = g.Double ? 2.4f : 1.2f;
                Vector3 a = PointAlong(points, g.At - w * 0.5f), b = PointAlong(points, g.At + w * 0.5f);
                number++;
                if (g.Double) GatePair(group, $"{name}_Gate_{number}", a, b, g.Prop, GateHeight(g.Prop));
                else GateLeaf(group, $"{name}_Gate_{number}", a + (b - a).normalized * 0.02f, YawAlongX(b - a), g.Prop, GateHeight(g.Prop));
            }
        }

        private static float GateHeight(string prop) => prop == "GatePicket" ? 1.0f : 1.9f;

        private static Vector3 PointAlong(IList<Vector3> points, float d)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                float length = Vector3.Distance(points[i], points[i + 1]);
                if (d <= length || i == points.Count - 2) return Vector3.Lerp(points[i], points[i + 1], Mathf.Clamp01(d / length));
                d -= length;
            }
            return points[points.Count - 1];
        }

        private static float LineLength(IList<Vector3> points)
        {
            float total = 0f;
            for (int i = 0; i < points.Count - 1; i++) total += Vector3.Distance(points[i], points[i + 1]);
            return total;
        }

        /// <summary>The four sides of a rectangle as one fence line, anticlockwise from its south-west corner.</summary>
        private static List<Vector3> RectLine(Rect r) => new List<Vector3>
        {
            new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMax),
            new Vector3(r.xMin, 0f, r.yMax), new Vector3(r.xMin, 0f, r.yMin),
        };

        // ------------------------------------------------------------------ signs and lights

        /// <summary>Text with no board, facing <paramref name="normal"/>. Local to <paramref name="parent"/>.</summary>
        private static void Label(Transform parent, string text, Vector3 localPosition, Vector3 localNormal, float width, float height, Color color)
        {
            var label = new GameObject("Label_" + text.Replace(" ", ""), typeof(RectTransform));
            label.transform.SetParent(parent, false);
            label.transform.localPosition = localPosition;
            label.transform.localRotation = Quaternion.LookRotation(-localNormal);
            var tmp = label.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            tmp.text = text;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.3f;
            tmp.fontSizeMax = 40f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
        }

        /// <summary>Stop sign at the ground point, its face looking along <paramref name="facing"/>.</summary>
        private static void StopSign(Transform parent, Vector3 at, Vector3 facing)
        {
            var sign = Prop(parent, "StopSign", at, Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg, false);
            var pole = sign.AddComponent<BoxCollider>();
            Vector3 origin = PropPivot("StopSign");
            pole.center = new Vector3(0f, 1.3f, 0f) - origin;
            pole.size = new Vector3(0.08f, 2.6f, 0.08f);
            Label(sign.transform, "STOP", new Vector3(0f, 2.3f, 0.04f) - origin, Vector3.forward, 0.6f, 0.3f, Color.white);
        }

        /// <summary>Two-way street name sign: <paramref name="alongX"/> on the blade running along local X.</summary>
        private static void StreetSign(Transform parent, Vector3 at, float yaw, string alongX, string alongZ)
        {
            var sign = Prop(parent, "StreetSign", at, yaw, false);
            var pole = sign.AddComponent<BoxCollider>();
            Vector3 origin = PropPivot("StreetSign");
            pole.center = new Vector3(0f, 1.6f, 0f) - origin;
            pole.size = new Vector3(0.1f, 3.2f, 0.1f);
            Color white = Color.white;
            Label(sign.transform, alongX, new Vector3(0f, 2.89f, 0.025f) - origin, Vector3.forward, 0.95f, 0.17f, white);
            Label(sign.transform, alongX, new Vector3(0f, 2.89f, -0.025f) - origin, Vector3.back, 0.95f, 0.17f, white);
            Label(sign.transform, alongZ, new Vector3(0.025f, 3.13f, 0f) - origin, Vector3.right, 0.95f, 0.17f, white);
            Label(sign.transform, alongZ, new Vector3(-0.025f, 3.13f, 0f) - origin, Vector3.left, 0.95f, 0.17f, white);
        }

        private static Material s_signalRed, s_signalAmber, s_signalGreen, s_signalOff;

        private static Material Glow(string name, Color color, float strength)
        {
            var m = Mat(name, color);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        /// <summary>
        /// Traffic light whose heads look along <paramref name="facing"/>, standing beside the road so its arm reaches
        /// over the lanes around <paramref name="laneMiddle"/>. Group 0 and 1 take turns.
        /// </summary>
        private static void TrafficLight(Transform parent, Vector3 laneMiddle, Vector3 facing, int group)
        {
            if (s_signalOff == null)
            {
                s_signalRed = Glow("SignalRed_Park_A", new Color(1f, 0.18f, 0.12f), 3f);
                s_signalAmber = Glow("SignalAmber_Park_A", new Color(1f, 0.7f, 0.1f), 3f);
                s_signalGreen = Glow("SignalGreen_Park_A", new Color(0.2f, 1f, 0.45f), 3f);
                s_signalOff = Mat("SignalOff_Park_A", new Color(0.12f, 0.12f, 0.13f));
            }
            float sx = PropBounds("TrafficLight").center.x >= 0f ? 1f : -1f;         // which way Blender's +X arm came in
            float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            // The model's arm points to the viewer's right. Mirrored, it reaches left from a pole on the kerb, over the lane.
            Vector3 arm = turn * Vector3.right;
            Vector3 foot = laneMiddle - arm * 3.6f, origin = PropPivot("TrafficLight");
            var pole = Prop(parent, "TrafficLight", foot, yaw, false, new Vector3(sx < 0f ? -1f : 1f, 1f, 1f));
            var post = new GameObject("TrafficLight_Post");                 // beside the mirrored model: colliders can't take negative scale
            post.transform.SetParent(parent, false);
            post.transform.SetPositionAndRotation(foot + Vector3.up * 2.8f, turn);
            post.AddComponent<BoxCollider>().size = new Vector3(0.3f, 5.6f, 0.3f);

            var red = new List<Renderer>(); var amber = new List<Renderer>(); var green = new List<Renderer>();
            void Head(float x, float y, float top)
            {
                float[] z = { top - 0.18f, top - 0.5f, top - 0.82f };
                for (int i = 0; i < 3; i++)
                {
                    var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    lamp.name = new[] { "Red", "Amber", "Green" }[i];
                    Object.DestroyImmediate(lamp.GetComponent<Collider>());
                    lamp.transform.SetParent(pole.transform, false);
                    lamp.transform.localPosition = new Vector3(sx * x, z[i], -y + 0.0f) - origin;
                    lamp.transform.localScale = new Vector3(0.22f, 0.22f, 0.04f);
                    var r = lamp.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.sharedMaterial = s_signalOff;
                    (i == 0 ? red : i == 1 ? amber : green).Add(r);
                }
            }
            Head(3.0f, -0.18f, 5.15f);
            Head(5.0f, -0.18f, 5.15f);
            Head(0f, -0.44f, 3.6f);
            var signal = pole.AddComponent<TrafficSignal>();
            SetInt(signal, "_group", group);
            SetArray(signal, "_red", red.ToArray());
            SetArray(signal, "_amber", amber.ToArray());
            SetArray(signal, "_green", green.ToArray());
            Set(signal, "_redOn", s_signalRed);
            Set(signal, "_amberOn", s_signalAmber);
            Set(signal, "_greenOn", s_signalGreen);
            Set(signal, "_off", s_signalOff);
        }

        // ------------------------------------------------------------------ a building at an angle

        /// <summary>
        /// Builds something turned to any angle with the square-on helpers: everything is made around
        /// <see cref="Offset"/>, far from the map (so hatch checks only see this frame's floors), then the whole group is
        /// turned and moved so local (0, 0) lands on the target.
        /// </summary>
        private sealed class Frame
        {
            public readonly Transform Root;
            public readonly Vector3 Offset;
            private readonly List<Rect> _hatches = new List<Rect>();

            public Frame(Transform parent, string name, Vector3 offset)
            {
                Root = Group(parent, name);
                Offset = offset;
            }

            public float X(float x) => Offset.x + x;
            public float Z(float z) => Offset.z + z;
            public Vector3 P(float x, float z, float y = 0f) => new Vector3(Offset.x + x, y, Offset.z + z);
            public Rect R(float x0, float x1, float z0, float z1) => Rect.MinMaxRect(Offset.x + x0, Offset.z + z0, Offset.x + x1, Offset.z + z1);
            public void Hatch(Rect worldRect) => _hatches.Add(worldRect);

            private Vector3 _target;
            private float _yaw;

            public void Place(Vector3 target, float yaw)
            {
                _target = target;
                _yaw = yaw;
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Root.SetPositionAndRotation(target - turn * Offset, turn);
            }

            /// <summary>Where a frame point ends up in the map (after <see cref="Place"/>).</summary>
            public Vector3 ToMap(Vector3 framePoint) => _target + Quaternion.Euler(0f, _yaw, 0f) * (framePoint - Offset);

            /// <summary>The map ground needs a hole under each hatch: the square-on box around the turned hatch.</summary>
            public IEnumerable<Rect> GroundHoles()
            {
                foreach (var h in _hatches)
                {
                    float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                    foreach (var corner in new[] { new Vector3(h.xMin, 0, h.yMin), new Vector3(h.xMax, 0, h.yMin), new Vector3(h.xMin, 0, h.yMax), new Vector3(h.xMax, 0, h.yMax) })
                    {
                        var p = ToMap(corner);
                        x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                    }
                    yield return Rect.MinMaxRect(x0 - 0.05f, z0 - 0.05f, x1 + 0.05f, z1 + 0.05f);
                }
            }
        }

        /// <summary>Thick hedge, or a fake one players can stand inside (it still blocks sight and swings).</summary>
        private static GameObject HedgeBlock(Transform parent, string name, Vector3 centre, Vector3 size, float yaw, Material material, bool fake)
        {
            var go = Box(parent, name, centre, size, yaw, material);
            if (fake)
            {
                go.layer = SecretWallLayer;
                SetInt(go.AddComponent<SecretWall>(), "_passableBy", 1 << PlayerLayer);
            }
            return go;
        }
    }
}
