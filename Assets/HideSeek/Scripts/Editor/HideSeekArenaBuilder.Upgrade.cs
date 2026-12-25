using Game.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>Brings an existing scene up to date in place, keeping everything that was changed in it by hand.</summary>
    public static partial class HideSeekArenaBuilder
    {
        // Narrower than the 0.81 m movement hull: it turns with the body, and its corners must stay inside walls.
        private const float HitboxWidth = 0.6f;

        /// <summary>The box others can hit and bump into. The kinematic body lets hazard triggers notice it.</summary>
        private static BoxCollider AddHitbox(GameObject go, float height)
        {
            foreach (var old in go.GetComponents<Collider>()) Object.DestroyImmediate(old);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(HitboxWidth, height, HitboxWidth);
            box.center = new Vector3(0f, height * 0.5f, 0f);
            if (!go.TryGetComponent(out Rigidbody body)) body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            return box;
        }

        /// <summary>Box hitboxes, hatches that slide into the floor, and larger toilets whose doors open outwards, steeper cellar steps.</summary>
        [MenuItem("Tools/Hide and Seek/Update Open Scene (hitboxes, hatches, toilets)")]
        public static void UpdateOpenScene()
        {
            int players = 0, hatches = 0, toilets = 0;
            foreach (var motor in Object.FindObjectsByType<SourceMotor>(FindObjectsInactive.Include))
            {
                var box = AddHitbox(motor.gameObject, 72f * MovementSettings.UnitsToMeters);
                Set(motor, "_body", box);
                SetInt(motor, "_playerMask", 1 << PlayerLayer);
                if (motor.TryGetComponent(out HumanActorControl control)) Set(control, "_body", box);
                players++;
            }
            foreach (var control in Object.FindObjectsByType<BotActorControl>(FindObjectsInactive.Include))
            {
                SetArray(control, "_colliders", new Object[] { AddHitbox(control.gameObject, 1.8f) });
                players++;
            }
            foreach (var control in Object.FindObjectsByType<RemoteActorControl>(FindObjectsInactive.Include))
            {
                var box = AddHitbox(control.gameObject, 1.8f);
                SetArray(control, "_colliders", new Object[] { box });
                Set(control.GetComponent<RemotePose>(), "_body", box);
                players++;
            }

            foreach (var hinged in Object.FindObjectsByType<HingedInteractable>(FindObjectsInactive.Include))
            {
                if (hinged.name.Contains("Trapdoor"))
                {
                    var panel = hinged.GetComponentInChildren<MeshRenderer>();
                    Bounds bounds = panel.bounds;
                    var hole = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
                    string name = hinged.name;
                    int order = hinged.transform.GetSiblingIndex();
                    Transform parent = hinged.transform.parent;
                    Material material = panel.sharedMaterial;
                    Object.DestroyImmediate(hinged.gameObject);
                    Trapdoor(parent, name, hole, material, bounds.max.y);
                    parent.Find(name).SetSiblingIndex(order);
                    hatches++;
                }
                else if (hinged.name.StartsWith("Potty_Door_"))
                {
                    // The prop is the toilet the door belongs to: same parent, nearest.
                    Transform prop = null;
                    foreach (Transform sibling in hinged.transform.parent)
                        if (sibling.name == "Potty" && (prop == null || (sibling.position - hinged.transform.position).sqrMagnitude
                                < (prop.position - hinged.transform.position).sqrMagnitude)) prop = sibling;
                    if (prop == null) continue;
                    hinged.transform.SetPositionAndRotation(prop.TransformPoint(PottyHinge - PropPivot("Potty")), prop.rotation);
                    OpenOutwards(hinged);
                    var spot = hinged.transform.parent.Find("Spot_Potty_" + hinged.name.Substring("Potty_Door_".Length));
                    if (spot != null) spot.position = prop.TransformPoint(PottySpot - PropPivot("Potty"));
                    toilets++;
                }
            }

            // The hatch above the steps tells how steep they must be.
            var openings = new System.Collections.Generic.List<BoxCollider>();
            foreach (var hinged in Object.FindObjectsByType<HingedInteractable>(FindObjectsInactive.Include))
                if (hinged.name.Contains("Trapdoor")) openings.Add(hinged.transform.Find("UseArea").GetComponent<BoxCollider>());
            foreach (var top in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
            {
                if (top.name != "Step_" + StepCount || !top.transform.parent.name.StartsWith("Stairs_")) continue;
                Bounds last = top.bounds;
                float northEdge = last.max.z - 0.1f, tread = StepTread;
                foreach (var opening in openings)
                    if (Vector2.Distance(new Vector2(opening.transform.position.x, opening.transform.position.z + opening.size.z),
                            new Vector2(last.center.x, northEdge)) < 0.2f) tread = TreadFor(opening.size.z);
                Transform stairs = top.transform.parent;
                for (int i = 1; i <= StepCount; i++)
                {
                    Transform step = stairs.Find("Step_" + i);
                    float z0 = northEdge - (StepCount + 1 - i) * tread;
                    float z1 = z0 + tread + (i == StepCount ? 0.1f : 0f);
                    step.position = new Vector3(step.position.x, step.position.y, (z0 + z1) * 0.5f);
                    step.localScale = new Vector3(step.localScale.x, step.localScale.y, z1 - z0);
                }
            }

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HideSeek] {scene.name}: {players} hitboxes, {hatches} hatches and {toilets} toilets updated.");
        }
    }
}
