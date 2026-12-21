using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.HideSeek
{
    /// <summary>
    /// What the local player sees of themselves: hands in front of the camera, and their own body when looking down.
    /// Both are cut from the normal character models at startup, so a changed model needs no extra work:
    /// the body loses its head and arms (they would block the camera), the hands keep only the arms.
    /// The complete model still casts the shadow. Purely visual.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class FirstPersonView : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int AirborneId = Animator.StringToHash("Airborne");
        private static readonly int CatchId = Animator.StringToHash("Catch");
        private static readonly int UseId = Animator.StringToHash("Use");
        private static readonly string[] ArmBones = { "UpperArm", "LowerArm", "Hand" };
        private static readonly string[] HiddenBones = { "UpperArm", "LowerArm", "Hand", "Shoulder", "Neck", "Head" };

        [SerializeField] private PlayerRoleController _role;
        [SerializeField] private MeleeAttack _melee;
        [SerializeField] private PlayerInteractor _interactor;
        [Tooltip("The player's own body, under the player.")]
        [SerializeField] private CharacterModel _body;
        [Tooltip("The hands, under the camera.")]
        [SerializeField] private Animator _hiderArms;
        [SerializeField] private Animator _seekerArms;
        [Tooltip("How far the body stands behind the camera (metres), so the chest does not fill the view.")]
        [SerializeField] private float _bodyBack = 0.27f;
        [SerializeField] private float _bodyBackCrouched = 0.4f;

        private void Awake()
        {
            SplitBody(_body.HiderModel);
            SplitBody(_body.SeekerModel);
            KeepOnlyArms(_hiderArms);
            KeepOnlyArms(_seekerArms);
        }

        private void OnEnable()
        {
            _role.StateChanged += Refresh;
            _melee.Swung += OnSwung;
            _interactor.Used += OnUsed;
            Refresh(_role);
        }

        private void OnDisable()
        {
            _role.StateChanged -= Refresh;
            _melee.Swung -= OnSwung;
            _interactor.Used -= OnUsed;
        }

        private Animator Arms => _role.Role == Core.Role.Seeker ? _seekerArms : _hiderArms;
        private void OnSwung() => Arms.SetTrigger(CatchId);
        private void OnUsed() => Arms.SetTrigger(UseId);

        private float _frozenUntil = -1f;

        /// <summary>Holds the hands still for a moment (the catch hitstop). Local only.</summary>
        public void Freeze(float seconds)
        {
            _frozenUntil = Time.unscaledTime + seconds;
            _hiderArms.speed = _seekerArms.speed = 0f;
        }

        private void Refresh(PlayerRoleController role)
        {
            _body.gameObject.SetActive(!role.IsCaught);
            _hiderArms.gameObject.SetActive(!role.IsCaught && Arms == _hiderArms);
            _seekerArms.gameObject.SetActive(!role.IsCaught && Arms == _seekerArms);
        }

        private void LateUpdate()
        {
            if (_frozenUntil > 0f && Time.unscaledTime >= _frozenUntil)
            {
                _frozenUntil = -1f;
                _hiderArms.speed = _seekerArms.speed = 1f;
            }
            _body.ModelOffset = new Vector3(0f, 0f, -Mathf.Lerp(_bodyBack, _bodyBackCrouched, _body.Crouch));
            var arms = Arms;
            if (!arms.isActiveAndEnabled) return;
            arms.SetFloat(SpeedId, _body.Speed);
            arms.SetBool(AirborneId, _body.IsAirborne);
        }

        private static void SplitBody(Animator model)
        {
            foreach (var full in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                full.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                var copy = new GameObject(full.name + "_FirstPerson") { layer = full.gameObject.layer };
                copy.transform.SetParent(full.transform.parent, false);
                copy.transform.SetLocalPositionAndRotation(full.transform.localPosition, full.transform.localRotation);
                var visible = copy.AddComponent<SkinnedMeshRenderer>();
                visible.bones = full.bones;
                visible.rootBone = full.rootBone;
                visible.sharedMaterials = full.sharedMaterials;
                visible.sharedMesh = Filter(full, HiddenBones, keep: false);
                visible.shadowCastingMode = ShadowCastingMode.Off;
                visible.updateWhenOffscreen = true;
            }
        }

        private static void KeepOnlyArms(Animator model)
        {
            foreach (var arms in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                arms.sharedMesh = Filter(arms, ArmBones, keep: true);
                arms.shadowCastingMode = ShadowCastingMode.Off;
                arms.updateWhenOffscreen = true;
            }
        }

        /// <summary>A copy of the mesh with only the parts on (or not on) the named bones. Every part hangs on one bone.</summary>
        private static Mesh Filter(SkinnedMeshRenderer source, string[] names, bool keep)
        {
            var bones = source.bones;
            var keepBone = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string bone = bones[i].name.Split('.')[0];
                keepBone[i] = (System.Array.IndexOf(names, bone) >= 0) == keep;
            }

            var mesh = Instantiate(source.sharedMesh);
            // High-detail models carry Mesh LODs; cutting the triangles would trim LOD0 only and leave the reduced
            // levels showing the whole body. These copies sit at the camera and always draw LOD0, so drop the rest.
            if (mesh.lodCount > 1) mesh.lodCount = 1;
            var weights = mesh.boneWeights;
            var kept = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var triangles = mesh.GetTriangles(s);
                kept.Clear();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    if (!keepBone[weights[triangles[i]].boneIndex0]) continue;
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }
                mesh.SetTriangles(kept, s);
            }
            return mesh;
        }
    }
}
