// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           "Close" button above the top-right corner of every menu. Many Daggerfall windows (rest, popups,
//                  maps) have no close button of their own and are left with Escape, which a headset player
//                  cannot reach. Pressing it taps the game's back button, so each window closes its own way.
//

using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    // Reason: runs after VRUIPanel (-150) has placed the menu and before VRLaserPointer (-140) draws the beam
    [DefaultExecutionOrder(-144)]
    public class VRMenuClose : MonoBehaviour
    {
        const float width = 0.2f;                   // Metres at the default menu size
        const float height = 0.07f;
        const float gap = 0.02f;                    // Space above the menu's top edge
        const float labelHeight = 0.032f;
        const float defaultMenuWidth = 1.6f;
        const float flashTime = 0.15f;

        static readonly Color buttonColor = new Color(0.35f, 0.12f, 0.08f, 0.95f);
        static readonly Color hoverColor = new Color(0.7f, 0.25f, 0.12f, 1f);
        static readonly Color pressColor = new Color(1f, 0.85f, 0.3f, 1f);
        static readonly Color labelColor = new Color(0.95f, 0.9f, 0.8f, 1f);

        Transform root;
        Material material;
        VRHudText label;
        bool pointerOn;
        Vector3 pointerHit;
        float flashUntil;

        public static VRMenuClose Instance { get; private set; }

        /// <summary>True while the menu laser is over the button (the laser then ends at PointerHit).</summary>
        public bool PointerOn { get { return pointerOn; } }
        public Vector3 PointerHit { get { return pointerHit; } }

        void Awake()
        {
            Instance = this;
            root = new GameObject("VR Menu Close").transform;
            root.SetParent(transform, false);
            material = VRMaterials.CreateOverlay(buttonColor, null, 4);
            GameObject quad = VRMaterials.CreateQuad("VR Menu Close Button", root, material);
            quad.transform.localScale = new Vector3(width, height, 1);
            label = new VRHudText("VR Menu Close Label", root, labelHeight, VRHudText.Align.Center, 5);
            label.Transform.localPosition = new Vector3(0, 0, -0.002f);
            label.Set("Close", labelColor);
            root.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            label.Destroy();
            if (root)
                Destroy(root.gameObject);
        }

        void LateUpdate()
        {
            pointerOn = false;
            VRUIPanel panel = VRUIPanel.Instance;
            bool show = VRUIPanel.IsMenuMode && panel && panel.Panel && panel.Panel.gameObject.activeInHierarchy && MenuOpen();
            if (root.gameObject.activeSelf != show)
                root.gameObject.SetActive(show);
            if (!show)
                return;

            Place(panel.Panel);
            bool hovered = UpdatePointer(panel);
            float now = Time.unscaledTime;
            Color color = now < flashUntil ? pressColor : hovered ? hoverColor : buttonColor;
            if (material.color != color)
                material.color = color;
        }

        static bool MenuOpen()
        {
            if (!DaggerfallUI.HasInstance)
                return false;
            IUserInterfaceWindow top = DaggerfallUI.Instance.UserInterfaceManager.TopWindow;
            return top != null && top != DaggerfallUI.Instance.DaggerfallHUD;
        }

        void Place(Transform panel)
        {
            // Reason: grows with the "Menu size" setting so it keeps its proportion to the menu
            float scale = VRSession.Config.MenuWidth / defaultMenuWidth;
            root.localScale = Vector3.one * scale;
            Vector3 corner = panel.position + panel.right * (panel.lossyScale.x * 0.5f - width * 0.5f * scale) +
                             panel.up * (panel.lossyScale.y * 0.5f + (gap + height * 0.5f) * scale);
            root.SetPositionAndRotation(corner, panel.rotation);
        }

        bool UpdatePointer(VRUIPanel panel)
        {
            VRHands hands = VRHands.Instance;
            if (!hands || !hands.MainValid)
                return false;

            Ray ray = hands.MainPointer;
            Plane plane = new Plane(-root.forward, root.position);
            float enter;
            if (!plane.Raycast(ray, out enter) || enter <= 0)
                return false;

            Vector3 hit = ray.GetPoint(enter);
            Vector3 local = root.InverseTransformPoint(hit);
            if (Mathf.Abs(local.x) > width * 0.5f || Mathf.Abs(local.y) > height * 0.5f)
                return false;

            pointerOn = true;
            pointerHit = hit;
            // Reason: Daggerfall's UI has no stacking order, so the menu must not also see the laser here
            panel.ReleasePointer();

            VRDevices devices = VRDevices.Instance;
            if (devices != null && devices.MainHand.Down(VRButton.Trigger) && Time.unscaledTime >= flashUntil)
            {
                flashUntil = Time.unscaledTime + flashTime;
                VRBindingInput.Haptic(devices.MainHand, 0.4f, 0.04f);
                InputManager.Instance.TapVirtualBack();
            }
            return true;
        }
    }
}
