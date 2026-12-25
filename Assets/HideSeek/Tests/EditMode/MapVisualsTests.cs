using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.HideSeek.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.HideSeek.Tests
{
    /// <summary>
    /// Every map must have all ten picture features (Tools > Hide and Seek > Add Map Visuals To Open Scene). A new map
    /// scene in the Scenes folder is picked up by itself and fails here until it has them.
    /// </summary>
    public sealed class MapVisualsTests
    {
        private const string Scenes = "Assets/HideSeek/Scenes";

        private static IEnumerable<string> Maps() =>
            Directory.GetFiles(Scenes, "*.unity").Select(Path.GetFileNameWithoutExtension).Where(n => !n.EndsWith("MainMenu"));

        private Scene _scene, _before;

        private void Open(string map)
        {
            _before = SceneManager.GetActiveScene();
            _scene = EditorSceneManager.OpenScene($"{Scenes}/{map}.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(_scene);
        }

        [TearDown]
        public void Close()
        {
            if (!_scene.IsValid() || !_scene.isLoaded) return;
            SceneManager.SetActiveScene(_before);
            EditorSceneManager.CloseScene(_scene, true);
        }

        private List<T> All<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToList();

        [TestCaseSource(nameof(Maps))]
        public void MapHasAllTenFeatures(string map)
        {
            Open(map);
            var materials = All<MeshRenderer>().Where(r => r.gameObject.activeInHierarchy).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            var visuals = All<MapVisuals>().SingleOrDefault();
            Assert.IsNotNull(visuals, "no MapVisuals: run Add Map Visuals To Open Scene");
            var missing = new List<string>();
            void Need(bool there, string what) { if (!there) missing.Add(what); }

            Need(materials.Any(m => m.shader.name == "HideSeek/Toon Displaced" && m.GetFloat("_DisplaceAmount") > 0f), "1 displacement mapping");

            var foliage = All<FoliageField>().SingleOrDefault();
            var data = foliage == null ? null : new SerializedObject(foliage).FindProperty("_data").objectReferenceValue as FoliageData;
            Need(data != null && data.Density.Any(d => d > 0), "2 instanced foliage");

            var architecture = visuals.transform.Find("Architecture");
            Need(architecture != null && architecture.GetComponentsInChildren<MeshRenderer>().Count(r => r.name.StartsWith("Trim_")) >= 4, "3 procedural architecture");
            Need(materials.Count(m => m.HasProperty("_ProcVariation") && m.GetFloat("_ProcVariation") > 0f) >= 6, "4 procedural textures");

            Need(All<ReflectionProbe>().Count(p => p.customBakedTexture != null) >= 2, "5 image-based lighting: reflections");
            Need(visuals.AmbientValues == 27, "5 image-based lighting: ambient");
            Need(RenderSettings.skybox != null && RenderSettings.skybox.shader.name == "HideSeek/Sky", "5 image-based lighting: sky");

            Need(visuals.Sun != null && visuals.Sun.shadows == LightShadows.Soft, "6 soft shadows");

            var mirror = All<PlanarReflection>().SingleOrDefault();
            Need(mirror != null && new SerializedObject(mirror).FindProperty("_surfaces").arraySize >= 2, "7 planar reflection");

            Need(materials.Any(m => m.shader.name == "HideSeek/Water" && m.GetTexture("_FlowMap") != null), "8 flow map");
            Need(All<FlowParticles>().Count > 0, "8 particles on the flow map");

            Need(visuals.Shafts > 0f, "9 volumetric lighting");

            Need(All<Volume>().Any(v => v.sharedProfile != null && v.sharedProfile.TryGet(out Bloom bloom) && bloom.active && bloom.intensity.value > 0f), "10 bloom");
            Need(materials.Any(m => m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 1.35f), "10 emissive");
            foreach (var camera in All<Camera>().Where(c => c.targetTexture == null))
                Need(camera.GetComponent<UniversalAdditionalCameraData>() is { renderPostProcessing: true }, $"10 bloom is off on {camera.name}");
            Assert.IsEmpty(missing, "missing: " + string.Join("; ", missing));
        }

        [TestCaseSource(nameof(Maps))]
        public void VisualsNeverChangeTheGame(string map)
        {
            Open(map);
            var visuals = All<MapVisuals>().Single();
            Assert.IsEmpty(visuals.GetComponentsInChildren<Collider>(true), "decoration must not block or hide anyone");
        }

        [Test]
        public void RendererDrawsTheLightShafts()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var feature = renderer.rendererFeatures.OfType<VolumetricLightFeature>().SingleOrDefault();
            Assert.IsTrue(feature != null && feature.isActive);
            Assert.IsNotNull(new SerializedObject(feature).FindProperty("_shader").objectReferenceValue);
        }
    }
}
