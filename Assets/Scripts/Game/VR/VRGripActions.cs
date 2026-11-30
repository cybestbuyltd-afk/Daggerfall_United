// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Decides what a grip squeeze means from where the hand is, before the button's own binding runs.
//                  In order: both grips held for arm-swing walking, the bag (VRInventoryBag: off hand over the
//                  shoulder opens it, weapon hand takes an item), a holster (VRHolsters), touching something usable (VRHandGrab),
//                  against a wall to climb (VRHandClimb), the weapon hand at the hip or back to draw / sheathe
//                  (body holster), and otherwise an empty hand may start drawing a spell sign (VRSpellGestures).
//                  A press used here is consumed, so its tap and hold bindings don't also fire.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-210)]
    public class VRGripActions : MonoBehaviour
    {
        const float holsterReach = 0.2f;

        bool mainTaken;
        bool offTaken;

        /// <summary>Physical interactions only run in immersive gameplay; classic mode keeps flat-game controls.</summary>
        public static bool InGameplay()
        {
            if (VRClassicMode.Active || VRUIPanel.IsMenuMode || GameManager.IsGamePaused || !GameManager.HasInstance)
                return false;
            GameManager gm = GameManager.Instance;
            return gm.PlayerObject && gm.PlayerEntity != null && VRHands.Instance && VRDevices.Instance != null;
        }

        void Update()
        {
            VRDevices devices = VRDevices.Instance;
            VRSpellGestures gestures = VRSpellGestures.Instance;
            if (!InGameplay() || !gestures)
            {
                LogIgnoredGrip(devices, gestures);
                Reset(gestures);
                return;
            }

            VRHand main = devices.MainHand;
            VRHand off = devices.OffHand;
            // Reason: with the bag out the off grip is holding it, so a weapon-hand grip is taking an item, not walking
            bool armSwing = VRSession.Config.Locomotion == VRConfig.LocomotionArmSwing && !VRInventoryBag.IsOpen &&
                            main.Held(VRButton.Grip) && off.Held(VRButton.Grip);
            if (armSwing)
            {
                // Reason: both presses belong to walking; anything one of them started on its own is cancelled
                if (!VRArmSwing.Active)
                {
                    gestures.CancelAll();
                    VRHandClimb.ReleaseAll();
                }
                VRArmSwing.SetActive(true);
                VRInputBridge.Consume(true, VRButton.Grip);
                VRInputBridge.Consume(false, VRButton.Grip);
                return;
            }
            if (VRArmSwing.Active && (main.Held(VRButton.Grip) || off.Held(VRButton.Grip)))
            {
                // Still letting go of the second grip after walking
                VRInputBridge.Consume(true, VRButton.Grip);
                VRInputBridge.Consume(false, VRButton.Grip);
                return;
            }
            VRArmSwing.SetActive(false);

            HandleHand(true, main, ref mainTaken, devices, gestures);
            HandleHand(false, off, ref offTaken, devices, gestures);
        }

        static void HandleHand(bool isMain, VRHand hand, ref bool taken, VRDevices devices, VRSpellGestures gestures)
        {
            if (!hand.Valid)
                return;
            if (hand.Down(VRButton.Grip))
            {
                taken = (isMain ? VRInventoryBag.TryTake(hand) : VRInventoryBag.TryOpen(hand)) ||
                        (isMain && VRHolsters.TryGrab(hand)) ||
                        VRHandGrab.TryGrab(isMain, hand) || VRHandClimb.TryGrab(isMain, hand) || (isMain && TryHolster(hand));
                if (taken)
                {
                    VRInputBridge.Consume(isMain, VRButton.Grip);
                }
                else
                {
                    if (VRSession.Config.HandInteraction || VRSession.Config.HandClimbing)
                        Debug.LogFormat("DaggerfallVR: {0} grip found nothing to use or climb (near: {1})", isMain ? "weapon hand" : "off hand", VRHandGrab.DescribeNearby(isMain));
                    gestures.Begin(isMain, devices);
                }
            }
            else if (hand.Held(VRButton.Grip))
            {
                if (!taken && gestures.Track(isMain, devices))
                    VRInputBridge.Consume(isMain, VRButton.Grip);
            }
            else if (hand.Up(VRButton.Grip))
            {
                VRHandClimb.Release(isMain);
                VRInventoryBag.Release(isMain);
                gestures.End(isMain, devices);
                taken = false;
            }
        }

        /// <summary>Weapon hand on the hilt at the hip or back: draws the weapon, or puts it back there.</summary>
        static bool TryHolster(VRHand hand)
        {
            if (!VRSession.Config.BodyHolsters || VRSpellHand.SpellActive)
                return false;
            WeaponManager weapons = GameManager.Instance.WeaponManager;
            Vector3 hilt;
            if (!weapons || !VRSheathedWeapon.TryGetHolster(out hilt))
                return false;
            if (Vector3.Distance(VRHands.Instance.MainAnchor.position, hilt) > holsterReach)
                return false;
            weapons.ToggleSheath();
            VRBindingInput.Haptic(hand, 0.6f, 0.1f);
            return true;
        }

        /// <summary>Says in the log why a grip squeezed during play did nothing physical.</summary>
        static void LogIgnoredGrip(VRDevices devices, VRSpellGestures gestures)
        {
            if (devices == null || VRUIPanel.IsMenuMode || GameManager.IsGamePaused)
                return;
            if (!devices.MainHand.Down(VRButton.Grip) && !devices.OffHand.Down(VRButton.Grip))
                return;
            string reason = VRClassicMode.Active ? "classic mode is on" : !gestures ? "spell gestures component missing" : "hands or player not ready";
            Debug.LogFormat("DaggerfallVR: grip used its button binding only ({0})", reason);
        }

        void Reset(VRSpellGestures gestures)
        {
            if (gestures)
                gestures.CancelAll();
            VRHandClimb.ReleaseAll();
            VRArmSwing.SetActive(false);
            mainTaken = offTaken = false;
        }

        void OnDisable()
        {
            Reset(VRSpellGestures.Instance);
        }
    }
}
