// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Physical melee: swinging the main controller fast enough starts a Daggerfall attack.
//                  Swing direction (relative to the head) picks the classic attack type:
//                  sideways = slash, downward = chop, forward/upward = thrust.
//                  Where the hit lands follows the blade (VRBladeHits); the skill rolls stay Daggerfall's own.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-130)]
    public class VRMeleeSwing : MonoBehaviour
    {
        const float rearmFraction = 0.5f;
        const int requiredFastFrames = 2;
        const float diagonalRatio = 0.5f;

        class SwingState
        {
            public int FastFrames;
            public bool Armed = true;
        }

        readonly SwingState mainState = new SwingState();
        readonly SwingState offState = new SwingState();
        float nextSwingTime;

        void Update()
        {
            VRDevices devices = VRDevices.Instance;
            if (devices == null || !devices.HeadValid || !CanSwing())
            {
                mainState.FastFrames = 0;
                offState.FastFrames = 0;
                return;
            }

            // Reason: with a second weapon in the off hand, swinging that hand strikes with it (dual wielding);
            // both hands share one cooldown because the game runs a single attack at a time
            if (!TrySwing(devices, devices.MainHand, mainState, false))
            {
                VRWeaponModels models = VRWeaponModels.Instance;
                if (models && models.OffHoldsWeapon)
                    TrySwing(devices, devices.OffHand, offState, true);
                else
                    offState.FastFrames = 0;
            }
        }

        bool TrySwing(VRDevices devices, VRHand hand, SwingState state, bool offHand)
        {
            if (!hand.Valid)
                return false;

            VRConfig config = VRSession.Config;
            // Velocity relative to where the head faces: x = right, y = up, z = forward
            Vector3 velocity = Quaternion.Inverse(devices.HeadRotation) * hand.Velocity;
            float speed = velocity.magnitude;

            if (!state.Armed)
            {
                if (speed < config.SwingSpeedThreshold * rearmFraction)
                    state.Armed = true;
                return false;
            }

            state.FastFrames = speed > config.SwingSpeedThreshold ? state.FastFrames + 1 : 0;
            if (state.FastFrames < requiredFastFrames || Time.time < nextSwingTime)
                return false;

            WeaponManager weapons = GameManager.Instance.WeaponManager;
            if (weapons.IsAttacking)
                return false;

            weapons.RequestExternalAttack(ToDirection(velocity), offHand);
            VRBladeHits.NotifySwing(offHand, speed);
            state.Armed = false;
            state.FastFrames = 0;
            nextSwingTime = Time.time + config.SwingCooldown;

            if (config.Haptics)
                hand.Haptic(0.6f, 0.08f);
            return true;
        }

        static bool CanSwing()
        {
            // Classic mode attacks with the trigger instead (see VRInputBridge)
            // Arm-swing walking moves the hands fast without meaning to strike
            if (!GameManager.HasInstance || VRUIPanel.IsMenuMode || VRClassicMode.Active || VRArmSwing.Active || VRHandClimb.Holding)
                return false;

            GameManager gm = GameManager.Instance;
            WeaponManager weapons = gm.WeaponManager;
            if (!weapons || weapons.Sheathed || !weapons.ScreenWeapon)
                return false;
            if (weapons.ScreenWeapon.WeaponType == WeaponTypes.Bow)
                return false;
            if (gm.PlayerEffectManager && gm.PlayerEffectManager.HasReadySpell)
                return false;
            // Reason: the ready spell is cleared as soon as the cast starts, so without this a cast-and-swing
            // gesture queued a sword attack while the casting hands were still on screen
            if (gm.PlayerSpellCasting && gm.PlayerSpellCasting.IsPlayingAnim)
                return false;
            return !gm.PlayerEntity.IsParalyzed;
        }

        static WeaponManager.MouseDirections ToDirection(Vector3 v)
        {
            // Mostly forward motion is a stab, which Daggerfall maps to an upward mouse gesture
            if (v.z > 0 && v.z > Mathf.Abs(v.x) && v.z > Mathf.Abs(v.y))
                return WeaponManager.MouseDirections.Up;

            float ax = Mathf.Abs(v.x);
            float ay = Mathf.Abs(v.y);
            bool diagonal = Mathf.Min(ax, ay) > Mathf.Max(ax, ay) * diagonalRatio;

            if (diagonal)
            {
                if (v.y > 0)
                    return v.x > 0 ? WeaponManager.MouseDirections.UpRight : WeaponManager.MouseDirections.UpLeft;
                return v.x > 0 ? WeaponManager.MouseDirections.DownRight : WeaponManager.MouseDirections.DownLeft;
            }

            if (ax > ay)
                return v.x > 0 ? WeaponManager.MouseDirections.Right : WeaponManager.MouseDirections.Left;
            return v.y > 0 ? WeaponManager.MouseDirections.Up : WeaponManager.MouseDirections.Down;
        }
    }
}
