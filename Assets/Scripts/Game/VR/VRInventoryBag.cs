// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           A bag over the off-hand shoulder: reach back there and squeeze the off-hand grip to pull it out;
//                  it stays in that hand until you let go. Above it the inventory shows as a panel (VRBagPanel).
//                  With the weapon hand, squeeze the grip on an item to take it out, then let go:
//                    - back over the bag or panel: it goes back in,
//                    - at a holster (weapons): it is holstered there,
//                    - anywhere else: it is equipped (weapons are drawn) or used (potions, books, drugs, lights).
//                  Pointing the laser at an item and pulling the trigger equips or uses it straight away; tabs and
//                  page arrows are pressed with the fingertip or the laser and trigger.
//

using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    // Reason: runs before VRInputBridge (-200) so a trigger press on the panel is consumed before it becomes "Use"
    [DefaultExecutionOrder(-205)]
    public class VRInventoryBag : MonoBehaviour
    {
        const float shoulderReach = 0.24f;
        const float panelAboveHand = 0.2f;
        const float putBackReach = 0.2f;
        const float fingerDepth = 0.04f;           // Fingertip this close to the panel points at what is under it
        const float pressDepth = 0.025f;           // ...and this close presses a tab or arrow
        const float releaseDepth = 0.045f;
        const float laserReach = 1.5f;
        public static VRInventoryBag Instance { get; private set; }
        public static bool IsOpen { get { return Instance && Instance.open; } }

        Transform bag;
        VRBagPanel panel;
        VRPanelPointer pointer;
        Transform heldIcon;
        Material heldMaterial;
        DaggerfallUnityItem held;
        bool open;
        int aimed = VRBagPanel.None;
        bool laserAim;
        int pressed = VRBagPanel.None;

        void Awake()
        {
            Instance = this;
            bag = new GameObject("VR Bag").transform;
            bag.SetParent(transform, false);
            bag.gameObject.AddComponent<MeshFilter>().sharedMesh = VRBagLook.BuildMesh();
            MeshRenderer renderer = bag.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = VRBagLook.CreateMaterials();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bag.gameObject.SetActive(false);

            panel = new VRBagPanel(transform);
            VRPanelPointer.DepthTest(panel.Root);
            panel.SetActive(false);
            pointer = new VRPanelPointer(transform, "VR Bag Pointer");

            heldMaterial = VRMaterials.CreateOverlay(Color.white, null, 15);
            heldIcon = VRMaterials.CreateQuad("VR Bag Held Item", transform, heldMaterial).transform;
            heldIcon.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed += Place;
        }

        void Start()
        {
            // Reason: VRWeaponModels may be added after this component's OnEnable ran
            if (VRWeaponModels.Instance)
            {
                VRWeaponModels.Instance.HandsPosed -= Place;
                VRWeaponModels.Instance.HandsPosed += Place;
            }
        }

        void OnDisable()
        {
            if (VRWeaponModels.Instance)
                VRWeaponModels.Instance.HandsPosed -= Place;
            Close();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        static bool Allowed
        {
            get { return VRSession.Config.InventoryBag && VRGripActions.InGameplay(); }
        }

        /// <summary>Off-hand grip reaching back over its shoulder pulls the bag out.</summary>
        public static bool TryOpen(VRHand hand)
        {
            VRInventoryBag self = Instance;
            if (!self || self.open || !Allowed)
                return false;
            Vector3 shoulder;
            if (!VRBodyFrame.TryGetPoint(new Vector3(VRBodyFrame.OffSide * 0.13f, -0.14f, 0.5f), out shoulder))
                return false;
            if (Vector3.Distance(VRHands.Instance.OffAnchor.position, shoulder) > shoulderReach)
                return false;
            self.open = true;
            self.bag.gameObject.SetActive(true);
            self.panel.SetActive(true);
            VRBindingInput.Haptic(hand, 0.5f, 0.08f);
            Debug.Log("DaggerfallVR: bag taken out");
            return true;
        }

        /// <summary>Weapon-hand grip on an item in the panel takes it out.</summary>
        public static bool TryTake(VRHand hand)
        {
            VRInventoryBag self = Instance;
            if (!self || !self.open || self.held != null)
                return false;
            DaggerfallUnityItem item = self.panel.ItemAt(self.aimed);
            if (item == null)
                return false;
            self.held = item;
            ImageData image = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(item);
            self.heldMaterial.mainTexture = image.texture;
            float aspect = image.height > 0 ? (float)image.width / image.height : 1f;
            self.heldIcon.localScale = aspect >= 1f ? new Vector3(0.09f, 0.09f / aspect, 1f) : new Vector3(0.09f * aspect, 0.09f, 1f);
            self.heldIcon.gameObject.SetActive(image.texture);
            VRBindingInput.Haptic(hand, 0.35f, 0.05f);
            return true;
        }

        /// <summary>A grip let go: the weapon hand drops what it took, the off hand puts the bag away.</summary>
        public static void Release(bool mainHand)
        {
            VRInventoryBag self = Instance;
            if (!self || !self.open)
                return;
            if (!mainHand)
            {
                self.Close();
                return;
            }
            if (self.held == null)
                return;
            DaggerfallUnityItem item = self.held;
            self.DropHeld();
            Vector3 hand = VRHands.Instance.MainAnchor.position;
            bool overBag = Vector3.Distance(hand, self.panel.Root.position) < putBackReach ||
                           Vector3.Distance(hand, self.bag.position) < putBackReach;
            if (overBag || !StillCarried(item))
                return;
            if (!VRHolsters.TryStore(hand, item))
                self.EquipOrUse(item);
        }

        static bool StillCarried(DaggerfallUnityItem item)
        {
            return GameManager.Instance.PlayerEntity.Items.GetItem(item.UID) != null;
        }

        void EquipOrUse(DaggerfallUnityItem item)
        {
            string name = item.LongName;
            if (VRItemActions.CanEquip(item))
            {
                if (VRItemActions.Equip(item))
                    panel.ShowMessage("Equipped " + name);
            }
            else if (!VRItemActions.Use(item))
            {
                panel.ShowMessage("Use it from the inventory");
            }
            Debug.LogFormat("DaggerfallVR: took {0} from the bag", name);
        }

        void DropHeld()
        {
            held = null;
            heldIcon.gameObject.SetActive(false);
        }

        void Close()
        {
            if (!open)
                return;
            open = false;
            DropHeld();
            aimed = pressed = VRBagPanel.None;
            bag.gameObject.SetActive(false);
            panel.SetActive(false);
            pointer.Hide();
        }

        /// <summary>Laser and trigger on the panel: tabs and arrows are pressed, items equipped or used at once.</summary>
        void Update()
        {
            VRDevices devices = VRDevices.Instance;
            if (!open || !laserAim || aimed == VRBagPanel.None || held != null || devices == null || !devices.MainHand.Down(VRButton.Trigger))
                return;
            VRInputBridge.Consume(true, VRButton.Trigger);
            VRBindingInput.Haptic(devices.MainHand, 0.4f, 0.04f);
            if (VRBagPanel.IsButton(aimed))
            {
                panel.Press(aimed);
                return;
            }
            DaggerfallUnityItem item = panel.ItemAt(aimed);
            if (item != null)
                EquipOrUse(item);
        }

        void Place()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            VRDevices devices = VRDevices.Instance;
            if (!open)
                return;
            if (!Allowed || !rig || !rig.Camera || devices == null || !devices.OffHand.Valid)
            {
                Close();
                return;
            }

            Transform off = VRHands.Instance.OffAnchor;
            Vector3 bagFacing = Vector3.ProjectOnPlane(off.forward, Vector3.up);
            if (bagFacing.sqrMagnitude < 0.0001f)
                bagFacing = Vector3.forward;
            // Reason: the model's origin is the top of its strap, so the bag hangs from the hand holding it
            bag.SetPositionAndRotation(off.position, Quaternion.LookRotation(bagFacing));
            // Reason: the panel faces the head's position, not its direction, so turning the head never moves it
            Vector3 centre = off.position + Vector3.up * panelAboveHand;
            Vector3 away = centre - rig.Camera.transform.position;
            if (away.sqrMagnitude > 0.0001f)
                panel.Root.SetPositionAndRotation(centre, Quaternion.LookRotation(away, Vector3.up));

            UpdateAim();
            panel.SetHover(aimed);
            panel.Update();

            if (held != null)
            {
                Transform main = VRHands.Instance.MainAnchor;
                heldIcon.SetPositionAndRotation(main.position + main.forward * 0.05f, panel.Root.rotation);
            }
        }

        /// <summary>The fingertip near the panel points at what is under it; otherwise the weapon hand's laser.</summary>
        void UpdateAim()
        {
            Vector3 tipWorld;
            if (!VRWeaponModels.Instance.TryGetFingertip(true, out tipWorld))
                tipWorld = VRHands.Instance.Pointer(true).origin;
            Vector3 tip = panel.Root.InverseTransformPoint(tipWorld);
            float depth = Mathf.Abs(tip.z);
            int touching = depth < fingerDepth ? panel.HitTest(tip) : VRBagPanel.None;

            if (pressed != VRBagPanel.None && (depth > releaseDepth || touching != pressed))
                pressed = VRBagPanel.None;
            // Reason: a fingertip on the panel (even between slots) is touching, so the laser stays off
            if (depth < fingerDepth && VRBagPanel.Contains(tip))
            {
                aimed = touching;
                laserAim = false;
                pointer.ShowTouch(panel.Root.TransformPoint(new Vector3(tip.x, tip.y, 0f)), panel.Root, touching != VRBagPanel.None);
                if (touching != VRBagPanel.None && pressed == VRBagPanel.None && depth < pressDepth && VRBagPanel.IsButton(touching))
                {
                    pressed = touching;
                    panel.Press(touching);
                    VRBindingInput.Haptic(VRDevices.Instance.MainHand, 0.4f, 0.04f);
                }
                return;
            }

            aimed = VRBagPanel.None;
            laserAim = true;
            Ray ray = VRHands.Instance.Pointer(true);
            Plane plane = new Plane(-panel.Root.forward, panel.Root.position);
            float enter;
            Vector3 local = Vector3.zero;
            bool onPanel = plane.Raycast(ray, out enter) && enter > 0f && enter < laserReach &&
                           VRBagPanel.Contains(local = panel.Root.InverseTransformPoint(ray.GetPoint(enter)));
            if (onPanel)
                aimed = panel.HitTest(local);
            if (onPanel)
                pointer.ShowLaser(ray.origin, ray.GetPoint(enter), panel.Root, aimed != VRBagPanel.None);
            else
                pointer.Hide();
        }
    }
}
