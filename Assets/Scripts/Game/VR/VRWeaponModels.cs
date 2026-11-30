// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Shows 3D models of the readied weapon, bow, shield and gauntlets in the player's hands.
//                  Replaces Daggerfall's 2D screen weapon, which cannot be drawn inside a headset.
//                  Each item gets its own shape (katana, claymore, kite shield, artifacts...) and enchanted
//                  items glow in their spell element's colour (see VRWeaponStyle).
//

using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-120)]
    public class VRWeaponModels : MonoBehaviour
    {
        // Open hand palm centre and normal in hand-model space (right hand; mirrored for the left)
        static readonly Vector3 palmCentre = new Vector3(-0.015f, 0.02f, 0f);
        static readonly Vector3 palmNormal = Vector3.left;
        static readonly int retroProperty = Shader.PropertyToID("_DFVR_Retro");

        // Key: model, shape and build flags
        readonly Dictionary<int, Mesh> meshCache = new Dictionary<int, Mesh>();
        readonly VRTwoHandedGrip grip = new VRTwoHandedGrip();
        readonly VRHandClash clash = new VRHandClash();
        HandModel main;
        HandModel off;
        int appearanceVersion = -1;

        public static VRWeaponModels Instance { get; private set; }

        /// <summary>False while the off-hand shield or second weapon is put away.</summary>
        public static bool OffHandReady = true;

        /// <summary>Raised after both hand models are posed and pushed out of walls (each pose, including just before rendering).</summary>
        public event Action HandsPosed;

        /// <summary>One renderer attached to a hand anchor, rebuilt only when its mesh changes.</summary>
        class HandModel
        {
            public GameObject Root;
            public MeshFilter Filter;
            public Material[] Materials;
            public VRWeaponSpec Spec = VRWeaponSpec.Plain(VRWeaponMeshes.Model.None);
            public int MeshKey = -1;
            public bool Mirrored;
            public bool IsMainHand;
            public Quaternion RestRotation = Quaternion.identity;
            public float Reach;                     // Furthest point along the blade (+Z), for collision
            public float RearReach;                 // Furthest point behind the hand (-Z), for staves
            public Vector3[] Extremities;           // Edge points of a shield or bare hand, for collision
            public readonly VRWeaponCollision Collision = new VRWeaponCollision();
            public GameObject Picture;              // The weapon made from its inventory picture (VRPixelWeapon)
            public MeshFilter PictureFilter;
            public Material PictureMaterial;
            public Mesh CollisionMesh;              // The visible weapon: the picture model or the procedural one
        }

        public Transform MainRoot { get { return main != null ? main.Root.transform : null; } }
        public Transform OffRoot { get { return off != null ? off.Root.transform : null; } }
        public bool MainVisible { get { return main != null && main.Root.activeInHierarchy; } }
        public bool OffVisible { get { return off != null && off.Root.activeInHierarchy; } }
        public VRWeaponSpec MainSpec { get { return main != null ? main.Spec : default(VRWeaponSpec); } }
        public VRWeaponSpec OffSpec { get { return off != null ? off.Spec : default(VRWeaponSpec); } }
        public Material[] MainMaterials { get { return main != null ? main.Materials : null; } }
        public Material[] OffMaterials { get { return off != null ? off.Materials : null; } }
        public bool OffMirrored { get { return off != null && off.Mirrored; } }
        public float MainReach { get { return main != null ? main.Reach : 0f; } }
        public float OffReach { get { return off != null ? off.Reach : 0f; } }
        public bool TwoHandedGripEngaged { get { return grip.Engaged; } }
        public bool OffHoldsShield { get { return OffVisible && off.Spec.Model == VRWeaponMeshes.Model.Shield; } }

        /// <summary>True when the off hand holds a second weapon it can attack with (dual wielding).</summary>
        public bool OffHoldsWeapon { get { return OffVisible && VRHandClash.IsWeapon(off.Spec.Model); } }

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            VRHands hands = VRHands.Instance;
            main = CreateHandModel("VR Main Hand Model", hands.MainAnchor);
            off = CreateHandModel("VR Off Hand Model", hands.OffAnchor);
            main.IsMainHand = true;
        }

        void OnEnable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied += ResolveCollisions;
        }

        void OnDisable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied -= ResolveCollisions;
        }

        static Vector3 RestPosition()
        {
            VRConfig config = VRSession.Config;
            return new Vector3(0f, config.HandOffsetUp, config.HandOffsetForward);
        }

        /// <summary>
        /// Runs after the hand anchors follow the controllers (each pose, including just before rendering),
        /// so a two-handed weapon follows both hands, weapons stop at walls and the body's arms follow the stopped hand.
        /// </summary>
        void ResolveCollisions()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            VRDevices devices = VRDevices.Instance;
            if (main == null || !rig || !rig.Camera || devices == null)
                return;
            Vector3 head = rig.Camera.transform.position;

            // Reason: start every pose from rest, so last pose's grip turn or wall push never carries over
            main.Root.transform.localPosition = RestPosition();
            main.Root.transform.localRotation = main.RestRotation;
            off.Root.transform.localRotation = off.RestRotation;
            Transform offAnchor = VRHands.Instance.OffAnchor;
            bool gripping = grip.AimMain(main.Root.transform, main.Spec, offAnchor, offAnchor.TransformPoint(RestPosition()));

            Resolve(main, devices.MainHand, head);
            if (gripping && off.Root.activeInHierarchy)
                grip.PlaceOffHand(main.Root.transform, off.Root.transform);
            else
                Resolve(off, devices.OffHand, head);

            if (!gripping && main.Root.activeInHierarchy && off.Root.activeInHierarchy && VRHandClash.IsWeapon(main.Spec.Model))
                clash.Resolve(main.Root.transform, main.Reach, main.RearReach, off.Root.transform, off.Spec.Model,
                              off.CollisionMesh, off.Reach, off.RearReach, devices);

            if (HandsPosed != null)
                HandsPosed();
        }

        static void Resolve(HandModel hand, VRHand device, Vector3 head)
        {
            if (!hand.Root.activeInHierarchy)
                return;
            hand.Root.transform.localPosition = RestPosition();
            // The bow is held at arm's length and drawn by the game; it never needs pushing out of walls
            float reach = hand.Spec.Model == VRWeaponMeshes.Model.Bow ? 0f : hand.Reach;
            hand.Collision.Resolve(hand.Root.transform, reach, head, device, hand.RearReach, hand.Extremities);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            foreach (Mesh mesh in meshCache.Values)
                Destroy(mesh);
        }

        void LateUpdate()
        {
            // Reason: one global drives every hand, weapon and body material (DaggerfallVR/Weapon), so the setting applies at once
            Shader.SetGlobalFloat(retroProperty, VRSession.Config.RetroShading ? 1f : 0f);

            VRWeaponSpec mainSpec = VRWeaponSpec.Plain(VRWeaponMeshes.Model.None);
            VRWeaponSpec offSpec = mainSpec;

            bool inWorld = GameManager.HasInstance && GameManager.Instance.PlayerObject;
            // Classic mode shows only Daggerfall's 2D weapon sprite and hands, like the flat game
            if (VRSession.Config.ShowWeaponModels && inWorld && !VRClassicMode.Active)
            {
                if (VRUIPanel.IsMenuMode)
                {
                    // Empty hands while pointing at menus, so the body's arms never end in stumps
                    mainSpec = VRWeaponSpec.Plain(VRWeaponMeshes.Model.OpenHand);
                    offSpec = mainSpec;
                }
                else
                {
                    ChooseModels(out mainSpec, out offSpec);
                }
            }

            UpdateGloveColour();
            Apply(main, mainSpec);
            Apply(off, offSpec);
        }

        void UpdateGloveColour()
        {
            if (appearanceVersion == VRBodyAppearance.Version)
                return;
            appearanceVersion = VRBodyAppearance.Version;
            VRBodyAppearance.Gloves.ApplyTo(main.Materials[VRWeaponMeshes.GloveSubmesh]);
            VRBodyAppearance.Gloves.ApplyTo(off.Materials[VRWeaponMeshes.GloveSubmesh]);
        }

        /// <summary>
        /// World pose of the gauntlet cuff of a visible hand model, so the body's forearm can join it.
        /// toElbow points from the wrist up the arm; outward is the back of the hand.
        /// </summary>
        public bool TryGetWrist(bool mainHand, out Vector3 wrist, out Vector3 toElbow, out Vector3 outward)
        {
            HandModel hand = mainHand ? main : off;
            wrist = toElbow = outward = Vector3.zero;
            if (hand == null || !hand.Root.activeInHierarchy || hand.Spec.Model == VRWeaponMeshes.Model.None)
                return false;

            Matrix4x4 pose = VRWeaponMeshes.HandTransform(hand.Spec.Model);
            Vector3 start = Mirror(pose.MultiplyPoint3x4(VRHandMesh.CuffStart), hand.Mirrored);
            Vector3 end = Mirror(pose.MultiplyPoint3x4(VRHandMesh.CuffEnd), hand.Mirrored);
            Vector3 back = Mirror(pose.MultiplyVector(Vector3.right), hand.Mirrored);

            Transform t = hand.Root.transform;
            wrist = t.TransformPoint(Vector3.Lerp(start, end, 0.55f));
            toElbow = t.TransformDirection(end - start).normalized;
            outward = t.TransformDirection(back).normalized;
            return true;
        }

        /// <summary>World centre and facing of an empty (open or fist) hand's palm, where a readied spell is held.</summary>
        public bool TryGetPalm(bool mainHand, out Vector3 palm, out Vector3 normal)
        {
            HandModel hand = mainHand ? main : off;
            palm = normal = Vector3.zero;
            if (hand == null || !hand.Root.activeInHierarchy)
                return false;
            VRWeaponMeshes.Model model = hand.Spec.Model;
            if (model != VRWeaponMeshes.Model.OpenHand && model != VRWeaponMeshes.Model.Fist)
                return false;
            Transform t = hand.Root.transform;
            palm = t.TransformPoint(Mirror(palmCentre, hand.Mirrored));
            normal = t.TransformDirection(Mirror(palmNormal, hand.Mirrored)).normalized;
            return true;
        }

        /// <summary>World position of the index fingertip of a visible hand model (an open hand or the hand holding an item).</summary>
        public bool TryGetFingertip(bool mainHand, out Vector3 tip)
        {
            HandModel hand = mainHand ? main : off;
            tip = Vector3.zero;
            if (hand == null || !hand.Root.activeInHierarchy || hand.Spec.Model == VRWeaponMeshes.Model.None)
                return false;
            Matrix4x4 pose = VRWeaponMeshes.HandTransform(hand.Spec.Model);
            Vector3 local = pose.MultiplyPoint3x4(VRHandMesh.IndexTip(hand.Spec.Model == VRWeaponMeshes.Model.OpenHand));
            tip = hand.Root.transform.TransformPoint(Mirror(local, hand.Mirrored));
            return true;
        }

        static Vector3 Mirror(Vector3 v, bool mirrored)
        {
            if (mirrored)
                v.x = -v.x;
            return v;
        }

        void ChooseModels(out VRWeaponSpec mainSpec, out VRWeaponSpec offSpec)
        {
            // Hands stay open unless they hold something; fists only for hand-to-hand fighting
            mainSpec = VRWeaponSpec.Plain(VRWeaponMeshes.Model.OpenHand);
            offSpec = mainSpec;

            GameManager gm = GameManager.Instance;
            WeaponManager weapons = gm.WeaponManager;
            if (!weapons || !weapons.ScreenWeapon || gm.PlayerEntity == null)
                return;

            bool spellInHand = VRSpellHand.SpellActive;
            bool equipping = weapons.EquipCountdownRightHand > 0 || weapons.EquipCountdownLeftHand > 0;
            if (!weapons.Sheathed && !spellInHand && !equipping)
            {
                FPSWeapon screen = weapons.ScreenWeapon;
                VRWeaponMeshes.Model weaponModel = VRWeaponMeshes.FromWeaponType(screen.WeaponType);
                VRWeaponSpec spec = VRWeaponStyle.Describe(weapons.CurrentWeaponItem, weaponModel, screen.MetalType);
                if (weaponModel == VRWeaponMeshes.Model.Bow)
                {
                    offSpec = spec;
                }
                else if (weaponModel == VRWeaponMeshes.Model.Fist)
                {
                    mainSpec = VRWeaponSpec.Plain(weaponModel);
                    offSpec = mainSpec;
                }
                else if (weaponModel != VRWeaponMeshes.Model.None)
                {
                    mainSpec = spec;
                }
            }

            // Reason: the shield or second weapon stays in the off hand while a spell is readied there, so casting
            // never makes it vanish; holding the off-hand grip (Ready Off Hand) puts it away or draws it again
            bool offEmpty = offSpec.Model == VRWeaponMeshes.Model.OpenHand || offSpec.Model == VRWeaponMeshes.Model.Fist;
            if (offEmpty && OffHandReady && weapons.EquipCountdownLeftHand <= 0)
            {
                VRWeaponSpec item;
                if (TryDescribeOffHandItem(weapons, gm.PlayerEntity.ItemEquipTable, out item))
                    offSpec = item;
            }

            if (grip.Engaged && mainSpec.TwoHanded)
                offSpec = VRWeaponSpec.Plain(VRWeaponMeshes.Model.Fist);
        }

        /// <summary>
        /// The shield, or the weapon in the hand Daggerfall isn't attacking with (the game shows only one weapon
        /// at a time; switching hands swaps them), as the off hand's model.
        /// </summary>
        static bool TryDescribeOffHandItem(WeaponManager weapons, ItemEquipTable equip, out VRWeaponSpec spec)
        {
            spec = default(VRWeaponSpec);
            DaggerfallUnityItem item = weapons.UsingRightHand ? equip.GetItem(EquipSlots.LeftHand) : equip.GetItem(EquipSlots.RightHand);
            if (item == null || item == weapons.CurrentWeaponItem)
                return false;
            ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;
            MetalTypes metal = helper.ConvertItemMaterialToAPIMetalType(item);
            if (item.IsShield)
            {
                spec = VRWeaponStyle.Describe(item, VRWeaponMeshes.Model.Shield, metal);
                return true;
            }
            // Reason: the game can only strike while weapons are drawn, so the second weapon comes out with the first
            if (weapons.Sheathed || item.ItemGroup != ItemGroups.Weapons || ItemEquipTable.GetItemHands(item) == ItemHands.Both)
                return false;
            VRWeaponMeshes.Model model = VRWeaponMeshes.FromWeaponType(helper.ConvertItemToAPIWeaponType(item));
            if (model == VRWeaponMeshes.Model.None || model == VRWeaponMeshes.Model.Fist || model == VRWeaponMeshes.Model.Bow)
                return false;
            spec = VRWeaponStyle.Describe(item, model, metal);
            return true;
        }

        /// <summary>Puts the off-hand shield or second weapon away, or draws it again (Ready Off Hand binding).</summary>
        public static void ToggleOffHand(VRHand hand)
        {
            // With weapons sheathed, holding the grip draws them so the second weapon comes out ready
            WeaponManager weapons = GameManager.HasInstance ? GameManager.Instance.WeaponManager : null;
            if (weapons && weapons.Sheathed && weapons.OffHandWeaponItem != null)
            {
                OffHandReady = true;
                weapons.ToggleSheath();
                VRBindingInput.Haptic(hand, 0.4f, 0.08f);
                return;
            }
            OffHandReady = !OffHandReady;
            if (DaggerfallUI.HasInstance)
                DaggerfallUI.AddHUDText(OffHandReady ? "Off hand ready" : "Off hand put away");
            VRBindingInput.Haptic(hand, 0.4f, 0.08f);
        }

        HandModel CreateHandModel(string name, Transform anchor)
        {
            HandModel hand = new HandModel();
            hand.Root = new GameObject(name);
            hand.Root.transform.SetParent(anchor, false);
            hand.Root.transform.localRotation = Quaternion.Euler(VRSession.Config.WeaponPitchOffset, 0, 0);
            hand.Filter = hand.Root.AddComponent<MeshFilter>();

            MeshRenderer renderer = hand.Root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            hand.Materials = VRWeaponLook.CreateMaterials();
            renderer.sharedMaterials = hand.Materials;

            hand.Picture = new GameObject("VR Weapon Picture");
            hand.Picture.transform.SetParent(hand.Root.transform, false);
            hand.PictureFilter = hand.Picture.AddComponent<MeshFilter>();
            MeshRenderer pictureRenderer = hand.Picture.AddComponent<MeshRenderer>();
            pictureRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pictureRenderer.receiveShadows = false;
            hand.PictureMaterial = VRWeaponLook.CreatePictureMaterial();
            pictureRenderer.sharedMaterial = hand.PictureMaterial;
            hand.Picture.SetActive(false);

            hand.Root.SetActive(false);
            return hand;
        }

        /// <summary>Builds (or reuses) a weapon mesh; meshes are shared with other users such as the sheathed weapon.</summary>
        public Mesh GetMesh(VRWeaponSpec spec, VRWeaponMeshes.BuildFlags flags)
        {
            if (spec.Magic)
                flags |= VRWeaponMeshes.BuildFlags.Magic;
            int key = ((int)spec.Model * 32 + (int)spec.Shape) * 32 + (int)flags;
            Mesh mesh;
            if (!meshCache.TryGetValue(key, out mesh))
            {
                mesh = VRWeaponMeshes.Build(spec.Model, spec.Shape, flags);
                meshCache[key] = mesh;
            }
            return mesh;
        }

        void Apply(HandModel hand, VRWeaponSpec spec)
        {
            bool visible = spec.Model != VRWeaponMeshes.Model.None;
            if (hand.Root.activeSelf != visible)
                hand.Root.SetActive(visible);
            if (!visible)
            {
                hand.Spec = spec;
                return;
            }

            // The fist mesh is modelled as a left hand; whichever hand is the right one gets the mirrored copy
            bool mirrored = hand.IsMainHand != VRSession.Config.LeftHanded;
            hand.RestRotation = GripRotation(spec.Model, mirrored);
            hand.Root.transform.localPosition = RestPosition();
            hand.Root.transform.localRotation = hand.RestRotation;
            hand.Mirrored = mirrored;
            hand.Spec = spec;
            VRWeaponLook.ApplyLook(hand.Materials, spec);
            VRWeaponLook.ApplyPictureLook(hand.PictureMaterial, spec);

            Mesh picture = VRSession.Config.PixelWeapons ? VRPixelWeapon.ForSpec(spec, this) : null;
            if (hand.Picture.activeSelf != (picture != null))
                hand.Picture.SetActive(picture != null);

            VRWeaponMeshes.BuildFlags flags = picture ? VRWeaponMeshes.BuildFlags.HandOnly : VRWeaponMeshes.BuildFlags.None;
            if (mirrored)
                flags |= VRWeaponMeshes.BuildFlags.Mirror;
            if (VRBodyAppearance.HasGauntlets)
                flags |= VRWeaponMeshes.BuildFlags.Armoured;
            // Reason: the flail head swings on its chain (VRFlailHead) and the bow string follows the draw
            // (VRBowString), so the hand models leave those parts out
            if (spec.Model == VRWeaponMeshes.Model.Flail || spec.Model == VRWeaponMeshes.Model.Bow)
                flags |= VRWeaponMeshes.BuildFlags.LooseParts;
            if (spec.Magic)
                flags |= VRWeaponMeshes.BuildFlags.Magic;

            int key = (((int)spec.Model * 32 + (int)spec.Shape) * 64 + (int)flags) * 7919 + (picture ? picture.GetInstanceID() : 0);
            if (key == hand.MeshKey)
                return;

            hand.Filter.sharedMesh = GetMesh(spec, flags);
            hand.PictureFilter.sharedMesh = picture;
            // Reason: a shield picture sits on the outside of the right fist (+X); the left hand needs it on -X like its mirrored 3D shield
            hand.Picture.transform.localScale = mirrored ? new Vector3(-1f, 1f, 1f) : Vector3.one;
            Mesh mesh = picture ? picture : hand.Filter.sharedMesh;
            hand.CollisionMesh = mesh;
            hand.MeshKey = key;
            Bounds bounds = mesh.bounds;
            if (picture && mirrored)
                bounds.center = new Vector3(-bounds.center.x, bounds.center.y, bounds.center.z);
            hand.Reach = spec.Model == VRWeaponMeshes.Model.Flail ? VRWeaponMeshes.FlailPivot.z + VRWeaponMeshes.FlailChainLength : bounds.max.z;
            hand.RearReach = spec.Model == VRWeaponMeshes.Model.Staff ? -bounds.min.z : 0f;
            bool broad = spec.Model == VRWeaponMeshes.Model.Shield || spec.Model == VRWeaponMeshes.Model.OpenHand || spec.Model == VRWeaponMeshes.Model.Fist;
            // Reason: the bow is never pushed out of walls (see Resolve), so it needs no outline
            if (broad)
                hand.Extremities = VRWeaponCollision.Extremities(bounds);
            else
                hand.Extremities = spec.Model == VRWeaponMeshes.Model.Bow ? null : VRWeaponCollision.Outline(mesh);
        }

        /// <summary>
        /// Rotation from the model's build frame (grip along +Z, cuff toward -Y) into a natural
        /// controller grip: forearm behind the hand, back of the hand outward, blade forward and up.
        /// </summary>
        static Quaternion GripRotation(VRWeaponMeshes.Model model, bool mirrored)
        {
            // Reason: a half turn about (0,1,1) maps +Z (blade) to +Y and -Y (cuff) to -Z, and flips the
            // back of the hand to the outside for both the mirrored and unmirrored mesh.
            Quaternion grip = Quaternion.AngleAxis(180f, new Vector3(0, 1, 1).normalized);
            Quaternion pitch = Quaternion.Euler(VRSession.Config.WeaponPitchOffset, 0, 0);
            switch (model)
            {
                case VRWeaponMeshes.Model.Bow:
                    // Undo the bow's built-in hand rotation so the bow stands upright with the string toward the archer
                    return pitch * Quaternion.Euler(15f, 0, 0) * grip * Quaternion.Inverse(VRWeaponMeshes.HandTransform(model).rotation);
                case VRWeaponMeshes.Model.Shield:
                    // Turn the shield face from the outside of the arm toward the front
                    return pitch * Quaternion.Euler(0, mirrored ? -50f : 50f, 0) * grip;
                default:
                    return pitch * Quaternion.Euler(35f, 0, 0) * grip;
            }
        }

    }
}
