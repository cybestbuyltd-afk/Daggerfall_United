// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Three holsters: left hip, right hip, and the back (reached over the weapon-hand shoulder; a
//                  bow hangs across the back). Squeeze the weapon-hand grip at a holster to put the weapon in hand
//                  there; if the holster already holds one, the two swap, and with an empty hand you draw it.
//                  The bag can also drop a weapon into a holster. Holstered weapons stay in the inventory and are
//                  shown hanging on the body (when the body is drawn).
//

using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRHolsters : MonoBehaviour
    {
        public const int SlotCount = 3;
        const int backSlot = 2;
        const float hipReach = 0.18f;
        const float backReach = 0.24f;
        static readonly string[] slotNames = { "left hip", "right hip", "back" };

        class View
        {
            public GameObject Root;
            public MeshFilter Filter;
            public Material[] Materials;
            public Material PictureMaterial;
            public VRWeaponSpec Spec;
            public bool HasSpec;
            public bool LeftHanded;
        }

        public static VRHolsters Instance { get; private set; }

        readonly View[] views = new View[SlotCount];
        Transform attachedTo;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < SlotCount; i++)
            {
                View view = new View { Root = new GameObject("VR Holster " + slotNames[i]) };
                view.Root.transform.SetParent(transform, false);
                view.Filter = view.Root.AddComponent<MeshFilter>();
                MeshRenderer renderer = view.Root.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                view.Materials = VRWeaponLook.CreateMaterials();
                renderer.sharedMaterials = view.Materials;
                view.Root.SetActive(false);
                views[i] = view;
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        static bool Ready
        {
            get { return VRSession.Config.WeaponHolsters && VRGripActions.InGameplay(); }
        }

        static string Character
        {
            get { return GameManager.Instance.PlayerEntity.Name; }
        }

        /// <summary>The weapon in a holster, or null. A holstered weapon that was equipped, sold or dropped empties it.</summary>
        public static DaggerfallUnityItem Get(int slot)
        {
            ulong uid = VRHolsterStore.Get(Character, slot);
            if (uid == 0)
                return null;
            DaggerfallUnityItem item = GameManager.Instance.PlayerEntity.Items.GetItem(uid);
            if (item == null || item.IsEquipped || !VRItemActions.IsHolsterable(item))
            {
                VRHolsterStore.Set(Character, slot, 0);
                return null;
            }
            return item;
        }

        static void Store(int slot, DaggerfallUnityItem item)
        {
            VRHolsterStore.Set(Character, slot, item != null ? item.UID : 0);
        }

        /// <summary>The holster the hand is at, or -1.</summary>
        public static int SlotAt(Vector3 hand)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < SlotCount; i++)
            {
                Vector3 point;
                if (!VRBodyFrame.TryGetPoint(GripPoint(i), out point))
                    return -1;
                float distance = Vector3.Distance(hand, point);
                if (distance < (i == backSlot ? backReach : hipReach) && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>Weapon-hand grip at a holster: swaps the weapon in hand with the holstered one.</summary>
        public static bool TryGrab(VRHand hand)
        {
            if (!Ready || VRSpellHand.SpellActive)
                return false;
            int slot = SlotAt(VRHands.Instance.MainAnchor.position);
            if (slot < 0)
                return false;

            WeaponManager weapons = GameManager.Instance.WeaponManager;
            DaggerfallUnityItem inHand = weapons ? weapons.CurrentWeaponItem : null;
            if (inHand != null && !VRItemActions.IsHolsterable(inHand))
                inHand = null;
            DaggerfallUnityItem stored = Get(slot);
            if (inHand == null && stored == null)
                return false;

            if (inHand != null)
                VRItemActions.Unequip(inHand);
            Store(slot, inHand);
            if (stored != null && !VRItemActions.Equip(stored))
                Debug.LogFormat("DaggerfallVR: could not draw {0} from the {1} holster", stored.LongName, slotNames[slot]);

            Debug.LogFormat("DaggerfallVR: {0} holster: put away {1}, drew {2}", slotNames[slot],
                inHand != null ? inHand.LongName : "nothing", stored != null ? stored.LongName : "nothing");
            VRBindingInput.Haptic(hand, 0.6f, 0.1f);
            return true;
        }

        /// <summary>A weapon let go of at a holster (from the bag) goes into it; whatever was there stays in the bag.</summary>
        public static bool TryStore(Vector3 hand, DaggerfallUnityItem item)
        {
            if (!Ready || !VRItemActions.IsHolsterable(item))
                return false;
            int slot = SlotAt(hand);
            if (slot < 0)
                return false;
            if (item.IsEquipped)
                VRItemActions.Unequip(item);
            Store(slot, item);
            VRItemActions.Say(string.Format("{0} on your {1}", item.LongName, slotNames[slot]));
            return true;
        }

        void LateUpdate()
        {
            VRBody body = VRBody.Instance;
            bool show = Ready && body && body.Visible && body.Torso && VRWeaponModels.Instance;
            if (show && attachedTo != body.Torso)
            {
                attachedTo = body.Torso;
                foreach (View view in views)
                {
                    view.Root.transform.SetParent(attachedTo, false);
                    view.HasSpec = false;
                }
            }
            for (int i = 0; i < SlotCount; i++)
                UpdateView(i, show);
        }

        void UpdateView(int slot, bool show)
        {
            View view = views[slot];
            VRWeaponSpec spec = default(VRWeaponSpec);
            show = show && TryDescribe(Get(slot), out spec);
            if (view.Root.activeSelf != show)
                view.Root.SetActive(show);
            if (!show)
                return;

            bool leftHanded = VRSession.Config.LeftHanded;
            if (!view.HasSpec || !spec.SameMesh(view.Spec) || view.LeftHanded != leftHanded)
            {
                VRPixelWeapon.ShowCarried(view.Filter, view.Materials, ref view.PictureMaterial, spec);
                Vector3 position;
                Quaternion rotation;
                ModelPose(slot, spec, out position, out rotation);
                view.Root.transform.localPosition = position;
                view.Root.transform.localRotation = rotation;
                view.Spec = spec;
                view.HasSpec = true;
                view.LeftHanded = leftHanded;
            }
            VRWeaponLook.ApplyLook(view.Materials, spec);
            if (view.PictureMaterial)
                VRWeaponLook.ApplyPictureLook(view.PictureMaterial, spec);
        }

        static bool TryDescribe(DaggerfallUnityItem item, out VRWeaponSpec spec)
        {
            spec = default(VRWeaponSpec);
            if (item == null)
                return false;
            ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;
            VRWeaponMeshes.Model model = VRWeaponMeshes.FromWeaponType(helper.ConvertItemToAPIWeaponType(item));
            if (!VRWeaponMeshes.IsWeapon(model))
                return false;
            spec = VRWeaponStyle.Describe(item, model, helper.ConvertItemMaterialToAPIMetalType(item));
            return true;
        }

        /// <summary>Where the hand reaches for each holster, in torso space (see VRBodyFrame).</summary>
        static Vector3 GripPoint(int slot)
        {
            if (slot == backSlot)
                return new Vector3(-VRBodyFrame.OffSide * 0.13f, -0.14f, 0.5f);
            return new Vector3(slot == 0 ? 0.16f : -0.16f, 0.05f, 0.03f);
        }

        static void ModelPose(int slot, VRWeaponSpec spec, out Vector3 position, out Quaternion rotation)
        {
            Vector3 forward;                        // Where the weapon's +Z (blade, head) points
            Vector3 up = Vector3.up;                // Torso front
            float side = VRBodyFrame.OffSide;
            if (slot != backSlot)
            {
                // Hilt at the belt, blade down and slightly back
                float hip = slot == 0 ? 1f : -1f;
                position = GripPoint(slot);
                forward = new Vector3(hip * 0.1f, -0.45f, -1f);
            }
            else if (spec.Model == VRWeaponMeshes.Model.Bow)
            {
                // Across the back, string toward the body
                position = new Vector3(0f, -0.17f, 0.3f);
                forward = Vector3.down;
                up = new Vector3(-side * 0.45f, 0f, 1f);
            }
            else
            {
                // Hilt over the weapon-hand shoulder, blade or haft down toward the other hip
                position = new Vector3(-side * 0.13f, -0.16f, 0.5f);
                forward = new Vector3(side * 0.45f, 0f, -1f);
                up = Vector3.down;
            }
            rotation = Quaternion.LookRotation(forward.normalized, up);
        }
    }
}
