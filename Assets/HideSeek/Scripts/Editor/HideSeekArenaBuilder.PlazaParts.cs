using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.HideSeek.EditorTools
{
    /// <summary>Building blocks for maps: walls with openings, phase-through walls, stairs, props and signs.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const float StoreyHeight = 3.4f;
        private const float CeilingHeight = 3.1f;

        private enum Opening { Door, GlassDouble, Gate, Window, Gap }

        private struct Hole
        {
            public Opening Kind;
            public float At, Width, Bottom, Top;
        }

        private static Hole DoorAt(float at) => new Hole { Kind = Opening.Door, At = at, Width = 1.2f, Top = DoorHeight };
        private static Hole GlassDoorsAt(float at) => new Hole { Kind = Opening.GlassDouble, At = at, Width = 2.4f, Top = DoorHeight };
        private static Hole GateAt(float at) => new Hole { Kind = Opening.Gate, At = at, Width = 2.4f, Top = DoorHeight };
        private static Hole WindowAt(float at, float width) => new Hole { Kind = Opening.Window, At = at, Width = width, Bottom = WindowSill, Top = WindowTop };
        private static Hole GapAt(float at, float width) => new Hole { Kind = Opening.Gap, At = at, Width = width, Top = 2.75f };

        private static Dictionary<string, Mesh> s_props;
        private static Material s_propMaterial, s_glass, s_doorMaterial, s_gateMaterial, s_veil;
        private static int s_doorNumber;

        /// <summary>
        /// A straight wall with openings. Runs along Z at x = <paramref name="fixedAt"/> (or along X at that z), from
        /// <paramref name="from"/> to <paramref name="to"/>. Doors, gates and glass are added unless <paramref name="shell"/>.
        /// </summary>
        private static void Wall(Transform parent, string name, bool alongZ, float fixedAt, float from, float to, float y,
            float thickness, Material material, IEnumerable<Hole> holes, bool shell = false, string doorPrefix = null, float height = CeilingHeight)
        {
            var sorted = new List<Hole>(holes ?? new Hole[0]);
            sorted.Sort((a, b) => a.At.CompareTo(b.At));
            float h = thickness * 0.5f, cursor = from;
            int part = 0;

            void Piece(float a, float b, float y0, float y1)
            {
                if (b - a < 0.01f || y1 - y0 < 0.01f) return;
                string pieceName = $"{name}_{part++}";
                if (alongZ) Block(parent, pieceName, fixedAt - h, fixedAt + h, a, b, y0, y1, material);
                else Block(parent, pieceName, a, b, fixedAt - h, fixedAt + h, y0, y1, material);
            }

            foreach (var hole in sorted)
            {
                float a = hole.At - hole.Width * 0.5f, b = hole.At + hole.Width * 0.5f;
                Piece(cursor, a, y, y + height);
                Piece(a, b, y, y + hole.Bottom);
                Piece(a, b, y + hole.Top, y + height);
                cursor = b;
                if (shell) continue;

                Vector3 At(float along) => alongZ ? new Vector3(fixedAt, y, along) : new Vector3(along, y, fixedAt);
                float yaw = alongZ ? -90f : 0f;
                string doorName = $"{doorPrefix ?? name}_Door_{s_doorNumber + 1:000}";
                switch (hole.Kind)
                {
                    case Opening.Door:
                        s_doorNumber++;
                        Handles(Door(parent, doorName, At(a + 0.02f), yaw, s_doorMaterial));
                        break;
                    case Opening.GlassDouble:
                    case Opening.Gate:
                        s_doorNumber++;
                        var material2 = hole.Kind == Opening.Gate ? s_gateMaterial : s_glass;
                        var left = Door(parent, doorName + "_L", At(a + 0.02f), yaw, material2);
                        var right = Door(parent, doorName + "_R", At(b - 0.02f), yaw + 180f, material2);
                        Set(left, "_partner", right);
                        Set(right, "_partner", left);
                        // Close the gap between the leaves for the use key: one collider reaches past the middle.
                        var reach = left.GetComponentInChildren<BoxCollider>();
                        reach.center = new Vector3(0.03f, 0f, 0f);
                        reach.size = new Vector3(1.06f, 1f, 1f);
                        foreach (var leaf in new[] { left, right })
                            if (hole.Kind == Opening.Gate) GateBars(leaf); else GlassFrame(leaf);
                        break;
                    case Opening.Window:
                        var size = new Vector3(hole.Width, hole.Top - hole.Bottom, 0.04f);
                        var pane = Box(parent, name + "_Glass", At(hole.At) + Vector3.up * (hole.Bottom + hole.Top) * 0.5f, size, alongZ ? 90f : 0f, s_glass);
                        pane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        MakeBreakable(pane);
                        break;
                }
            }
            Piece(cursor, to, y, y + height);
        }

        private static Transform Hinge(HingedInteractable door) => door.transform.Find("Hinge");

        private static GameObject Trim(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void Handles(HingedInteractable door)
        {
            foreach (float side in new[] { -0.06f, 0.06f })
                Trim(Hinge(door), "Handle", new Vector3(1.04f, 1.05f, side), new Vector3(0.14f, 0.04f, 0.04f), s_gateMaterial);
        }

        private static void GlassFrame(HingedInteractable door)
        {
            var hinge = Hinge(door);
            hinge.GetComponentInChildren<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            const float w = 1.16f, h = DoorHeight - 0.02f, t = 0.08f;
            Trim(hinge, "Frame", new Vector3(t / 2, h / 2, 0f), new Vector3(t, h, 0.08f), s_gateMaterial);
            Trim(hinge, "Frame", new Vector3(w - t / 2, h / 2, 0f), new Vector3(t, h, 0.08f), s_gateMaterial);
            Trim(hinge, "Frame", new Vector3(w / 2, t, 0f), new Vector3(w, 2 * t, 0.08f), s_gateMaterial);
            Trim(hinge, "Frame", new Vector3(w / 2, h - t / 2, 0f), new Vector3(w, t, 0.08f), s_gateMaterial);
            Trim(hinge, "Frame", new Vector3(w / 2, 1.05f, 0f), new Vector3(w, t, 0.1f), s_gateMaterial);
        }

        /// <summary>The solid panel becomes invisible (it still blocks players) and steel bars take its place.</summary>
        private static void GateBars(HingedInteractable door)
        {
            var hinge = Hinge(door);
            Object.DestroyImmediate(hinge.GetComponentInChildren<MeshRenderer>());
            const float w = 1.16f, h = DoorHeight - 0.02f;
            for (int i = 0; i < 8; i++)
                Trim(hinge, "Bar", new Vector3(0.03f + i * (w - 0.06f) / 7f, h / 2, 0f), new Vector3(0.04f, h, 0.04f), s_gateMaterial);
            foreach (float y in new[] { 0.12f, 1.1f, h - 0.06f })
                Trim(hinge, "Rail", new Vector3(w / 2, y, 0f), new Vector3(w, 0.08f, 0.06f), s_gateMaterial);
        }

        /// <summary>
        /// A wall only its room can see. Players walk through it. The painted face points at the room and, having no
        /// back, disappears for anyone standing behind it, apart from a faint tint that says "you are hidden".
        /// The collider still blocks bot sight, swings and the use key.
        /// </summary>
        private static void PhaseWall(Transform parent, string name, Vector3 faceCenter, Vector3 towardRoom, float width, float height, Material material)
        {
            var wall = new GameObject(name) { layer = SecretWallLayer };
            wall.transform.SetParent(parent, false);
            wall.transform.SetPositionAndRotation(faceCenter, Quaternion.LookRotation(-towardRoom));
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(width, height, 0.1f);
            box.center = new Vector3(0f, 0f, 0.05f);                    // behind the painted face
            SetInt(wall.AddComponent<SecretWall>(), "_passableBy", 1 << PlayerLayer);

            void Face(string faceName, float z, float yaw, Material faceMaterial)
            {
                var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                face.name = faceName;
                face.layer = SecretWallLayer;
                Object.DestroyImmediate(face.GetComponent<Collider>());
                face.transform.SetParent(wall.transform, false);
                face.transform.localPosition = new Vector3(0f, 0f, z);
                face.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                face.transform.localScale = new Vector3(width, height, 1f);
                var renderer = face.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = faceMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Face("RoomSide", 0f, 0f, material);
            Face("HiddenSide", 0.02f, 180f, s_veil);
        }

        /// <summary>
        /// Two flights with a landing between, one storey high. Starts at <paramref name="edge"/> (x) and goes in direction
        /// <paramref name="s"/>: 1.2 m of floor, 2.4 m of steps, 1.4 m landing. Up along the low-z half, back along the other.
        /// </summary>
        private static void Staircase(Transform parent, string name, float edge, float s, float z0, float z1, float y, Material steps, Material wall)
        {
            var group = Group(parent, name);
            float mid = (z0 + z1) * 0.5f;
            float X(float d) => edge + s * d;
            GameObject Slab(string n, float d0, float d1, float a, float b, float y0, float y1, Material m)
                => Block(group, n, Mathf.Min(X(d0), X(d1)), Mathf.Max(X(d0), X(d1)), a, b, y0, y1, m);

            const int count = 8;
            const float tread = 0.3f, rise = StoreyHeight / 16f;
            for (int i = 0; i < count; i++)
            {
                float up = y + rise * (i + 1), back = up + StoreyHeight * 0.5f;
                var a = Slab($"StepA_{i}", 1.2f + tread * i, 1.5f + tread * i, z0, mid - 0.06f, up - 0.32f, up, steps);
                var b = Slab($"StepB_{i}", 3.6f - tread * i, 3.3f - tread * i, mid + 0.06f, z1, back - 0.32f, back, steps);
                if (i == count - 1) continue;                           // the ramp below carries players over the rest
                Object.DestroyImmediate(a.GetComponent<Collider>());
                Object.DestroyImmediate(b.GetComponent<Collider>());
            }
            Slab("Landing", 3.6f, 5.05f, z0, z1, y + StoreyHeight * 0.5f - 0.2f, y + StoreyHeight * 0.5f, steps);
            Slab("Core", 1.2f, 3.6f, mid - 0.06f, mid + 0.06f, y, y + StoreyHeight, wall);

            // Smooth, invisible ramps touching the edge of every step: no camera bumps on the way up.
            void Ramp(string n, float d0, float y0, float d1, float y1, float za, float zb)
            {
                Vector3 p = new Vector3(X(d0), y0, (za + zb) * 0.5f), q = new Vector3(X(d1), y1, (za + zb) * 0.5f);
                var go = new GameObject(n);
                go.transform.SetParent(group, false);
                var rotation = Quaternion.LookRotation(q - p, Vector3.up);
                go.transform.SetPositionAndRotation((p + q) * 0.5f - rotation * Vector3.up * 0.1f, rotation);
                go.AddComponent<BoxCollider>().size = new Vector3(zb - za, 0.2f, (q - p).magnitude);
            }
            float half = StoreyHeight * 0.5f;
            Ramp("RampA", 0.9f, y, 3.3f, y + half, z0, mid - 0.06f);
            Ramp("RampB", 3.9f, y + half, 1.5f, y + StoreyHeight, mid + 0.06f, z1);
        }

        // ------------------------------------------------------------------ props and signs

        private static readonly HashSet<string> BoxShaped = new HashSet<string>
        {
            "Bookshelf", "MedCabinet", "FilingCabinet", "Lockers", "StorageShelf", "WaterCooler", "Skeleton", "Hedge", "Planter", "Plant",
            "JusticeScales", "OfficeChair", "BathSink", "ParkingStop", "IVStand",
            "Dumpster", "TrashCan", "RecycleBin", "NewsBox", "Mailbox", "PayStation", "ParkingMeter", "BankCounter", "ATM", "SafeDeposit", "CashCart", "Safe",
            "FireHydrant", "Bollard", "RoadBarrier", "GoldBars", "Rock", "RockSmall",
        };

        private static Mesh PropMesh(string name)
        {
            if (s_props == null)
            {
                s_props = new Dictionary<string, Mesh>();
                foreach (string set in new[] { "Medical", "Office", "Outdoor", "Street" })
                    foreach (var asset in AssetDatabase.LoadAllAssetsAtPath($"{Art}/Models/Props/PRP_{set}.fbx"))
                        if (asset is Mesh mesh) s_props[mesh.name] = mesh;
            }
            if (!s_props.TryGetValue("PRP_" + name, out var found)) throw new System.ArgumentException("No prop called " + name);
            return found;
        }

        private static GameObject Prop(Transform parent, string name, Vector3 position, float yaw, bool solid = true, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            var mesh = PropMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = PropMaterialFor(mesh);
            if (solid)
            {
                var shape = CollisionMeshFor(mesh);              // high-detail sets collide with their low-poly twin
                if (shape == null) shape = mesh;
                if (BoxShaped.Contains(name))
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = shape.bounds.center;
                    box.size = shape.bounds.size;
                }
                else go.AddComponent<MeshCollider>().sharedMesh = shape;
            }
            var flags = StaticEditorFlags.OccludeeStatic;
            if (BatchesStatically(mesh)) flags |= StaticEditorFlags.BatchingStatic;
            GameObjectUtility.SetStaticEditorFlags(go, flags);
            return go;
        }

        /// <summary>Text on a coloured board, facing <paramref name="normal"/>.</summary>
        private static void Sign(Transform parent, string text, Vector3 position, Vector3 normal, float width, float height, Material board, Color color)
        {
            var go = new GameObject("Sign_" + text.Replace(" ", ""));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-normal));
            Trim(go.transform, "Board", new Vector3(0f, 0f, -0.02f), new Vector3(width, height, 0.04f), board);
            var label = new GameObject("Text", typeof(RectTransform));
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            var tmp = label.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(width * 0.94f, height * 0.88f);
            tmp.text = text;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.5f;
            tmp.fontSizeMax = 60f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
        }

        /// <summary>Flat colour on the ground. No collider.</summary>
        private static void Paint(Transform parent, string name, float x0, float x1, float z0, float z1, float top, Material material)
        {
            var go = Block(parent, name, x0, x1, z0, z1, top - 0.02f, top, material);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material SeeThrough(string name, Color color, float smoothness)
        {
            var material = Mat(name, color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }
    }
}
