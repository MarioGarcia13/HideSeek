using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>The Hider and Seeker models: animation setup, the shared prefab, and putting it on actors.</summary>
    public static partial class HideSeekArenaBuilder
    {
        private const string Art = Root + "/Art";
        private const string CharacterPrefabPath = Art + "/Prefabs/PF_Character.prefab";
        private const string ControllerPath = Art + "/Animations/AC_Character.controller";
        private const string ArmsControllerPath = Art + "/Animations/AC_FirstPersonArms.controller";
        private const string ArmsName = "FirstPersonArms";
        private const string UpperBodyMaskPath = Art + "/Animations/AM_UpperBody.mask";
        private const string ClipsPath = Art + "/Animations/ANM_Characters.fbx";
        private const string CharacterName = "Character";

        // Speeds (m/s) at which the feet in each clip keep up with the ground.
        private const float WalkSpeed = 2.14f;
        private const float RunSpeed = 5.83f;
        private const float CrouchWalkSpeed = 2f;

        /// <summary>Puts the character prefab on every bot and friend body in the open scene; nothing else changes.</summary>
        [MenuItem("Tools/Hide and Seek/Refresh Characters In Open Scene")]
        public static void RefreshCharactersInOpenScene()
        {
            var actors = Object.FindObjectsByType<HideSeekActor>(FindObjectsInactive.Include);
            int count = 0;
            foreach (var actor in actors)
            {
                if (actor.GetComponent<HumanActorControl>() != null) AddFirstPerson(actor.gameObject);
                else AddCharacter(actor.gameObject);
                count++;
            }
            if (count == 0)
            {
                Debug.LogError("[HideSeek] Open the Hide and Seek arena scene first.");
                return;
            }
            var scene = actors[0].gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HideSeek] {count} characters refreshed.");
        }

        /// <summary>Adds the model under an actor and lets the actor's control hide it when caught.</summary>
        private static void AddCharacter(GameObject actor)
        {
            // By component, not by name: Unity renames instances whose prefab was deleted.
            foreach (var old in actor.GetComponentsInChildren<CharacterModel>(true)) Object.DestroyImmediate(old.gameObject);

            var character = (GameObject)PrefabUtility.InstantiatePrefab(CharacterPrefab(), actor.transform);
            character.name = CharacterName;
            var renderers = character.GetComponentsInChildren<Renderer>(true);
            SetArray(actor.GetComponent<IActorControl>() as Component, "_renderers", renderers);
        }

        /// <summary>The local player's hands (under the camera) and own body.</summary>
        private static void AddFirstPerson(GameObject player)
        {
            foreach (var old in player.GetComponentsInChildren<CharacterModel>(true)) Object.DestroyImmediate(old.gameObject);
            var camera = player.GetComponent<HideSeekActor>().ViewPoint;
            var oldArms = camera.Find(ArmsName);
            if (oldArms != null) Object.DestroyImmediate(oldArms.gameObject);

            var body = (GameObject)PrefabUtility.InstantiatePrefab(CharacterPrefab(), player.transform);
            body.name = CharacterName;

            // Half size and half as far away looks the same, but stays inside the player's own collider, so hands
            // never poke through walls.
            const float scale = 0.5f, eyeHeightInRig = 1.455f;
            var arms = new GameObject(ArmsName) { layer = PlayerLayer };
            arms.transform.SetParent(camera, false);
            arms.transform.localPosition = new Vector3(0f, -eyeHeightInRig * scale, 0f);
            arms.transform.localScale = Vector3.one * scale;
            var controller = ArmsAnimator();

            if (!player.TryGetComponent(out FirstPersonView view)) view = player.AddComponent<FirstPersonView>();
            Set(view, "_role", player.GetComponent<PlayerRoleController>());
            Set(view, "_melee", player.GetComponent<MeleeAttack>());
            Set(view, "_interactor", player.GetComponent<PlayerInteractor>());
            Set(view, "_body", body.GetComponent<CharacterModel>());
            Set(view, "_hiderArms", AddModel(arms.transform, "Character_Hider_01", controller));
            Set(view, "_seekerArms", AddModel(arms.transform, "Character_Seeker_01", controller));
        }

        private static GameObject CharacterPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefabPath);
            if (existing != null) return existing;

            var controller = CharacterAnimator();
            var root = new GameObject("PF_Character") { layer = PlayerLayer };
            var model = root.AddComponent<CharacterModel>();
            Set(model, "_channel", AssetDatabase.LoadAssetAtPath<MatchEventChannel>(ChannelPath));
            Set(model, "_hider", AddModel(root.transform, "Character_Hider_01", controller));
            Set(model, "_seeker", AddModel(root.transform, "Character_Seeker_01", controller));
            SetInt(model, "_groundMask", LevelMask);
            model.transform.Find("Character_Seeker_01").gameObject.SetActive(false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CharacterPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Animator AddModel(Transform parent, string name, RuntimeAnimatorController controller)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropGlbImporter.Folder}/Character/{name}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            foreach (var child in go.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = PlayerLayer;
            var animator = go.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            // CharacterModel turns bones after the animation, so the animation must be written every frame.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            AddToonModel(go);
            return animator;
        }

        private static AnimatorController CharacterAnimator()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null) return existing;

            var clips = Clips();
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("PlayRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Float);
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Catch", AnimatorControllerParameterType.Trigger);

            var body = controller.layers[0].stateMachine;
            var move = controller.CreateBlendTreeInController("Move", out BlendTree crouch);
            crouch.blendParameter = "Crouch";
            crouch.useAutomaticThresholds = false;
            var standing = crouch.CreateBlendTreeChild(0f);
            standing.name = "Standing";
            standing.blendParameter = "Speed";
            standing.useAutomaticThresholds = false;
            standing.AddChild(clips["Idle"], 0f);
            standing.AddChild(clips["Walk"], WalkSpeed);
            standing.AddChild(clips["Run"], RunSpeed);
            var crouched = crouch.CreateBlendTreeChild(1f);
            crouched.name = "Crouched";
            crouched.blendParameter = "Speed";
            crouched.useAutomaticThresholds = false;
            crouched.AddChild(clips["CrouchIdle"], 0f);
            crouched.AddChild(clips["CrouchWalk"], CrouchWalkSpeed);
            move.speedParameterActive = true;
            move.speedParameter = "PlayRate";
            body.defaultState = move;

            var air = body.AddState("Air");
            air.motion = clips["Air"];
            Transition(move.AddTransition(air), 0.1f).AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            Transition(air.AddTransition(move), 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");

            // Catching uses the arms and chest only, so the legs keep running.
            var mask = new AvatarMask();
            mask.AddTransformPath(AssetDatabase.LoadAssetAtPath<GameObject>(ClipsPath).transform);
            for (int i = 0; i < mask.transformCount; i++)
                mask.SetTransformActive(i, mask.GetTransformPath(i).StartsWith(CharacterModel.SpinePath));
            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            controller.AddLayer("UpperBody");
            var layers = controller.layers;
            layers[1].defaultWeight = 1f;
            layers[1].avatarMask = mask;
            controller.layers = layers;
            var upper = controller.layers[1].stateMachine;
            var rest = upper.AddState("Rest");
            upper.defaultState = rest;
            var swing = upper.AddState("Catch");
            swing.motion = clips["Catch"];
            Transition(upper.AddAnyStateTransition(swing), 0.05f).AddCondition(AnimatorConditionMode.If, 0f, "Catch");
            var done = Transition(swing.AddTransition(rest), 0.15f);
            done.hasExitTime = true;
            done.exitTime = 0.75f;
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorController ArmsAnimator()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ArmsControllerPath);
            if (existing != null) return existing;

            var clips = Clips();
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ArmsControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Catch", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Use", AnimatorControllerParameterType.Trigger);
            var machine = controller.layers[0].stateMachine;
            var move = controller.CreateBlendTreeInController("Move", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips["FP_Idle"], 0f);
            tree.AddChild(clips["FP_Walk"], WalkSpeed);
            tree.AddChild(clips["FP_Run"], RunSpeed);
            machine.defaultState = move;

            var air = machine.AddState("Air");
            air.motion = clips["FP_Air"];
            Transition(move.AddTransition(air), 0.12f).AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            Transition(air.AddTransition(move), 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");
            foreach (string action in new[] { "Catch", "Use" })
            {
                var state = machine.AddState(action);
                state.motion = clips["FP_" + action];
                Transition(machine.AddAnyStateTransition(state), 0.04f).AddCondition(AnimatorConditionMode.If, 0f, action);
                var done = Transition(state.AddTransition(move), 0.12f);
                done.hasExitTime = true;
                done.exitTime = 0.8f;
            }
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static Dictionary<string, AnimationClip> Clips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ClipsPath))
                if (asset is AnimationClip clip) clips[clip.name] = clip;
            return clips;
        }

        private static AnimatorStateTransition Transition(AnimatorStateTransition transition, float seconds)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = seconds;
            return transition;
        }
    }
}
