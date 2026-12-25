using System;
using System.Collections.Generic;
using Game.HideSeek.Rendering;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Water with a flow map, and the particles that go with it: spray, mist, leaves carried by the same current, and
    /// pollen in the air. Medical Plaza's fountain and Spiral Park's pond keep their shapes; the Testing Grounds get a
    /// shallow pool under a wall spout, flat enough to walk through (no collider, nothing to hide behind).
    /// Flow maps come from ArtSource/Scripts/map_visuals.py.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private static readonly Vector2 PoolCentre = new Vector2(-12.5f, 22.3f);
        private const float FountainPool = 0.003f;        // the basin's water above the FountainWater object
        private const float PoolWidth = 11f, PoolDepth = 4f, PoolTop = 0.07f;

        /// <summary>Returns the water surfaces that mirror, for the reflection camera.</summary>
        private static List<(Bounds area, int priority)> BuildWater(Transform visuals, VisualPlan plan)
        {
            var root = Group(visuals, "Water");
            var mirrors = new List<(Bounds area, int priority)>();
            ImportWaterTextures();
            switch (plan.Theme)
            {
                case "Plaza":
                {
                    var fountain = Find("FountainWater");
                    var at = fountain.transform.position;
                    var area = new Vector4(at.x - 5.65f, at.z - 5.65f, 11.3f, 11.3f);
                    fountain.sharedMaterial = Water("Water_Fountain_A", "Fountain", area, 0.5f, 0.8f);
                    fountain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mirrors.Add((Mirror(at.x, at.z, 11.2f, 11.2f, at.y + FountainPool), 1));
                    Spray(root, at + Vector3.up * 3.7f, 0.12f, 2.1f, 90f);
                    Mist(root, at + Vector3.up * (FountainPool + 0.15f), 2.4f);
                    Drift(root, "Leaves", "Fountain", area, at.y + FountainPool + 0.012f, 0.4f, 26);
                    Pollen(root, new Vector3(-36f, 1.4f, 8f), new Vector3(9f, 2.4f, 26f), 50);
                    break;
                }
                case "Park":
                {
                    var pond = Find("Water");
                    var area = new Vector4(PondCentre.x - PondRx, PondCentre.y - PondRz, PondRx * 2f, PondRz * 2f);
                    pond.sharedMaterial = Water("Water_Pond_A", "Pond", area, 0.35f, 0.45f);
                    pond.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    foreach (var rim in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                        if (rim.name == "Rim" && rim.sharedMaterial.name == "Stone_Park_A") rim.sharedMaterial = MapMaterial("Stone_Park_B");
                    mirrors.Add((Mirror(PondCentre.x, PondCentre.y, PondRx * 2f, PondRz * 2f, 0.24f), 1));
                    Drift(root, "Leaves", "Pond", area, 0.252f, 0.3f, 40);
                    Pollen(root, new Vector3(PondCentre.x, 1.4f, PondCentre.y), new Vector3(24f, 2.4f, 18f), 60);
                    Pollen(root, new Vector3(GardenCentre.x, 1.6f, GardenCentre.y), new Vector3(20f, 2.6f, 20f), 50);
                    break;
                }
                default:
                {
                    BuildPool(root, plan);
                    var area = new Vector4(PoolCentre.x - PoolWidth * 0.5f, PoolCentre.y - PoolDepth * 0.5f, PoolWidth, PoolDepth);
                    mirrors.Add((Mirror(PoolCentre.x, PoolCentre.y, PoolWidth, PoolDepth, PoolTop), 1));
                    Mist(root, new Vector3(PoolCentre.x, PoolTop + 0.1f, PoolCentre.y + PoolDepth * 0.5f - 0.35f), 0.7f);
                    Drift(root, "Leaves", "Pool", area, PoolTop + 0.012f, 0.35f, 22);
                    Pollen(root, new Vector3(0f, 1.6f, 0f), new Vector3(44f, 2.6f, 44f), 90);
                    break;
                }
            }
            return mirrors;
        }

        private static Bounds Mirror(float x, float z, float width, float depth, float top) =>
            new Bounds(new Vector3(x, top - 0.05f, z), new Vector3(width, 0.1f, depth));

        private static MeshRenderer Find(string name)
        {
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                if (r.name == name) return r;
            throw new InvalidOperationException($"No {name} in this map.");
        }

        private static void BuildPool(Transform root, VisualPlan plan)
        {
            float x0 = PoolCentre.x - PoolWidth * 0.5f, x1 = x0 + PoolWidth, z0 = PoolCentre.y - PoolDepth * 0.5f, z1 = z0 + PoolDepth;
            var pool = Group(root, "Pool");
            var outline = new[] { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) };
            Shape(pool, "PoolBed", outline, 0.008f, MapMaterial("Plinth_Arena_A"));
            var material = Water("Water_Pool_A", "Pool", new Vector4(x0, z0, PoolWidth, PoolDepth), 0.12f, 0.6f);
            Shape(pool, "PoolWater", outline, PoolTop, material).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var stone = MapMaterial("Stone_Arena_A");
            const float t = 0.3f, h = 0.12f;
            Trim(pool, "Rim_South", new Vector3(PoolCentre.x, h * 0.5f, z0 - t * 0.5f), new Vector3(PoolWidth + t * 2f, h, t), stone);
            Trim(pool, "Rim_North", new Vector3(PoolCentre.x, h * 0.5f, z1 + t * 0.5f), new Vector3(PoolWidth + t * 2f, h, t), stone);
            Trim(pool, "Rim_West", new Vector3(x0 - t * 0.5f, h * 0.5f, PoolCentre.y), new Vector3(t, h, PoolDepth), stone);
            Trim(pool, "Rim_East", new Vector3(x1 + t * 0.5f, h * 0.5f, PoolCentre.y), new Vector3(t, h, PoolDepth), stone);

            // The spout in the wall behind, and the sheet of water falling from its lip.
            Trim(pool, "Spout", new Vector3(PoolCentre.x, 1.62f, 24.72f), new Vector3(1.5f, 0.16f, 0.6f), stone);
            Trim(pool, "SpoutBack", new Vector3(PoolCentre.x, 1.95f, 24.93f), new Vector3(1.8f, 0.9f, 0.16f), stone);
            var m = new MeshMaker();
            const int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                Vector3 At(int k, float side)
                {
                    float f = k / (float)steps, y = Mathf.Lerp(1.7f, PoolTop, f * f);
                    return new Vector3(PoolCentre.x + side * Mathf.Lerp(0.6f, 0.5f, f), y, 24.42f - 0.42f * f);
                }
                m.Quad(At(i, -1f), At(i, 1f), At(i + 1, 1f), At(i + 1, -1f), new Vector3(0f, 0.3f, -1f));
            }
            m.Make(pool, "SpoutWater", material, false).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ materials

        private static void ImportWaterTextures()
        {
            void Set(string name, Action<TextureImporter> change)
            {
                string path = $"{Art}/Textures/{name}.png";
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                change(importer);
                importer.SaveAndReimport();
            }
            Set("T_Water_Ripples_Normal", i => { i.textureType = TextureImporterType.NormalMap; i.wrapMode = TextureWrapMode.Repeat; i.anisoLevel = 4; });
            foreach (string water in new[] { "Pond", "Fountain", "Pool" })
                Set("T_Flow_" + water, i =>
                {
                    i.sRGBTexture = false; i.mipmapEnabled = false; i.isReadable = true; i.wrapMode = TextureWrapMode.Clamp;
                    i.textureCompression = TextureImporterCompression.Uncompressed;     // blocks would make the current jump
                });
            foreach (string part in new[] { "Drop", "Mote", "Leaf" })
                Set("T_Particle_" + part, i => { i.alphaIsTransparency = true; i.wrapMode = TextureWrapMode.Clamp; });
        }

        private static Texture2D ArtTexture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{name}.png");

        private static Material Water(string name, string flow, Vector4 area, float speed, float ripples)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HideSeek/Water"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_RippleMap", ArtTexture("T_Water_Ripples_Normal"));
            material.SetTexture("_FlowMap", ArtTexture("T_Flow_" + flow));
            material.SetVector("_FlowRect", area);
            material.SetFloat("_FlowSpeed", speed);
            material.SetFloat("_RippleStrength", ripples * 0.6f);
            material.SetFloat("_Depth", flow == "Pool" ? 0.25f : 0.7f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ParticleMaterial(string part, Color color)
        {
            string path = $"{Root}/Materials/Particle_{part}_A.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", ArtTexture("T_Particle_" + part));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------ particles

        private static ParticleSystem Particles(Transform parent, string name, Vector3 at, Material material, int most, float rate, float life, float size, float speed, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.maxParticles = most;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private static void FadeInAndOut(ParticleSystem system, float most)
        {
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(most, 0.2f), new GradientAlphaKey(most, 0.75f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
        }

        private static void Spray(Transform parent, Vector3 at, float radius, float speed, float rate)
        {
            var system = Particles(parent, "Spray", at, ParticleMaterial("Drop", new Color(0.9f, 0.98f, 1f, 0.75f)), 200, rate, 1.3f, 0.07f, speed, 0.8f);
            system.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 24f;
            shape.radius = radius;
            FadeInAndOut(system, 1f);
        }

        private static void Mist(Transform parent, Vector3 at, float radius)
        {
            var system = Particles(parent, "Mist", at, ParticleMaterial("Mote", new Color(1f, 1f, 1f, 0.16f)), 40, 9f, 3f, radius * 0.7f + 0.3f, 0.25f, -0.01f);
            system.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0.3f;
            FadeInAndOut(system, 1f);
        }

        /// <summary>Leaves lying flat on the water, carried by its flow map (FlowParticles).</summary>
        private static void Drift(Transform parent, string name, string water, Vector4 area, float height, float speed, int count)
        {
            var centre = new Vector3(area.x + area.z * 0.5f, height, area.y + area.w * 0.5f);
            var system = Particles(parent, name, centre, ParticleMaterial("Leaf", Color.white), count, count / 16f, 18f, 0.17f, 0f, 0f);
            var main = system.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.93f, 0.55f, 0.18f), new Color(0.62f, 0.70f, 0.24f));
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.radius = 1f;
            shape.scale = new Vector3(area.z * 0.42f, area.w * 0.42f, 1f);
            shape.radiusThickness = 0.75f;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            FadeInAndOut(system, 1f);
            var flow = system.gameObject.AddComponent<FlowParticles>();
            Set(flow, "_flow", ArtTexture("T_Flow_" + water));
            var so = new SerializedObject(flow);
            so.FindProperty("_area").vector4Value = area;
            so.FindProperty("_speed").floatValue = speed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Specks of pollen that catch the light, drifting over grass.</summary>
        private static void Pollen(Transform parent, Vector3 at, Vector3 size, int count)
        {
            var system = Particles(parent, "Pollen", at, ParticleMaterial("Mote", new Color(1f, 1f, 1f, 0.16f)), count, count / 9f, 10f, 0.05f, 0f, 0f);
            var main = system.main;
            main.startColor = new Color(1f, 0.95f, 0.7f, 1f);
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 0.3f;
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = PollenMaterial();
            FadeInAndOut(system, 1f);
        }

        private static Material PollenMaterial()
        {
            const string path = Root + "/Materials/Particle_Pollen_A.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(ParticleMaterial("Mote", new Color(1f, 1f, 1f, 0.16f)));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(1.6f, 1.5f, 1.1f, 0.8f));
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
