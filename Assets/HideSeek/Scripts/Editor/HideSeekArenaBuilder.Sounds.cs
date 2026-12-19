using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.HideSeek.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.HideSeek.EditorTools
{
    /// <summary>Finds the sound files by name and puts the sound system in a scene.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string AudioRoot = Root + "/Audio";
        private const string SoundLibraryPath = AudioRoot + "/SoundLibrary.asset";
        private const string AudioObject = "GameAudio";

        // Starting values: volume, pitch variation, range in metres, muffled by walls. Once an entry exists in the
        // library only hand edits change it. Sounds not listed play at full volume without a place in the world.
        private static readonly Dictionary<SoundId, (float volume, float pitch, float range, bool walls)> SoundDefaults =
            new Dictionary<SoundId, (float, float, float, bool)>
            {
                [SoundId.StepConcrete] = (0.7f, 0.06f, 20f, true),
                [SoundId.StepTile] = (0.7f, 0.06f, 20f, true),
                [SoundId.StepWood] = (0.7f, 0.06f, 20f, true),
                [SoundId.StepCarpet] = (0.55f, 0.06f, 14f, true),
                [SoundId.Jump] = (0.5f, 0.06f, 14f, true),
                [SoundId.Land] = (0.8f, 0.06f, 22f, true),
                [SoundId.Swing] = (0.7f, 0.08f, 16f, true),
                [SoundId.PhaseWall] = (0.5f, 0.04f, 0f, false),
                [SoundId.Caught] = (0.9f, 0f, 30f, true),
                [SoundId.Heartbeat] = (0.9f, 0f, 0f, false),
                [SoundId.CatchHit] = (1f, 0.05f, 24f, true),
                [SoundId.Denied] = (0.6f, 0.05f, 0f, false),
                [SoundId.Breath] = (0.7f, 0.05f, 0f, false),
                [SoundId.Cloth] = (0.45f, 0.1f, 8f, true),
                [SoundId.Hurt] = (0.9f, 0.05f, 0f, false),
                [SoundId.GlassBreak] = (1f, 0.08f, 40f, true),
                [SoundId.DoorOpen] = (0.8f, 0.04f, 26f, true),
                [SoundId.DoorClose] = (0.9f, 0.04f, 28f, true),
                [SoundId.GateOpen] = (0.9f, 0.03f, 32f, true),
                [SoundId.GateClose] = (0.9f, 0.03f, 34f, true),
                [SoundId.HatchOpen] = (0.7f, 0.04f, 18f, true),
                [SoundId.HatchClose] = (0.7f, 0.04f, 18f, true),
                [SoundId.PottyOpen] = (0.8f, 0.04f, 22f, true),
                [SoundId.PottyClose] = (0.8f, 0.04f, 24f, true),
                [SoundId.CountdownTick] = (0.5f, 0f, 0f, false),
                [SoundId.RouletteTick] = (0.5f, 0.02f, 0f, false),
                [SoundId.Click] = (0.6f, 0.02f, 0f, false),
                [SoundId.Hover] = (0.3f, 0.02f, 0f, false),
                [SoundId.Outdoors] = (0.3f, 0f, 0f, false),
                [SoundId.Indoors] = (0.25f, 0f, 0f, false),
                [SoundId.Tunnel] = (0.4f, 0f, 0f, false),
                [SoundId.Fountain] = (0.6f, 0f, 24f, false),
            };

        /// <summary>Reads the Audio folder (SFX_StepTile_01.wav belongs to StepTile) and reports sounds without a file.</summary>
        [MenuItem("Tools/Hide and Seek/Refresh Sounds")]
        private static void RefreshSoundsMenu() => RefreshSounds();

        public static SoundLibrary RefreshSounds()
        {
            if (!AssetDatabase.IsValidFolder(AudioRoot)) AssetDatabase.CreateFolder(Root, "Audio");
            var clips = new Dictionary<SoundId, List<AudioClip>>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var match = Regex.Match(System.IO.Path.GetFileNameWithoutExtension(path), @"^(SFX|AMB|UI)_([A-Za-z]+)(_\d+)?$");
                if (!match.Success || !Enum.TryParse(match.Groups[2].Value, out SoundId id) || id == SoundId.None)
                {
                    Debug.LogWarning($"[HideSeek] {path} matches no sound. Names look like SFX_StepTile_01; the list is in SoundId.cs.");
                    continue;
                }
                ConfigureClip(path, match.Groups[1].Value == "AMB", SoundDefaults.TryGetValue(id, out var d) && d.range > 0f);
                if (!clips.TryGetValue(id, out var list)) clips[id] = list = new List<AudioClip>();
                list.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }

            var library = LoadOrCreateAsset<SoundLibrary>(SoundLibraryPath);
            var missing = new List<string>();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (id == SoundId.None) continue;
                var entry = library.Entries.Find(e => e.Id == id);
                if (entry == null)
                {
                    entry = new SoundLibrary.Entry { Id = id };
                    if (SoundDefaults.TryGetValue(id, out var d))
                        (entry.Volume, entry.PitchVariation, entry.Range, entry.BlockedByWalls) = d;
                    library.Entries.Add(entry);
                }
                entry.Name = id.ToString();
                entry.Clips = clips.TryGetValue(id, out var found) ? found.OrderBy(c => c.name).ToArray() : new AudioClip[0];
                if (entry.Clips.Length == 0) missing.Add(entry.Name);
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] {library.Entries.Count - missing.Count} of {library.Entries.Count} sounds have a file."
                      + (missing.Count > 0 ? " Silent: " + string.Join(", ", missing) : string.Empty));
            return library;
        }

        /// <summary>Long loops stay compressed; short sounds are unpacked so they start instantly. World sounds are mono.</summary>
        private static void ConfigureClip(string path, bool loop, bool inWorld)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            var loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            if (importer.forceToMono == inWorld && settings.loadType == loadType) return;
            importer.forceToMono = inWorld;
            settings.loadType = loadType;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        /// <summary>Adds (or refreshes) the sound system in the open scene; nothing else changes.</summary>
        [MenuItem("Tools/Hide and Seek/Add Sounds To Open Scene")]
        public static void AddSoundsToOpenScene()
        {
            var spectator = Object.FindAnyObjectByType<SpectatorCameraController>(FindObjectsInactive.Include);
            var human = Object.FindAnyObjectByType<HumanActorControl>(FindObjectsInactive.Include);
            if (spectator == null || human == null)
            {
                Debug.LogError("[HideSeek] Open a Hide and Seek scene first.");
                return;
            }
            AddSounds(spectator, human.GetComponent<HideSeekActor>());
            var scene = human.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HideSeek] Sounds added to {scene.name}.");
        }

        private static void AddSounds(SpectatorCameraController spectator, HideSeekActor human)
        {
            var library = RefreshSounds();
            foreach (var old in human.gameObject.scene.GetRootGameObjects())
                if (old.name == AudioObject) Object.DestroyImmediate(old);
            foreach (var listener in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include)) Object.DestroyImmediate(listener);

            var root = new GameObject(AudioObject);
            root.AddComponent<ButtonSounds>();
            var ears = new GameObject("Ears");
            ears.transform.SetParent(root.transform, false);
            ears.AddComponent<AudioListener>();
            var audio = ears.AddComponent<GameAudio>();
            Set(audio, "_library", library);
            Set(audio, "_playerCamera", human.ViewPoint.GetComponent<Camera>());
            Set(audio, "_spectatorCamera", new SerializedObject(spectator).FindProperty("_spectatorCamera").objectReferenceValue);
            var world = ears.AddComponent<WorldSounds>();
            Set(world, "_channel", AssetDatabase.LoadAssetAtPath<MatchEventChannel>(ChannelPath));
            Set(world, "_player", human);

            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                if (filter.name != "FountainWater") continue;
                if (!filter.TryGetComponent(out LoopingSound loop)) loop = filter.gameObject.AddComponent<LoopingSound>();
                Set(loop, "_library", library);
            }

            // Footsteps live on the shared character prefab, so every player, bot and friend gets them.
            var prefab = CharacterPrefab();
            if (prefab.GetComponent<CharacterSounds>() == null)
            {
                prefab.AddComponent<CharacterSounds>();
                PrefabUtility.SavePrefabAsset(prefab);
            }
        }
    }
}
