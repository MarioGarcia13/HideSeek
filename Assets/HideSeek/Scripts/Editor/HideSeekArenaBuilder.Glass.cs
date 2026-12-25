using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Breakable windows: every window pane can be smashed with a swing, and the opening is big enough to climb through
    /// (sill 0.6 m, top 2.65 m: jump while holding forward and you land on the sill).
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const float WindowSill = 0.6f;
        private const float WindowTop = 2.65f;
        private const float OldWindowSill = 0.9f;
        private const float OldWindowTop = 2.4f;
        private const string ShardMaterialPath = Root + "/Feedback/Shard_Glass_A.mat";

        [MenuItem("Tools/Hide and Seek/Make Windows Breakable In Open Scene")]
        public static void MakeWindowsBreakableMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            string report = MakeWindowsBreakable();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[HideSeek] " + report);
        }

        /// <summary>Patches the open scene in place. Safe to run again: done windows are left as they are.</summary>
        public static string MakeWindowsBreakable()
        {
            SoundLibraryAddGlass();
            var panes = FindWindowPanes();
            int resized = 0, skipped = 0;
            foreach (var pane in panes)
            {
                if (WidenWindow(pane)) resized++;
                else if (!IsWideWindow(pane)) skipped++;
                MakeBreakable(pane);
            }
            if (panes.Count > 0) AddGlassShards();
            return $"Windows: {panes.Count} panes breakable, {resized} openings enlarged, {skipped} left as they were (pieces not found).";
        }

        /// <summary>Window panes are the boxes named *_Glass that the plaza walls put in their window holes.</summary>
        private static List<GameObject> FindWindowPanes()
        {
            var panes = new List<GameObject>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                if (r.name.EndsWith("_Glass") && r.GetComponent<BoxCollider>() != null) panes.Add(r.gameObject);
            return panes;
        }

        private static void MakeBreakable(GameObject pane)
        {
            var glass = pane.GetComponent<BreakableGlass>();
            if (glass == null) glass = pane.AddComponent<BreakableGlass>();
            Set(glass, "_renderer", pane.GetComponent<MeshRenderer>());
            Set(glass, "_collider", pane.GetComponent<BoxCollider>());
            // It switches off when broken, so it must not be baked into a static batch.
            GameObjectUtility.SetStaticEditorFlags(pane, 0);
        }

        private static bool IsWideWindow(GameObject pane) => Mathf.Abs(pane.GetComponent<BoxCollider>().bounds.size.y - (WindowTop - WindowSill)) < 0.02f;

        /// <summary>Lowers the sill and raises the lintel (both wall layers) and stretches the pane to fit.</summary>
        private static bool WidenWindow(GameObject pane)
        {
            Bounds p = pane.GetComponent<BoxCollider>().bounds;
            if (Mathf.Abs(p.size.y - (OldWindowTop - OldWindowSill)) > 0.02f) return false;
            bool alongZ = p.size.x < p.size.z;
            float floor = p.min.y - OldWindowSill;
            float a0 = alongZ ? p.min.z : p.min.x, a1 = alongZ ? p.max.z : p.max.x;
            float across = alongZ ? p.center.x : p.center.z;

            var sills = new List<Transform>();
            var lintels = new List<Transform>();
            foreach (var box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
            {
                if (box.gameObject == pane || box.isTrigger) continue;
                Bounds b = box.bounds;
                float b0 = alongZ ? b.min.z : b.min.x, b1 = alongZ ? b.max.z : b.max.x;
                float bc = alongZ ? b.center.x : b.center.z;
                if (Mathf.Abs(b0 - a0) > 0.03f || Mathf.Abs(b1 - a1) > 0.03f || Mathf.Abs(bc - across) > 0.35f) continue;
                if (Mathf.Abs(b.max.y - p.min.y) < 0.02f && b.min.y > floor - 0.02f) sills.Add(box.transform);
                else if (Mathf.Abs(b.min.y - p.max.y) < 0.02f) lintels.Add(box.transform);
            }
            if (sills.Count == 0 || lintels.Count == 0) return false;
            foreach (var t in sills) if (!Plain(t)) return false;
            foreach (var t in lintels) if (!Plain(t)) return false;

            foreach (var t in sills) Resize(t, floor, floor + WindowSill);
            foreach (var t in lintels) Resize(t, floor + WindowTop, t.GetComponent<BoxCollider>().bounds.max.y);
            Undo.RecordObject(pane.transform, "Widen window");
            pane.transform.position = new Vector3(p.center.x, floor + (WindowSill + WindowTop) * 0.5f, p.center.z);
            var scale = pane.transform.localScale;
            pane.transform.localScale = new Vector3(scale.x, WindowTop - WindowSill, scale.z);
            return true;
        }

        /// <summary>A scaled cube under unrotated, unscaled parents, so world sizes can be set directly.</summary>
        private static bool Plain(Transform t)
            => t.rotation == Quaternion.identity && (t.parent == null || (t.parent.lossyScale - Vector3.one).sqrMagnitude < 1e-6f);

        private static void Resize(Transform t, float y0, float y1)
        {
            Undo.RecordObject(t, "Widen window");
            var position = t.position;
            t.position = new Vector3(position.x, (y0 + y1) * 0.5f, position.z);
            var scale = t.localScale;
            t.localScale = new Vector3(scale.x, y1 - y0, scale.z);
        }

        private static void SoundLibraryAddGlass()
        {
            RefreshSounds();
        }

        /// <summary>One shared particle system for every pane, plus the link to the local player's swing and camera.</summary>
        private static void AddGlassShards()
        {
            var parent = GameObject.Find(FeedbackObject);
            var existing = Object.FindAnyObjectByType<GlassShards>(FindObjectsInactive.Include);
            GameObject go = existing != null ? existing.gameObject : new GameObject("GlassShards");
            if (existing == null && parent != null) go.transform.SetParent(parent.transform, false);
            var shards = Ensure<GlassShards>(go);

            var ps = Ensure<ParticleSystem>(go);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = 0f;
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.11f);
            main.startRotation3D = true;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.95f, 1f, 0.75f), new Color(0.6f, 0.85f, 0.95f, 0.5f));
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 900;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.collidesWith = LevelMask;
            collision.dampen = 0.6f;
            collision.bounce = 0.25f;
            collision.lifetimeLoss = 0f;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.sharedMaterial = ShardMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            Set(shards, "_shards", ps);
            MeleeAttack local = null;
            foreach (var melee in Object.FindObjectsByType<MeleeAttack>(FindObjectsInactive.Include))
                if (new SerializedObject(melee).FindProperty("_gate").objectReferenceValue != null) { local = melee; break; }
            Set(shards, "_localMelee", local);
            Set(shards, "_camera", Object.FindAnyObjectByType<CameraFeedback>(FindObjectsInactive.Include));
        }

        private static Material ShardMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ShardMaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);      // transparent, ordinary alpha blending
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_Cull", 0f);         // both sides of each shard
            material.SetColor("_BaseColor", Color.white);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, ShardMaterialPath);
            return material;
        }

        /// <summary>
        /// For each window: is there a spot where a standing player fits on the sill, with room on both sides?
        /// Returns how many pass and the windows with no such spot (furniture in the way).
        /// </summary>
        public static string CheckWindowClearance()
        {
            var report = new StringBuilder();
            int ok = 0, blocked = 0;
            foreach (var glass in Object.FindObjectsByType<BreakableGlass>(FindObjectsInactive.Include))
            {
                if (WindowPassable(glass)) ok++;
                else { blocked++; report.Append($"{glass.transform.parent.name}/{glass.name} at {glass.GetComponent<BoxCollider>().bounds.center:F1}; "); }
            }
            return $"{ok} windows passable, {blocked} blocked: {report}";
        }

        private static bool WindowPassable(BreakableGlass glass)
        {
            const float halfWidth = 0.405f + 0.02f, standing = 1.83f;
            // Read the pane's box first (a switched-off collider reports none), then switch it off for the test.
            var col = glass.GetComponent<BoxCollider>();
            Bounds p = col.bounds;
            bool was = col.enabled;
            col.enabled = false;
            Physics.SyncTransforms();
            bool alongZ = p.size.x < p.size.z;
            Vector3 along = alongZ ? Vector3.forward : Vector3.right, across = alongZ ? Vector3.right : Vector3.forward;
            float floor = p.min.y - WindowSill, length = alongZ ? p.size.z : p.size.x;
            var half = new Vector3(halfWidth, standing / 2, halfWidth);
            bool Clear(Vector3 feet) => !Physics.CheckBox(feet + Vector3.up * (standing / 2 + 0.02f), half, Quaternion.identity, LevelMask, QueryTriggerInteraction.Ignore);
            // A side is fine if the player can stand there, at sill height or (indoors) on the floor below it.
            bool Side(Vector3 onSill, float sign)
            {
                foreach (float d in new[] { 0.55f, 0.65f, 0.75f })
                {
                    Vector3 at = onSill + across * (sign * d);
                    if (Clear(at) || Clear(new Vector3(at.x, floor, at.z))) return true;
                }
                return false;
            }
            bool any = false;
            for (float s = -length / 2 + halfWidth; s <= length / 2 - halfWidth + 1e-3f && !any; s += 0.05f)
            {
                Vector3 c = p.center + along * s;
                var onSill = new Vector3(c.x, p.min.y, c.z);
                any = Clear(onSill) && Side(onSill, 1f) && Side(onSill, -1f);
            }
            col.enabled = was;
            return any;
        }

        /// <summary>
        /// For each window a player can't get through, slides the furniture standing in front of it along the wall,
        /// as little as possible, until there is a gap, without pushing it into anything else.
        /// </summary>
        public static string ClearBlockedWindows()
        {
            var report = new StringBuilder();
            foreach (var glass in Object.FindObjectsByType<BreakableGlass>(FindObjectsInactive.Include))
            {
                if (WindowPassable(glass)) continue;
                Bounds p = glass.GetComponent<BoxCollider>().bounds;
                bool alongZ = p.size.x < p.size.z;
                Vector3 along = alongZ ? Vector3.forward : Vector3.right;

                // Furniture: colliders in the 1.3 m in front of / behind the window that are not wall pieces or panes.
                var reach = alongZ ? new Vector3(1.3f, 0.9f, p.extents.z) : new Vector3(p.extents.x, 0.9f, 1.3f);
                var props = new List<Transform>();
                foreach (var c in Physics.OverlapBox(new Vector3(p.center.x, p.min.y - WindowSill + 0.95f, p.center.z), reach,
                             Quaternion.identity, LevelMask, QueryTriggerInteraction.Ignore))
                {
                    if (c.GetComponent<BreakableGlass>() != null || c.transform.parent == null) continue;
                    string group = c.transform.parent.name;
                    if (group == "OuterWalls" || group == "Bridge" || c.bounds.size.y > 2.5f) continue;
                    if (c.bounds.max.y < p.min.y - WindowSill + 0.1f) continue;     // floors and rugs
                    if (!props.Contains(c.transform)) props.Add(c.transform);
                }
                if (props.Count == 0) { report.Append($"{p.center:F1}: nothing to move; "); continue; }

                var start = new List<Vector3>();
                foreach (var t in props) start.Add(t.position);
                bool fixedIt = false;
                for (int step = 1; step <= 30 && !fixedIt; step++)
                {
                    foreach (float sign in new[] { 1f, -1f })
                    {
                        float d = sign * step * 0.05f;
                        for (int i = 0; i < props.Count; i++) props[i].position = start[i] + along * d;
                        Physics.SyncTransforms();
                        if (!Bumps(props) && WindowPassable(glass)) { fixedIt = true; report.Append($"{p.center:F1}: moved {props.Count} by {d:F2} m; "); break; }
                    }
                }
                for (int i = 0; i < props.Count; i++)
                {
                    Vector3 end = props[i].position;
                    props[i].position = start[i];
                    if (fixedIt) { Undo.RecordObject(props[i], "Clear window"); props[i].position = end; }
                }
                Physics.SyncTransforms();
                if (!fixedIt) report.Append($"{p.center:F1}: could not clear; ");
            }
            return report.Length == 0 ? "All windows already passable." : report.ToString();
        }

        /// <summary>Do these pieces of furniture overlap anything but each other and the floor under them?</summary>
        private static bool Bumps(List<Transform> props)
        {
            foreach (var t in props)
                foreach (var col in t.GetComponentsInChildren<Collider>())
                {
                    Bounds b = col.bounds;
                    foreach (var other in Physics.OverlapBox(b.center + Vector3.up * 0.03f, b.extents - Vector3.one * 0.03f, Quaternion.identity, LevelMask, QueryTriggerInteraction.Ignore))
                    {
                        if (other.transform.IsChildOf(t)) continue;
                        bool mine = false;
                        foreach (var p in props) if (other.transform.IsChildOf(p)) mine = true;
                        if (!mine) return true;
                    }
                }
            return false;
        }
    }
}
