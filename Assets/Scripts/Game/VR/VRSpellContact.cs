// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Physical spell release. A touch spell goes off when the hand holding it touches a creature or
//                  person; any other aimed spell can be thrown: a fast forward flick of the hand holding it
//                  releases it along the throw. Both go through Daggerfall's normal cast (skill, cost, animation),
//                  only the aim comes from the hand.
//

using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-104)]
    public class VRSpellContact : MonoBehaviour
    {
        const float touchRadius = 0.14f;
        const float throwSpeed = 2.2f;              // m/s of hand speed (relative to the head) that counts as a throw
        const float throwForwardShare = 0.6f;       // Most of the motion must be away from the body
        const float aimHoldTime = 0.6f;             // Missiles spawn at the animation's release frame, a little later
        const float retryDelay = 0.5f;

        static Ray aim;
        static float aimTime = -10f;
        static readonly Collider[] overlaps = new Collider[16];

        float nextAttempt;

        /// <summary>Aim of a spell just released by touch or throw.</summary>
        public static bool TryGetAim(out Ray ray)
        {
            ray = aim;
            return Time.time - aimTime < aimHoldTime;
        }

        void Update()
        {
            if (Time.time < nextAttempt || !CanRelease())
                return;
            VRDevices devices = VRDevices.Instance;
            if (TryHand(devices, true) || TryHand(devices, false))
                nextAttempt = Time.time + retryDelay;
        }

        static bool CanRelease()
        {
            if (!VRHandSpells.Enabled || VRUIPanel.IsMenuMode || GameManager.IsGamePaused || !GameManager.HasInstance)
                return false;
            GameManager gm = GameManager.Instance;
            return gm.PlayerObject && gm.PlayerSpellCasting && !gm.PlayerSpellCasting.IsPlayingAnim && !VRArmSwing.Active;
        }

        static bool TryHand(VRDevices devices, bool main)
        {
            EntityEffectBundle spell = VRHandSpells.SpellIn(main);
            if (spell == null)
                return false;
            VRHand hand = main ? devices.MainHand : devices.OffHand;
            if (!hand.Valid)
                return false;

            Vector3 palm = Palm(main);
            VRConfig config = VRSession.Config;
            if (spell.Settings.TargetType == TargetTypes.ByTouch)
                return config.TouchSpellsOnContact && TryTouch(main, palm, hand);
            if (spell.Settings.TargetType == TargetTypes.CasterOnly)
                return false;
            return config.ThrowSpells && TryThrow(main, palm, hand, devices);
        }

        static bool TryTouch(bool main, Vector3 palm, VRHand hand)
        {
            int count = Physics.OverlapSphereNonAlloc(palm, touchRadius, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                DaggerfallEntityBehaviour target = overlaps[i].GetComponentInParent<DaggerfallEntityBehaviour>();
                if (!target || target == GameManager.Instance.PlayerEntityBehaviour)
                    continue;
                Vector3 centre = overlaps[i].bounds.center;
                Vector3 direction = centre - palm;
                if (direction.sqrMagnitude < 0.0001f)
                    direction = VRHands.Instance.Pointer(main).direction;
                Release(main, new Ray(palm, direction.normalized), hand);
                return true;
            }
            return false;
        }

        static bool TryThrow(bool main, Vector3 palm, VRHand hand, VRDevices devices)
        {
            // Velocity relative to where the head faces: z = away from the body
            Vector3 local = Quaternion.Inverse(devices.HeadRotation) * hand.Velocity;
            float speed = local.magnitude;
            if (speed < throwSpeed || local.z < speed * throwForwardShare)
                return false;
            Vector3 direction = VRCameraRig.Instance.TrackingToWorldRotation(Quaternion.identity) * hand.Velocity.normalized;
            Release(main, new Ray(palm, direction), hand);
            return true;
        }

        static void Release(bool main, Ray ray, VRHand hand)
        {
            if (!VRHandSpells.PrepareRelease(main))
                return;
            aim = ray;
            aimTime = Time.time;
            VRInputBridge.QueueAction(InputManager.Actions.ActivateCenterObject);
            VRBindingInput.Haptic(hand, 0.5f, 0.06f);
        }

        static Vector3 Palm(bool main)
        {
            Vector3 palm, normal;
            VRWeaponModels models = VRWeaponModels.Instance;
            if (models && models.TryGetPalm(main, out palm, out normal))
                return palm + normal * 0.04f;
            return VRHands.Instance.Pointer(main).origin;
        }
    }
}
