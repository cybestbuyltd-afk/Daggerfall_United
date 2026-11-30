// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Arm-swing walking (Locomotion = 2): hold both grips and swing the arms like walking or running.
//                  The faster the swing, the faster the walk, toward where the head looks; a vigorous swing runs.
//                  Many players find this kinder to the stomach than the thumbstick, as the body moves too.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRArmSwing
    {
        const float startSpeed = 0.25f;             // Average hand speed (m/s) below which the player stands
        const float fullSpeed = 1.4f;               // Hand speed for full walking speed
        const float runShare = 0.9f;
        const float smoothing = 6f;

        static float pace;

        /// <summary>True while both grips are held for arm swinging (other grip actions and melee swings pause).</summary>
        public static bool Active { get; private set; }

        public static void SetActive(bool active)
        {
            if (!active)
                pace = 0f;
            Active = active;
        }

        /// <summary>Forward walking amount 0-1 from the arm swing, and whether it is fast enough to run.</summary>
        public static bool TryGetMove(VRDevices devices, out float forward, out bool run)
        {
            forward = 0f;
            run = false;
            if (!Active || !devices.MainHand.Valid || !devices.OffHand.Valid)
                return false;

            // Reason: vertical speed alone ignores reaching sideways or forward, which isn't walking
            float swing = (Mathf.Abs(devices.MainHand.Velocity.y) + Mathf.Abs(devices.OffHand.Velocity.y)) * 0.5f;
            float target = Mathf.Clamp01((swing - startSpeed) / (fullSpeed - startSpeed));
            pace = Mathf.Lerp(pace, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));
            forward = pace;
            run = pace > runShare;
            return pace > 0.05f;
        }
    }
}
