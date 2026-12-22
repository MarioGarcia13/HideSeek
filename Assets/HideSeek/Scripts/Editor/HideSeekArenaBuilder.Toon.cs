using Game.HideSeek.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// The stylized look, one model at a time. Each styled model gets: the HideSeek/Toon material in place of its
    /// imported one (importer remap, so every copy in every scene changes at once), smoothed normals for the
    /// outline (ToonModelImport), and a ToonModel with its own profile on the shared character prefab.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string StylesPath = Art + "/Styles";
        private const string CharactersToonMaterialPath = Art + "/Materials/M_CharactersToon.mat";
        private const string CharactersMaterialPath = Art + "/Materials/M_Characters.mat";
        private const string PropsToonMaterialPath = Art + "/Materials/M_PropsToon.mat";
        private const string PropsMaterialPath = Art + "/Materials/M_Props.mat";
        private const string PropsProfilePath = StylesPath + "/ST_Props.asset";
        private const string WorldProfilePath = StylesPath + "/ST_World.asset";
        private const string OutlineFeatureName = "HideSeek Toon Outlines";
        private static readonly string[] RendererPaths = { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" };

        /// <summary>
        /// Prop sets drawn with M_PropsToon. Props are styled through that one shared material (written by ST_Props),
        /// not per object: hundreds of static copies must stay batched. Add a set when it is styled.
        /// </summary>
        private static readonly string[] ToonPropSets = { "Street", "Outdoor", "Office", "Medical" };

        /// <summary>
        /// Prop sets from the high-detail pass (ArtSource/Scripts/hd_props.py). Each has its own baked detail atlas, so
        /// its own material and profile; still one material for the whole set, so the SRP Batcher draws every copy together. Their
        /// colliders use PRP_&lt;Set&gt;_Collision.fbx, the low-poly shapes: collisions and physics cost stay as they were.
        /// </summary>
        private static readonly (string set, string material, string profile)[] DetailPropSets =
        {
            ("Street", Art + "/Materials/M_StreetToon.mat", StylesPath + "/ST_Street.asset"),
            ("Outdoor", Art + "/Materials/M_OutdoorToon.mat", StylesPath + "/ST_Outdoor.asset"),
            ("Office", Art + "/Materials/M_OfficeToon.mat", StylesPath + "/ST_Office.asset"),
            ("Medical", Art + "/Materials/M_MedicalToon.mat", StylesPath + "/ST_Medical.asset"),
        };

        /// <summary>Models in the toon look, with their profile. Add a row when the next model is styled.</summary>
        private static readonly (string model, string profile)[] ToonModels =
        {
            ("CHR_Hider", StylesPath + "/ST_Hider.asset"),
            ("CHR_Seeker", StylesPath + "/ST_Seeker.asset"),
        };

        [MenuItem("Tools/Hide and Seek/Apply Toon Look")]
        public static void ApplyToonLook()
        {
            var material = CharactersToonMaterial();
            bool defaults = false;
            foreach (var (model, profilePath) in ToonModels)
            {
                var profile = AssetDatabase.LoadAssetAtPath<ToonProfile>(profilePath);
                if (profile == null) { Debug.LogError($"[HideSeek] Missing {profilePath}."); continue; }
                // The material's own values (for copies without a ToonModel) come from the first model, the
                // reference standard; every other model differs only through its ToonModel.
                if (!defaults) { profile.Write(material); defaults = true; }
                RemapMaterial(model, material);
            }
            EditorUtility.SetDirty(material);
            EnsureOutlineFeature();
            var props = AssetDatabase.LoadAssetAtPath<ToonProfile>(PropsProfilePath);
            if (props != null) { PropsToonMaterial(); props.WriteStyledMaterials(); }
            for (int i = 0; i < DetailPropSets.Length; i++)
            {
                DetailPropMaterial(i);
                var setProfile = AssetDatabase.LoadAssetAtPath<ToonProfile>(DetailPropSets[i].profile);
                if (setProfile != null) setProfile.WriteStyledMaterials();
            }
            ApplyToonLookToMaps();
            AssetDatabase.SaveAssets();
            AddToonModelsToPrefab();
            Debug.Log("[HideSeek] Toon look applied. Run Add Toon Models In Open Scene on each map for the first-person arms.");
        }

        /// <summary>
        /// The first-person arms are separate copies of the character in each scene, and props are placed in the
        /// scene by the map builders: this brings both up to date without rebuilding the map.
        /// </summary>
        [MenuItem("Tools/Hide and Seek/Apply Toon Look In Open Scene")]
        public static void AddToonModelsInOpenScene()
        {
            int added = 0;
            foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include))
                if (AddToonModel(animator.gameObject)) added++;
            var lit = AssetDatabase.LoadAssetAtPath<Material>(PropsMaterialPath);
            var shared = PropsToonMaterial();
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                if (!filter.TryGetComponent(out MeshRenderer renderer) || !IsToonProp(filter.sharedMesh)) continue;
                var flags = GameObjectUtility.GetStaticEditorFlags(filter.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0 && !BatchesStatically(filter.sharedMesh))
                {
                    Undo.RecordObject(filter.gameObject, "Prop static flags");
                    GameObjectUtility.SetStaticEditorFlags(filter.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                    added++;
                }
                var want = ToonMaterialForProp(filter.sharedMesh);
                if (renderer.sharedMaterial == want || (renderer.sharedMaterial != lit && renderer.sharedMaterial != shared)) continue;
                Undo.RecordObject(renderer, "Toon prop");
                renderer.sharedMaterial = want;
                added++;
            }
            foreach (var collider in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include))
            {
                var shape = CollisionMeshFor(collider.sharedMesh);
                if (shape == null || shape == collider.sharedMesh) continue;
                Undo.RecordObject(collider, "Prop collision mesh");
                collider.sharedMesh = shape;
                added++;
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (added > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[HideSeek] {added} toon models and props updated in {scene.name}.");
        }

        /// <summary>Adds a ToonModel if this is a styled model that has none. True if one was added.</summary>
        private static bool AddToonModel(GameObject go)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            if (source == null || go.GetComponent<ToonModel>() != null) return false;
            foreach (var (model, profilePath) in ToonModels)
            {
                if (source.name != model || !AssetDatabase.GetAssetPath(source).EndsWith(model + ".fbx")) continue;
                var profile = AssetDatabase.LoadAssetAtPath<ToonProfile>(profilePath);
                if (profile == null) return false;
                Undo.AddComponent<ToonModel>(go).Profile = profile;
                return true;
            }
            return false;
        }

        private static void AddToonModelsToPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(CharacterPrefabPath);
            bool changed = false;
            foreach (var animator in root.GetComponentsInChildren<Animator>(true)) changed |= AddToonModel(animator.gameObject);
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, CharacterPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static Material CharactersToonMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(CharactersToonMaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find(ToonShaderIds.ShaderName)) { name = "M_CharactersToon" };
            var lit = AssetDatabase.LoadAssetAtPath<Material>(CharactersMaterialPath);
            if (lit != null) material.SetTexture("_BaseMap", lit.GetTexture("_BaseMap"));
            AssetDatabase.CreateAsset(material, CharactersToonMaterialPath);
            return material;
        }

        /// <summary>
        /// Adds a Render Objects feature to each renderer that draws every toon outline in one list after the opaques.
        /// URP would otherwise draw an object's outline straight after its body, switching shaders on every object,
        /// so the SRP Batcher could merge nothing (measured: 100 SetPass calls became 661 with 406 street props).
        /// </summary>
        [MenuItem("Tools/Hide and Seek/Add Toon Outline Feature")]
        public static void EnsureOutlineFeature()
        {
            foreach (string path in RendererPaths)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null) continue;
                bool present = false;
                foreach (var existing in data.rendererFeatures)
                    if (existing != null && existing.name == OutlineFeatureName) present = true;
                if (present) continue;

                var feature = ScriptableObject.CreateInstance<RenderObjects>();
                feature.name = OutlineFeatureName;
                feature.settings.passTag = OutlineFeatureName;
                feature.settings.Event = RenderPassEvent.AfterRenderingOpaques;
                feature.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
                feature.settings.filterSettings.LayerMask = ~0;
                feature.settings.filterSettings.PassNames = new[] { ToonShaderIds.OutlinePass };
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

                var serialized = new SerializedObject(data);
                var features = serialized.FindProperty("m_RendererFeatures");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                var map = serialized.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
                EditorUtility.SetDirty(data);
                Debug.Log($"[HideSeek] Added {OutlineFeatureName} to {path}.");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Walls, floors, ground, roads and backdrops: the one-colour materials the map builders make in
        /// Assets/HideSeek/Materials. Each is switched to the toon shader in place (it keeps its colour, its glow and
        /// every scene reference) and listed on ST_World, which writes the shared values onto all of them. See-through
        /// materials (glass, water, the hidden-side veil) stay on URP Lit. Run again after a map is rebuilt, since the
        /// builders make any new material on URP Lit.
        /// </summary>
        [MenuItem("Tools/Hide and Seek/Apply Toon Look To Maps")]
        public static void ApplyToonLookToMaps()
        {
            var world = AssetDatabase.LoadAssetAtPath<ToonProfile>(WorldProfilePath);
            if (world == null) { Debug.LogWarning($"[HideSeek] No {WorldProfilePath}, the maps keep URP Lit."); return; }
            var toon = Shader.Find(ToonShaderIds.ShaderName);
            var styled = new System.Collections.Generic.List<Material>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "/Materials" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material.shader != toon)
                {
                    bool seeThrough = material.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.AlphaTest + 50
                                      || (material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0.5f);
                    if (seeThrough) continue;
                    // Same property names as URP Lit, so the colour and the glow carry over. The toon shader always
                    // adds the emission colour, so lamps and signals glow without Lit's _EMISSION keyword.
                    material.shader = toon;
                    material.shaderKeywords = new string[0];
                    material.renderQueue = -1;
                    EditorUtility.SetDirty(material);
                }
                // Brick, plaster, tile and the other surface families have their own profiles (ApplyMapSurfaceDetail).
                if (MapSurfaceOf(material) < 0) styled.Add(material);
            }
            var serialized = new SerializedObject(world);
            var list = serialized.FindProperty("_styledMaterials");
            list.arraySize = styled.Count;
            for (int i = 0; i < styled.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = styled[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            world.WriteStyledMaterials();
            EditorUtility.SetDirty(world);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] {styled.Count} map materials use the toon look.");
        }

        /// <summary>The material a prop mesh is drawn with: the toon one once its set is styled.</summary>
        private static Material PropMaterialFor(Mesh mesh) => IsToonProp(mesh) ? ToonMaterialForProp(mesh) : s_propMaterial;

        /// <summary>The set's own material for a high-detail prop set, M_PropsToon for the others.</summary>
        private static Material ToonMaterialForProp(Mesh mesh)
        {
            string path = AssetDatabase.GetAssetPath(mesh);
            for (int i = 0; i < DetailPropSets.Length; i++)
                if (path.EndsWith($"/PRP_{DetailPropSets[i].set}.fbx")) return DetailPropMaterial(i);
            return PropsToonMaterial();
        }

        /// <summary>
        /// Static batching merges copies at full detail, so Unity never switches a batched prop to a lower Mesh LOD,
        /// and it keeps a merged copy of every one in memory. High-detail props stay out of it.
        /// </summary>
        private static bool BatchesStatically(Mesh mesh) => mesh == null || mesh.lodCount <= 1;

        private static Material DetailPropMaterial(int set)
        {
            var (name, path, _) = DetailPropSets[set];
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(ToonShaderIds.ShaderName)) { name = $"M_{name}Toon", enableInstancing = false };
            var lit = AssetDatabase.LoadAssetAtPath<Material>(PropsMaterialPath);
            if (lit != null) material.SetTexture("_BaseMap", lit.GetTexture("_BaseMap"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>The low-poly twin a high-detail prop collides with (PRP_X_Collision), or null for other meshes.</summary>
        private static Mesh CollisionMeshFor(Mesh mesh)
        {
            if (mesh == null) return null;
            string path = AssetDatabase.GetAssetPath(mesh);
            foreach (var (set, _, _) in DetailPropSets)
            {
                if (!path.EndsWith($"/PRP_{set}.fbx")) continue;
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath($"{Art}/Models/Props/PRP_{set}_Collision.fbx"))
                    if (asset is Mesh shape && shape.name == mesh.name + "_Collision") return shape;
                return null;
            }
            return null;
        }

        private static bool IsToonProp(Mesh mesh)
        {
            if (mesh == null) return false;
            string path = AssetDatabase.GetAssetPath(mesh);
            foreach (string set in ToonPropSets)
                if (path.EndsWith($"/PRP_{set}.fbx")) return true;
            return false;
        }

        private static Material PropsToonMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(PropsToonMaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find(ToonShaderIds.ShaderName)) { name = "M_PropsToon", enableInstancing = false };
            var lit = AssetDatabase.LoadAssetAtPath<Material>(PropsMaterialPath);
            if (lit != null) material.SetTexture("_BaseMap", lit.GetTexture("_BaseMap"));
            AssetDatabase.CreateAsset(material, PropsToonMaterialPath);
            return material;
        }

        private static void RemapMaterial(string model, Material material)
        {
            string path = $"{Art}/Models/Characters/{model}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            foreach (var entry in importer.GetExternalObjectMap())
            {
                if (entry.Key.type != typeof(Material) || entry.Value == material) continue;
                importer.RemoveRemap(entry.Key);
                importer.AddRemap(entry.Key, material);
            }
            importer.SaveAndReimport();
        }
    }
}
