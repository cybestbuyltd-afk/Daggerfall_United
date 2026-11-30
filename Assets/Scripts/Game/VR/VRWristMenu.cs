// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Wrist menu: turn the off hand palm up toward your face and a small panel opens above it with
//                  the time, date and place, and buttons: drink a healing potion, spellbook, held map, rest,
//                  journal and inventory. Press a button with the other hand's fingertip, or point at it and pull
//                  the trigger. The panel is fixed to the hand, so it only moves when the hand does.
//                  It can't be opened by accident in a fight unless the palm is turned to the face.
//

using System;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    // Reason: runs before VRInputBridge (-200) so a trigger press on a button is consumed before it becomes "Use"
    [DefaultExecutionOrder(-205)]
    public class VRWristMenu : MonoBehaviour
    {
        const float openFacing = 0.7f;              // Palm toward the eyes (cosine) to open; it closes below closeFacing
        const float closeFacing = 0.45f;
        const float maxViewDistance = 0.75f;
        const float abovePalm = 0.11f;
        const float pressDepth = 0.03f;             // Fingertip this close to the panel counts as touching
        const float releaseDepth = 0.05f;
        const float laserReach = 1.5f;
        static readonly Vector2 buttonSize = new Vector2(0.075f, 0.032f);
        static readonly Vector2 panelCentre = new Vector2(0f, 0.012f);
        static readonly Vector2 panelSize = new Vector2(0.18f, 0.16f);
        static readonly Color panelColor = new Color(0.05f, 0.04f, 0.03f, 0.75f);
        static readonly Color buttonColor = new Color(0.32f, 0.24f, 0.12f, 0.9f);
        static readonly Color hoverColor = new Color(0.5f, 0.38f, 0.18f, 0.95f);
        static readonly Color pressedColor = new Color(0.75f, 0.58f, 0.25f, 0.95f);
        static readonly Color textColor = new Color(0.95f, 0.88f, 0.7f, 1f);

        struct Button
        {
            public string Label;
            public Vector2 Centre;
            public Action Press;
            public Material Material;
            public VRHudText Text;
        }

        Transform root;
        VRHudText timeText;
        VRHudText placeText;
        VRHudText messageText;
        Button[] buttons;
        VRPanelPointer pointer;
        bool open;
        int pressed = -1;
        int aimed = -1;
        float messageUntil;

        void Awake()
        {
            root = new GameObject("VR Wrist Menu").transform;
            root.SetParent(transform, false);

            GameObject panel = VRMaterials.CreateQuad("Panel", root, VRMaterials.CreateOverlay(panelColor, null, 10));
            panel.transform.localPosition = new Vector3(panelCentre.x, panelCentre.y, 0.002f);
            panel.transform.localScale = new Vector3(panelSize.x, panelSize.y, 1f);

            timeText = new VRHudText("Wrist Time", root, 0.014f, VRHudText.Align.Center, 13);
            timeText.Transform.localPosition = new Vector3(0f, 0.075f, 0f);
            placeText = new VRHudText("Wrist Place", root, 0.012f, VRHudText.Align.Center, 13);
            placeText.Transform.localPosition = new Vector3(0f, 0.056f, 0f);
            messageText = new VRHudText("Wrist Message", root, 0.011f, VRHudText.Align.Center, 13);
            messageText.Transform.localPosition = new Vector3(0f, -0.075f, 0f);

            buttons = new[]
            {
                MakeButton("Potion", new Vector2(-0.042f, 0.025f), DrinkHealingPotion),
                MakeButton("Spells", new Vector2(0.042f, 0.025f), () => VRInputBridge.QueueAction(InputManager.Actions.CastSpell)),
                MakeButton("Map", new Vector2(-0.042f, -0.015f), VRHeldMap.Toggle),
                MakeButton("Rest", new Vector2(0.042f, -0.015f), () => VRInputBridge.QueueAction(InputManager.Actions.Rest)),
                MakeButton("Journal", new Vector2(-0.042f, -0.055f), () => VRInputBridge.QueueAction(InputManager.Actions.LogBook)),
                MakeButton("Items", new Vector2(0.042f, -0.055f), () => VRInputBridge.QueueAction(InputManager.Actions.Inventory)),
            };
            VRPanelPointer.DepthTest(root);
            root.gameObject.SetActive(false);
            pointer = new VRPanelPointer(transform, "VR Wrist Pointer");
        }

        Button MakeButton(string label, Vector2 centre, Action press)
        {
            Material material = VRMaterials.CreateOverlay(buttonColor, null, 11);
            GameObject quad = VRMaterials.CreateQuad("Button " + label, root, material);
            quad.transform.localPosition = new Vector3(centre.x, centre.y, 0.001f);
            quad.transform.localScale = new Vector3(buttonSize.x, buttonSize.y, 1f);
            VRHudText text = new VRHudText("Label " + label, root, 0.013f, VRHudText.Align.Center, 12);
            text.Transform.localPosition = new Vector3(centre.x, centre.y, 0f);
            text.Set(label, textColor);
            return new Button { Label = label, Centre = centre, Press = press, Material = material, Text = text };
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
            open = false;
            aimed = -1;
            root.gameObject.SetActive(false);
            pointer.Hide();
        }

        /// <summary>Pointing the weapon hand at a button and pulling the trigger presses it.</summary>
        void Update()
        {
            VRDevices devices = VRDevices.Instance;
            if (!open || aimed < 0 || devices == null || !devices.MainHand.Down(VRButton.Trigger))
                return;
            VRInputBridge.Consume(true, VRButton.Trigger);
            Press(aimed, devices.MainHand);
        }

        void Place()
        {
            Vector3 wrist = Vector3.zero, toElbow = Vector3.zero, back = Vector3.zero;
            VRCameraRig rig = VRCameraRig.Instance;
            bool can = VRSession.Config.WristMenu && VRGripActions.InGameplay() && rig && rig.Camera && !VRInventoryBag.IsOpen &&
                       VRWeaponModels.Instance.TryGetWrist(false, out wrist, out toElbow, out back);
            if (!can)
            {
                SetOpen(false);
                return;
            }

            Transform head = rig.Camera.transform;
            Vector3 toHead = head.position - wrist;
            float facing = Vector3.Dot(-back, toHead.normalized);
            SetOpen(toHead.magnitude < maxViewDistance && facing > (open ? closeFacing : openFacing));
            if (!open)
                return;

            // Reason: the panel lies over the palm and turns only with the hand, never with the head
            Vector3 centre = wrist - back * abovePalm;
            Vector3 up = Vector3.ProjectOnPlane(-toElbow, back);
            if (up.sqrMagnitude < 0.0001f)
                up = Vector3.up;
            root.SetPositionAndRotation(centre, Quaternion.LookRotation(back, up));
            UpdateTexts();
            UpdateAim();
            UpdatePress();
        }

        void SetOpen(bool value)
        {
            if (open == value)
                return;
            open = value;
            pressed = -1;
            aimed = -1;
            root.gameObject.SetActive(value);
            if (!value)
                pointer.Hide();
            if (value && VRDevices.Instance != null)
                VRBindingInput.Haptic(VRDevices.Instance.OffHand, 0.15f, 0.03f);
        }

        void UpdateTexts()
        {
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            timeText.Set(now.MinTimeString() + "  " + now.DateString(), textColor);
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string place = gps.HasCurrentLocation ? gps.CurrentLocalizedLocationName : gps.CurrentLocalizedRegionName;
            placeText.Set(place, textColor);
            messageText.SetActive(Time.unscaledTime < messageUntil);
            // Reason: new letters in the date or place rebuild the shared font atlas and move every glyph;
            // Set redraws a label only when that happened, so the button words never turn into stray glyphs
            foreach (Button button in buttons)
                button.Text.Set(button.Label, textColor);
        }

        /// <summary>
        /// The button under the weapon hand's fingertip (when it is near the panel) or else its laser,
        /// highlighted and marked by the pointer so a press or trigger pull hits what you expect.
        /// </summary>
        void UpdateAim()
        {
            aimed = -1;
            Vector3 tip = root.InverseTransformPoint(Fingertip());
            if (Mathf.Abs(tip.z) < releaseDepth && OnPanel(tip))
            {
                aimed = ButtonAt(tip);
                pointer.ShowTouch(root.TransformPoint(new Vector3(tip.x, tip.y, 0f)), root, aimed >= 0);
            }
            else
            {
                Ray ray = VRHands.Instance.Pointer(true);
                Plane plane = new Plane(-root.forward, root.position);
                float enter;
                Vector3 local = Vector3.zero;
                if (plane.Raycast(ray, out enter) && enter > 0f && enter < laserReach && OnPanel(local = root.InverseTransformPoint(ray.GetPoint(enter))))
                {
                    aimed = ButtonAt(local);
                    pointer.ShowLaser(ray.origin, ray.GetPoint(enter), root, aimed >= 0);
                }
                else
                    pointer.Hide();
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                if (i != pressed)
                    buttons[i].Material.color = i == aimed ? hoverColor : buttonColor;
            }
        }

        static bool OnPanel(Vector3 local)
        {
            return Mathf.Abs(local.x - panelCentre.x) < panelSize.x * 0.5f && Mathf.Abs(local.y - panelCentre.y) < panelSize.y * 0.5f;
        }

        static Vector3 Fingertip()
        {
            Vector3 tip;
            return VRWeaponModels.Instance.TryGetFingertip(true, out tip) ? tip : VRHands.Instance.Pointer(true).origin;
        }

        int ButtonAt(Vector3 local)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector2 c = buttons[i].Centre;
                if (Mathf.Abs(local.x - c.x) < buttonSize.x * 0.5f && Mathf.Abs(local.y - c.y) < buttonSize.y * 0.5f)
                    return i;
            }
            return -1;
        }

        /// <summary>Touch: the weapon hand's index fingertip pushed onto a button.</summary>
        void UpdatePress()
        {
            Vector3 tip = root.InverseTransformPoint(Fingertip());
            int touching = ButtonAt(tip);

            // Reason: a press needs the fingertip to leave the panel before the next, so a resting finger doesn't repeat
            float depth = Mathf.Abs(tip.z);
            if (pressed >= 0 && (depth > releaseDepth || touching != pressed))
            {
                buttons[pressed].Material.color = buttonColor;
                pressed = -1;
            }
            if (pressed >= 0 || touching < 0 || depth > pressDepth)
                return;
            Press(touching, VRDevices.Instance.MainHand);
        }

        void Press(int index, VRHand hand)
        {
            pressed = index;
            buttons[index].Material.color = pressedColor;
            VRBindingInput.Haptic(hand, 0.4f, 0.04f);
            buttons[index].Press();
        }

        void ShowMessage(string text)
        {
            messageText.Set(text, textColor);
            messageText.SetActive(true);
            messageUntil = Time.unscaledTime + 2.5f;
        }

        /// <summary>Drinks the first potion that heals health, like using it from the inventory.</summary>
        void DrinkHealingPotion()
        {
            GameManager gm = GameManager.Instance;
            ItemCollection items = gm.PlayerEntity.Items;
            EntityEffectBroker broker = gm.EntityEffectBroker;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item == null || !item.IsPotion || item.PotionRecipeKey == 0)
                    continue;
                PotionRecipe recipe = broker.GetPotionRecipe(item.PotionRecipeKey);
                IEntityEffect effect = recipe != null ? broker.GetPotionRecipeEffect(recipe) : null;
                if (effect == null || effect.Key != "Heal-Health")
                    continue;

                gm.PlayerEffectManager.DrinkPotion(item);
                items.RemoveOne(item);
                ShowMessage(recipe.DisplayName);
                return;
            }
            ShowMessage("No healing potion");
        }
    }
}
