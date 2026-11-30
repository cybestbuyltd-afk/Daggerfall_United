// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           While the weapon is sheathed (or put away to cast), it hangs on the body: one-handed weapons
//                  on the hip opposite the weapon hand, two-handed weapons, staves and bows across the back.
//                  Uses the same item shape and enchantment glow as the weapon in the hand.
//

using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRSheathedWeapon : MonoBehaviour
    {
        GameObject carried;
        MeshFilter filter;
        MeshRenderer meshRenderer;
        Material[] materials;
        Material pictureMaterial;
        Transform attachedTo;
        VRWeaponSpec shownSpec;
        bool shownLeftHanded;
        bool hasSpec;

        void Awake()
        {
            carried = new GameObject("VR Sheathed Weapon");
            carried.transform.SetParent(transform, false);
            filter = carried.AddComponent<MeshFilter>();
            meshRenderer = carried.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            materials = VRWeaponLook.CreateMaterials();
            meshRenderer.sharedMaterials = materials;
            carried.SetActive(false);
        }

        void OnDisable()
        {
            if (carried)
                carried.SetActive(false);
        }

        void LateUpdate()
        {
            VRWeaponSpec spec;
            bool show = TryGetCarriedWeapon(out spec);
            if (carried.activeSelf != show)
                carried.SetActive(show);
            if (!show)
                return;

            Transform torso = VRBody.Instance.Torso;
            bool leftHanded = VRSession.Config.LeftHanded;
            if (attachedTo != torso)
            {
                carried.transform.SetParent(torso, false);
                attachedTo = torso;
                hasSpec = false;
            }
            if (!hasSpec || !spec.SameMesh(shownSpec) || leftHanded != shownLeftHanded)
            {
                VRPixelWeapon.ShowCarried(filter, materials, ref pictureMaterial, spec);
                PlaceOnBody(carried.transform, spec, leftHanded);
                shownSpec = spec;
                shownLeftHanded = leftHanded;
                hasSpec = true;
            }
            VRWeaponLook.ApplyLook(materials, spec);
            if (pictureMaterial)
                VRWeaponLook.ApplyPictureLook(pictureMaterial, spec);
        }

        /// <summary>
        /// World position of the hilt where the readied weapon hangs (or would hang) on the body, drawn or not,
        /// so the hand can reach there to draw or sheathe it.
        /// </summary>
        public static bool TryGetHolster(out Vector3 hilt)
        {
            hilt = Vector3.zero;
            VRWeaponSpec spec;
            if (!TryGetReadiedWeapon(out spec))
                return false;
            Vector3 position;
            Quaternion rotation;
            LocalPose(spec, VRSession.Config.LeftHanded, out position, out rotation);
            hilt = VRBody.Instance.Torso.TransformPoint(position);
            return true;
        }

        /// <summary>The readied weapon, when it is not in the hand and the body is drawn.</summary>
        static bool TryGetCarriedWeapon(out VRWeaponSpec spec)
        {
            spec = default(VRWeaponSpec);
            if (!VRSession.Config.ShowSheathedWeapon || !TryGetReadiedWeapon(out spec))
                return false;
            WeaponManager weapons = GameManager.Instance.WeaponManager;
            return weapons.Sheathed || VRSpellHand.SpellActive;
        }

        static bool TryGetReadiedWeapon(out VRWeaponSpec spec)
        {
            spec = default(VRWeaponSpec);
            VRBody body = VRBody.Instance;
            if (VRClassicMode.Active || !body || !body.Visible || !body.Torso || !VRWeaponModels.Instance)
                return false;
            if (!GameManager.HasInstance || !GameManager.Instance.WeaponManager)
                return false;

            WeaponManager weapons = GameManager.Instance.WeaponManager;
            DaggerfallUnityItem item = weapons.CurrentWeaponItem;
            if (item == null || item.ItemGroup != ItemGroups.Weapons)
                return false;

            ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;
            VRWeaponMeshes.Model model = VRWeaponMeshes.FromWeaponType(helper.ConvertItemToAPIWeaponType(item));
            if (!VRWeaponMeshes.IsWeapon(model))
                return false;
            spec = VRWeaponStyle.Describe(item, model, helper.ConvertItemMaterialToAPIMetalType(item));
            return true;
        }

        /// <summary>
        /// Pose in torso space (+X the player's left, +Y the chest, +Z up the spine, origin at the pelvis).
        /// Side is +1 toward the off hand: right-handed players carry a sword on the left hip and draw across.
        /// </summary>
        static void PlaceOnBody(Transform t, VRWeaponSpec spec, bool leftHanded)
        {
            Vector3 position;
            Quaternion rotation;
            LocalPose(spec, leftHanded, out position, out rotation);
            t.localPosition = position;
            t.localRotation = rotation;
            t.localScale = Vector3.one;
        }

        static void LocalPose(VRWeaponSpec spec, bool leftHanded, out Vector3 position, out Quaternion rotation)
        {
            float side = leftHanded ? -1f : 1f;
            Vector3 forward;                        // Where the weapon's +Z (blade, head) points
            Vector3 up = Vector3.up;                // Torso front

            if (spec.Model == VRWeaponMeshes.Model.Bow)
            {
                // Across the back, string toward the body
                position = new Vector3(0f, -0.17f, 0.3f);
                forward = Vector3.down;
                up = new Vector3(-side * 0.45f, 0f, 1f);
            }
            else if (!spec.TwoHanded && spec.Model != VRWeaponMeshes.Model.Staff)
            {
                // On the hip, hilt at the belt, blade down and slightly back
                position = new Vector3(side * 0.16f, 0.05f, 0.03f);
                forward = new Vector3(side * 0.1f, -0.45f, -1f);
            }
            else if (spec.Model == VRWeaponMeshes.Model.Sword)
            {
                // Greatsword on the back: hilt over the weapon-hand shoulder, blade down toward the other hip
                position = new Vector3(-side * 0.13f, -0.16f, 0.5f);
                forward = new Vector3(side * 0.45f, 0f, -1f);
                up = Vector3.down;
            }
            else
            {
                // Hafted weapons and staves on the back with the head up over the weapon-hand shoulder
                bool staff = spec.Model == VRWeaponMeshes.Model.Staff;
                position = staff ? new Vector3(0f, -0.17f, 0.3f) : new Vector3(side * 0.1f, -0.17f, 0.1f);
                forward = new Vector3(-side * 0.45f, 0f, 1f);
                up = Vector3.down;
            }

            rotation = Quaternion.LookRotation(forward.normalized, up);
        }
    }
}
