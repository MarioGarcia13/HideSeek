using System.Collections.Generic;
using Game.HideSeek.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// The ten picture features every map has (Mario's standing rule): displacement, instanced foliage, procedural
    /// architecture, procedural textures, image-based lighting, soft shadows, planar reflection, flow map and particles,
    /// volumetric light, emissive and bloom. One step adds all of them to the open map, and every map builder ends with it.
    /// Everything it makes sits under "MapVisuals" and has no colliders, so the game plays exactly as before; running it
    /// again replaces the old set. A new map needs a <see cref="VisualPlan"/> in <see cref="PlanFor"/>.
    /// This file: the step itself, materials, light and bloom. Beside it: .Architecture, .Water and .Foliage.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string VisualsRoot = "MapVisuals";
        private const string ReflectionsPath = Art + "/Reflections";
        private const string VisualMeshes = Art + "/Models/Environment";
        private const string MapVolumePath = "Assets/Settings/MapVolumeProfile.asset";
        private const string MirrorRendererPath = "Assets/Settings/Reflection_Renderer.asset";
        private const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
        private const string DisplacedShaderName = "HideSeek/Toon Displaced";

        /// <summary>What the step needs to know about one map.</summary>
        private sealed class VisualPlan
        {
            public string Name;
            public Rect Area;                                    // where people walk
            public float Ground;                                 // height of the painted ground: puddles mirror on it
            public string Grass;                                 // material plants grow on
            public string Theme;                                 // Plaza, Park or Arena: which trim colours
            public Color Trim, Plinth;
            public readonly List<Facade> Facades = new List<Facade>();
            public readonly List<Bounds> Rooms = new List<Bounds>();    // indoor reflection probes, taken from the middle
            public readonly List<Bounds> Floors = new List<Bounds>();   // polished floors above the ground
        }

        private static VisualPlan PlanFor(string map)
        {
            var plan = new VisualPlan();
            switch (map)
            {
                case "MedicalPlaza":
                    plan.Name = map; plan.Theme = "Plaza"; plan.Area = PlazaArea; plan.Ground = 0.012f; plan.Grass = "Grass_Plaza_A";
                    plan.Trim = new Color(0.93f, 0.89f, 0.80f); plan.Plinth = new Color(0.55f, 0.53f, 0.51f);
                    foreach (var floors in new[] { WestFloors, EastFloors })
                        for (int k = 0; k < floors.Length; k++)
                        {
                            float y = k * StoreyHeight;
                            AddRect(plan, floors[k], y, k == 0 ? FacadeStyle.Building : FacadeStyle.Upper);
                            var c = floors[k].center;
                            // From the corridor, so the picture shows a room and not the inside of a wall.
                            plan.Rooms.Add(new Bounds(new Vector3(floors == WestFloors ? -19.65f : k == 0 ? 14.95f : 14.6f, y + 1.7f, c.y), new Vector3(floors[k].width, 3.2f, floors[k].height)));
                            if (k > 0) plan.Floors.Add(Top(floors[k], y));
                        }
                    AddLine(plan, new Vector2(Bridge.xMin, Bridge.yMax), new Vector2(Bridge.xMax, Bridge.yMax), 0f, FacadeStyle.Building);
                    AddLine(plan, new Vector2(Bridge.xMax, Bridge.yMin), new Vector2(Bridge.xMin, Bridge.yMin), 0f, FacadeStyle.Building);
                    AddInside(plan, PlazaArea, FacadeStyle.Boundary);
                    break;
                case "SpiralPark":
                    plan.Name = map; plan.Theme = "Park"; plan.Area = ParkArea; plan.Ground = 0.012f; plan.Grass = "Grass_Park_A";
                    plan.Trim = new Color(0.86f, 0.80f, 0.68f); plan.Plinth = new Color(0.56f, 0.54f, 0.50f);
                    // The bank is turned with its frame; corners in its own coordinates, clockwise seen from above.
                    var turn = Quaternion.Euler(0f, BankYaw, 0f);
                    Vector2 B(float x, float z) { var p = BankCorner + turn * new Vector3(x, 0f, z); return new Vector2(p.x, p.z); }
                    var bank = new[] { B(-26f, 0f), B(0f, 0f), B(0f, -17f), B(-8f, -17f), B(-8f, -8f), B(-26f, -8f) };
                    for (int i = 0; i < bank.Length; i++) AddLine(plan, bank[i], bank[(i + 1) % bank.Length], BankTop, FacadeStyle.Building);
                    var lobby = B(-12f, -3.6f);
                    plan.Rooms.Add(new Bounds(new Vector3(lobby.x, 1.8f, lobby.y), new Vector3(26f, 4f, 24f)));
                    AddRect(plan, Restroom, 0f, FacadeStyle.Building);
                    AddRect(plan, Ranger, 0f, FacadeStyle.Building);
                    AddInside(plan, ParkArea, FacadeStyle.Boundary);
                    break;
                case "Arena":
                    plan.Name = map; plan.Theme = "Arena"; plan.Area = Rect.MinMaxRect(-25f, -25f, 25f, 25f); plan.Ground = 0f; plan.Grass = "Grass_Arena_A";
                    plan.Trim = new Color(0.80f, 0.78f, 0.74f); plan.Plinth = new Color(0.46f, 0.47f, 0.50f);
                    AddRect(plan, Rect.MinMaxRect(2f, -23.5f, 13f, -15.5f), 0f, FacadeStyle.Building);
                    AddRect(plan, Rect.MinMaxRect(11f, 11f, 19f, 19f), 0f, FacadeStyle.Building);
                    AddInside(plan, plan.Area, FacadeStyle.Arcade);
                    plan.Rooms.Add(new Bounds(new Vector3(5.8f, 1.5f, -19.4f), new Vector3(11f, 3.2f, 8f)));
                    break;
                default:
                    return null;
            }
            return plan;
        }

        private static Bounds Top(Rect r, float y) => new Bounds(new Vector3(r.center.x, y - 0.1f, r.center.y), new Vector3(r.width, 0.2f, r.height));

        private static string OpenMap()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == "MedicalPlaza" || root.name == "SpiralPark" || root.name == "Arena") return root.name;
            return null;
        }

        [MenuItem("Tools/Hide and Seek/Add Map Visuals To Open Scene")]
        public static void AddMapVisualsToOpenScene()
        {
            string map = OpenMap();
            if (map == null) { Debug.LogError("[HideSeek] Open a map first. A new map also needs a VisualPlan in PlanFor."); return; }
            AddMapVisuals(map);
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Adds all ten features to the open scene. The last step of every map builder.</summary>
        private static void AddMapVisuals(string map)
        {
            var plan = PlanFor(map);
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == VisualsRoot) Object.DestroyImmediate(root);
            EnsureFolder(ReflectionsPath);
            PrepareVisualMaterials(plan);
            PrepareVisualRenderers();
            var visuals = new GameObject(VisualsRoot);
            Physics.SyncTransforms();

            BuildArchitecture(visuals.transform, plan);
            var mirrors = BuildWater(visuals.transform, plan);
            BuildGreenery(visuals.transform, plan);
            RoundNewBoxes(visuals.transform);
            SealDisplacedMeshes(plan);
            BuildFoliage(visuals.transform, plan, mirrors);
            BuildMirror(visuals, plan, mirrors);
            BuildMapLight(visuals, plan);
            BuildBloom(visuals.transform);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] {map}: map visuals added.");
        }

        // ------------------------------------------------------------------ materials

        /// <summary>Depth of the relief in metres, then variation, streaks, moss, puddles and reflection of each family.</summary>
        private static readonly Dictionary<string, float[]> FamilyVisuals = new Dictionary<string, float[]>
        {
            { "Brick", new[] { 0.022f, 0.8f, 0.5f, 0.2f, 0f, 0f } },     { "Plaster", new[] { 0.004f, 0.35f, 0f, 0f, 0f, 0f } },
            { "Tile", new[] { 0.006f, 0.25f, 0f, 0f, 0f, 0.8f } },       { "Wood", new[] { 0.008f, 0.6f, 0f, 0f, 0f, 0.7f } },
            { "WoodDoor", new[] { 0.006f, 0.4f, 0f, 0f, 0f, 0.4f } },    { "Carpet", new[] { 0.006f, 0.3f, 0f, 0f, 0f, 0f } },
            { "Concrete", new[] { 0.009f, 0.6f, 0.15f, 0f, 0f, 0f } },   { "Paving", new[] { 0.02f, 0.8f, 0f, 0.15f, 0.42f, 0.8f } },
            { "Asphalt", new[] { 0.008f, 0.8f, 0f, 0f, 0.45f, 0.8f } },  { "Grass", new[] { 0.03f, 1f, 0f, 0f, 0f, 0f } },
            { "Gravel", new[] { 0.022f, 0.7f, 0f, 0f, 0f, 0f } },        { "Sand", new[] { 0.015f, 0.5f, 0f, 0f, 0f, 0f } },
            { "Stone", new[] { 0.028f, 0.8f, 0.4f, 0.45f, 0f, 0f } },    { "Metal", new[] { 0f, 0.4f, 0f, 0f, 0f, 0.8f } },
            { "Roof", new[] { 0.025f, 0.8f, 0.3f, 0.3f, 0f, 0f } },      { "Hedge", new[] { 0.03f, 0.9f, 0f, 0f, 0f, 0f } },
        };

        /// <summary>Materials that differ from their family: outdoor walls weather, open ground holds puddles.</summary>
        private static readonly Dictionary<string, float[]> MaterialVisuals = new Dictionary<string, float[]>
        {
            { "Perimeter_Plaza_A", new[] { 0.01f, 0.9f, 0.8f, 0.4f, 0f, 0f } }, { "Perimeter_Park_A", new[] { 0.01f, 0.9f, 0.8f, 0.4f, 0f, 0f } },
            { "Wall_Arena_A", new[] { 0.006f, 0.8f, 0.7f, 0.2f, 0f, 0f } },     { "Tower_Arena_A", new[] { 0.006f, 0.8f, 0.6f, 0.2f, 0f, 0f } },
            { "HouseWall_Arena_A", new[] { 0.004f, 0.5f, 0.2f, 0f, 0f, 0f } },  { "BankWall_Park_A", new[] { 0.004f, 0.5f, 0.25f, 0f, 0f, 0f } },
            { "Ground_Plaza_A", new[] { 0.009f, 0.8f, 0f, 0.1f, 0.40f, 0.8f } }, { "Floor_Arena_A", new[] { 0.009f, 0.8f, 0f, 0f, 0.40f, 0.8f } },
            { "Terrace_Plaza_A", new[] { 0.015f, 0.8f, 0f, 0.1f, 0.36f, 0.7f } }, { "Lot_Park_A", new[] { 0.008f, 0.8f, 0f, 0f, 0.42f, 0.8f } },
        };

        /// <summary>Surfaces with a truly uneven shape: material, how far it is pushed out, metres between new points.</summary>
        private static readonly (string material, float amount, float spacing)[] DisplacedMaterials =
        {
            ("Hedge_Park_A", 0.075f, 0.055f), ("Stone_Park_A", 0.02f, 0.05f), ("Sand_Park_A", 0.03f, 0.07f),
            ("Hedge_Plaza_A", 0.06f, 0.05f), ("Stone_Plaza_A", 0.02f, 0.05f), ("Hedge_Arena_A", 0.06f, 0.05f), ("Stone_Arena_A", 0.02f, 0.05f),
        };

        /// <summary>
        /// Curved hedges and other generated shapes have hard corners, where displacement would push the faces apart and
        /// open cracks. Gives each a copy of its mesh that is smooth along curves and carries, at every corner, the one
        /// direction all faces meeting there move in (UV7). The colliders keep the plain mesh.
        /// </summary>
        private static void SealDisplacedMeshes(VisualPlan plan)
        {
            Object holder = null;
            string path = $"{VisualMeshes}/ENV_Displaced_{plan.Name}.asset";
            var todo = new List<(MeshFilter filter, Mesh source)>();
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (!filter.TryGetComponent(out MeshRenderer renderer) || renderer.sharedMaterial == null || renderer.sharedMaterial.shader.name != DisplacedShaderName) continue;
                var mesh = filter.sharedMesh;
                if (mesh == null || mesh.name.StartsWith("ENV_Box")) continue;
                if (AssetDatabase.GetAssetPath(mesh) == path) continue;                     // done in an earlier run
                if (filter.transform.rotation != Quaternion.identity) Debug.LogWarning($"[HideSeek] {filter.name} is turned: static batching would break its displacement.");
                todo.Add((filter, mesh));
            }
            foreach (var (filter, source) in todo)
            {
                if (holder == null)
                {
                    holder = AssetDatabase.LoadMainAssetAtPath(path);
                    if (holder == null) { holder = new Mesh { name = $"ENV_Displaced_{plan.Name}" }; AssetDatabase.CreateAsset(holder, path); }
                }
                var copy = Object.Instantiate(source);
                copy.name = source.name + "_Displaced";
                var v = copy.vertices;
                var n = copy.normals;
                var at = new Dictionary<Vector3Int, List<int>>();
                for (int i = 0; i < v.Length; i++)
                {
                    var key = Vector3Int.RoundToInt(v[i] * 1000f);
                    if (!at.TryGetValue(key, out var list)) at[key] = list = new List<int>();
                    list.Add(i);
                }
                var smooth = new Vector3[v.Length];
                var shared = new Vector3[v.Length];
                foreach (var list in at.Values)
                    foreach (int i in list)
                    {
                        // Each facing counted once, however many triangles have it.
                        var faces = new List<Vector3>();
                        foreach (int k in list) if (!faces.Exists(f => Vector3.Dot(f, n[k]) > 0.999f)) faces.Add(n[k]);
                        foreach (var f in faces) { shared[i] += f; if (Vector3.Dot(f, n[i]) > 0.75f) smooth[i] += f; }
                        smooth[i] = smooth[i].normalized;
                        shared[i] = shared[i].sqrMagnitude > 0.01f ? shared[i].normalized : n[i];
                    }
                copy.normals = smooth;
                copy.SetUVs(7, shared);
                AssetDatabase.AddObjectToAsset(copy, holder);
                filter.sharedMesh = copy;
            }
            if (holder != null) EditorUtility.SetDirty(holder);
        }

        /// <summary>True for both toon shaders: the plain one and the one with displacement.</summary>
        private static bool IsToonShader(Shader shader) => shader != null && (shader.name == ToonShaderIds.ShaderName || shader.name == DisplacedShaderName);

        private static void PrepareVisualMaterials(VisualPlan plan)
        {
            // Trim, plinth and the planting each map shares; the toon steps below give them their surface.
            Mat($"Trim_{plan.Theme}_A", plan.Trim);
            Mat($"Plinth_{plan.Theme}_A", plan.Plinth);
            if (plan.Theme != "Park")
            {
                Mat($"Hedge_{plan.Theme}_A", new Color(0.22f, 0.45f, 0.22f));
                Mat($"Stone_{plan.Theme}_A", new Color(0.72f, 0.70f, 0.66f));
            }
            else Mat("Stone_Park_B", new Color(0.72f, 0.70f, 0.66f));       // the pond's rim: separate faces, so not displaced
            if (plan.Theme == "Arena") Mat("Grass_Arena_A", new Color(0.43f, 0.62f, 0.32f));
            Mat("CityWindow_Plaza_A", new Color(0.30f, 0.38f, 0.50f));
            Mat("CityWindow_Plaza_B", new Color(1f, 0.86f, 0.60f)).SetColor("_EmissionColor", new Color(1.5f, 1.05f, 0.5f));
            Mat("Lamp_Plaza_A", new Color(1f, 0.97f, 0.85f)).SetColor("_EmissionColor", new Color(2.6f, 2.4f, 1.9f));
            ApplyToonLookToMaps();
            ApplyMapSurfaceDetail();

            var displaced = Shader.Find(DisplacedShaderName);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "/Materials" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!IsToonShader(material.shader)) continue;
                foreach (var (name, amount, spacing) in DisplacedMaterials)
                {
                    if (name != material.name) continue;
                    var keywords = material.shaderKeywords;
                    material.shader = displaced;
                    material.shaderKeywords = keywords;
                    material.SetFloat("_DisplaceAmount", amount);
                    material.SetFloat("_DisplaceSpacing", spacing);
                }
                int family = MapSurfaceOf(material);
                float[] v = null;
                if (!MaterialVisuals.TryGetValue(material.name, out v) && family >= 0) FamilyVisuals.TryGetValue(MapSurfaces[family].family, out v);
                if (v != null)
                {
                    material.SetFloat("_ReliefDepth", v[0]);
                    material.SetFloat("_ProcVariation", v[1]);
                    material.SetFloat("_ProcDirt", v[2]);
                    material.SetFloat("_ProcMoss", v[3]);
                    material.SetFloat("_Puddles", v[4]);
                    material.SetFloat("_Reflectivity", v[5]);
                }
                if (material.name == "CityWindow_Plaza_A") material.SetFloat("_Reflectivity", 0.6f);
                EditorUtility.SetDirty(material);
            }
            foreach (var (_, path, _) in DetailPropSets)
            {
                var props = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (props == null) continue;
                props.SetFloat("_Reflectivity", 0.45f);              // cars, steel and glass on the props mirror the map
                EditorUtility.SetDirty(props);
            }
            // Lamp heads, screens and signs in the props' palette light up enough to bloom.
            foreach (string set in new[] { "ST_Street", "ST_Outdoor", "ST_Office", "ST_Medical", "ST_Props" })
            {
                var profile = AssetDatabase.LoadAssetAtPath<ToonProfile>($"{StylesPath}/{set}.asset");
                if (profile == null) continue;
                var serialized = new SerializedObject(profile);
                serialized.FindProperty("_glowStrength").floatValue = 2f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                profile.WriteStyledMaterials();
                EditorUtility.SetDirty(profile);
            }
        }

        // ------------------------------------------------------------------ renderers

        /// <summary>Puts the light shafts on the PC renderer and makes the plain renderer the mirror camera uses.</summary>
        private static void PrepareVisualRenderers()
        {
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPaths[0]);
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath) == null)
            {
                AssetDatabase.CopyAsset(RendererPaths[0], MirrorRendererPath);
                var mirror = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath);
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(MirrorRendererPath))
                    if (sub is ScriptableRendererFeature) Object.DestroyImmediate(sub, true);
                var so = new SerializedObject(mirror);
                so.FindProperty("m_RendererFeatures").ClearArray();
                so.FindProperty("m_RendererFeatureMap").ClearArray();
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mirror);
            }
            bool has = false;
            foreach (var feature in pc.rendererFeatures) if (feature is VolumetricLightFeature) has = true;
            if (!has)
            {
                var feature = ScriptableObject.CreateInstance<VolumetricLightFeature>();
                feature.name = "HideSeek Light Shafts";
                var so = new SerializedObject(feature);
                so.FindProperty("_shader").objectReferenceValue = Shader.Find("Hidden/HideSeek/Volumetric");
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.AddObjectToAsset(feature, pc);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);
                var list = new SerializedObject(pc);
                var features = list.FindProperty("m_RendererFeatures");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                var ids = list.FindProperty("m_RendererFeatureMap");
                ids.arraySize++;
                ids.GetArrayElementAtIndex(ids.arraySize - 1).longValue = id;
                list.ApplyModifiedPropertiesWithoutUndo();
                pc.SetDirty();
                EditorUtility.SetDirty(pc);
            }
            var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath));
            var renderers = pipeline.FindProperty("m_RendererDataList");
            if (renderers.arraySize < 2)
            {
                renderers.arraySize = 2;
                renderers.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath);
                pipeline.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ light

        private static void BuildMapLight(GameObject visuals, VisualPlan plan)
        {
            Light sun = null;
            var lamps = new List<Object>();
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (light.type == LightType.Directional)
                {
                    sun = light;
                    light.shadows = LightShadows.Soft;
                    light.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
                }
                else if (light.type == LightType.Point)
                {
                    // MapVisuals turns shadows on for the lamps nearest the player.
                    light.shadows = LightShadows.None;
                    var extra = light.GetUniversalAdditionalLightData();
                    extra.softShadowQuality = SoftShadowQuality.Medium;
                    var tier = new SerializedObject(extra);
                    tier.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                    tier.ApplyModifiedPropertiesWithoutUndo();
                    lamps.Add(light);
                }
                EditorUtility.SetDirty(light);
            }
            var map = visuals.AddComponent<MapVisuals>();
            Set(map, "_sun", sun);
            SetArray(map, "_lamps", lamps.ToArray());

            var sky = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Sky_Map_A.mat");
            if (sky == null)
            {
                sky = new Material(Shader.Find("HideSeek/Sky"));
                AssetDatabase.CreateAsset(sky, Root + "/Materials/Sky_Map_A.mat");
            }
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Shader.SetGlobalVector("_HSSunDirection", -sun.transform.forward);

            // Photographs of the surroundings: one for outdoors, one for each room or storey.
            var probes = Group(visuals.transform, "ReflectionProbes");
            var a = plan.Area;
            Vector3 middle = new Vector3(a.center.x, 0f, a.center.y);
            Probe(probes, plan, 0, middle + Vector3.up * 7.5f, new Bounds(middle + Vector3.up * 12f, new Vector3(a.width + 8f, 36f, a.height + 8f)), 1, false, 1.5f);
            for (int i = 0; i < plan.Rooms.Count; i++)
            {
                var room = plan.Rooms[i];
                var box = room;
                if (plan.Theme == "Plaza") { box.center = new Vector3(i < 3 ? WestFloors[i].center.x : EastFloors[i - 3].center.x, box.center.y, box.center.z); }
                else if (plan.Theme == "Arena") box.center = new Vector3(7.5f, 1.5f, -19.5f);
                Probe(probes, plan, i + 1, room.center, box, 2, plan.Theme != "Park", 0.4f);
            }

            var ambient = AmbientFromSky(middle + Vector3.up * 9f);
            var list = new SerializedObject(map);
            var values = list.FindProperty("_ambient");
            values.arraySize = 27;
            for (int c = 0; c < 3; c++)
                for (int k = 0; k < 9; k++) values.GetArrayElementAtIndex(c * 9 + k).floatValue = ambient[c, k];
            list.ApplyModifiedPropertiesWithoutUndo();

            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (camera.targetTexture != null) continue;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;      // bloom
                EditorUtility.SetDirty(camera.gameObject);
            }
        }

        private static void Probe(Transform parent, VisualPlan plan, int number, Vector3 from, Bounds box, int importance, bool boxed, float blend)
        {
            var go = new GameObject(number == 0 ? "Probe_Outdoors" : $"Probe_Room_{number}");
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.center = box.center - from;
            probe.size = box.size;
            probe.importance = importance;
            probe.boxProjection = boxed;
            probe.blendDistance = blend;
            probe.resolution = 128;
            probe.hdr = true;
            probe.nearClipPlane = 0.1f;
            probe.farClipPlane = 400f;
            var so = new SerializedObject(probe);
            so.FindProperty("m_RenderDynamicObjects").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            string path = $"{ReflectionsPath}/R_{plan.Name}_{number}.exr";
            if (!Lightmapping.BakeReflectionProbe(probe, path)) Debug.LogError($"[HideSeek] Could not photograph {path}.");
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        /// <summary>
        /// Ambient light taken from the picture around the map: sky above, ground below, the brighter side towards the
        /// sun. Its overall brightness is brought to the three flat colours the maps were tuned with (sky, horizon and
        /// ground), so rooms and players look as bright as before; only its direction and tint come from the picture.
        /// </summary>
        private static SphericalHarmonicsL2 AmbientFromSky(Vector3 from)
        {
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, false);
            var go = new GameObject("AmbientCamera");
            go.transform.position = from;
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 600f;
            camera.allowHDR = true;
            camera.RenderToCubemap(cube);
            var picture = new SphericalHarmonicsL2();
            float total = 0f;
            for (int face = 0; face < 6; face++)
            {
                var pixels = cube.GetPixels((CubemapFace)face);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                        Vector3 d = face switch
                        {
                            0 => new Vector3(1f, -v, -u), 1 => new Vector3(-1f, -v, u), 2 => new Vector3(u, 1f, v),
                            3 => new Vector3(u, -1f, -v), 4 => new Vector3(u, -v, 1f), _ => new Vector3(-u, -v, -1f),
                        };
                        float weight = 4f / (size * size * Mathf.Pow(1f + u * u + v * v, 1.5f));
                        Color c = pixels[y * size + x];
                        // The sun itself already lights the map: leave its disc out.
                        c.r = Mathf.Min(c.r, 1.2f); c.g = Mathf.Min(c.g, 1.2f); c.b = Mathf.Min(c.b, 1.2f);
                        picture.AddDirectionalLight(d.normalized, c, weight / Mathf.PI * 0.5f);
                        total += weight;
                    }
            }
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(cube);

            var flat = new SphericalHarmonicsL2();
            var dirs = new List<Vector3>();
            for (int i = 0; i < 64; i++)
            {
                float yy = 1f - (i + 0.5f) / 32f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - yy * yy)), t = i * 2.399963f;
                dirs.Add(new Vector3(Mathf.Cos(t) * r, yy, Mathf.Sin(t) * r));
            }
            Color sky = RenderSettings.ambientSkyColor.linear, side = RenderSettings.ambientEquatorColor.linear, ground = RenderSettings.ambientGroundColor.linear;
            foreach (var d in dirs)
                flat.AddDirectionalLight(d, d.y > 0f ? Color.Lerp(side, sky, d.y) : Color.Lerp(side, ground, -d.y), 4f / 64f * 0.5f);

            float Bright(SphericalHarmonicsL2 sh)
            {
                var colors = new Color[dirs.Count];
                sh.Evaluate(dirs.ToArray(), colors);
                float sum = 0f;
                foreach (var c in colors) sum += c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                return sum / colors.Length;
            }
            float target = side.r * 0.2126f + side.g * 0.7152f + side.b * 0.0722f;
            target = (target * 2f + (sky.r * 0.2126f + sky.g * 0.7152f + sky.b * 0.0722f) + (ground.r * 0.2126f + ground.g * 0.7152f + ground.b * 0.0722f)) / 4f;
            picture *= target / Mathf.Max(Bright(picture), 1e-4f);
            flat *= target / Mathf.Max(Bright(flat), 1e-4f);
            return picture * 0.7f + flat * 0.3f;
        }

        // ------------------------------------------------------------------ bloom

        private static void BuildBloom(Transform visuals)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MapVolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, MapVolumePath);
            }
            T Effect<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T found)) return found;
                var made = profile.Add<T>(true);
                made.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(made, profile);
                return made;
            }
            // Only things that give light are brighter than white walls in full sun, so only they bloom.
            var bloom = Effect<Bloom>();
            bloom.threshold.Override(1.35f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.62f);
            bloom.clamp.Override(8f);
            bloom.tint.Override(Color.white);
            bloom.highQualityFiltering.Override(true);
            // The project's default profile also has these. The game never showed them, and the colours are tuned without.
            Effect<Tonemapping>().mode.Override(TonemappingMode.None);
            Effect<Vignette>().intensity.Override(0f);
            Effect<MotionBlur>().intensity.Override(0f);
            EditorUtility.SetDirty(profile);
            var go = new GameObject("Bloom");
            go.transform.SetParent(visuals, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        private static void BuildMirror(GameObject visuals, VisualPlan plan, List<(Bounds area, int priority)> waters)
        {
            var mirror = visuals.AddComponent<PlanarReflection>();
            var all = new List<(Bounds area, int priority)>(waters) { (Top(plan.Area, plan.Ground), 0) };
            foreach (var floor in plan.Floors) all.Add((floor, 0));
            var so = new SerializedObject(mirror);
            var list = so.FindProperty("_surfaces");
            list.arraySize = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Area").boundsValue = all[i].area;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Priority").intValue = all[i].priority;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
