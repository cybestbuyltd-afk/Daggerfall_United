// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Two-handed weapons (claymore, dai-katana, staff, warhammer, war axe...) can be held with both
//                  controllers: bring the off hand to the grip or haft and the weapon points along the line
//                  between the hands, with the off hand closed around it. Pull the hands apart to let go.
//                  Only the visual model is steered; attacks still come from swinging the main hand.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRTwoHandedGrip
    {
        const float engageDistance = 0.1f;          // Off hand this close to the grip takes hold
        const float releaseDistance = 0.2f;         // Off hand this far beyond the grip range lets go
        const float minHandGap = 0.05f;             // Closer than this the direction between the hands is unreliable

        float direction;                            // +1 off hand ahead of the main hand along the weapon, -1 behind
        float gripZ;                                // Where along the weapon (model Z) the off hand holds

        public bool Engaged { get; private set; }

        /// <summary>
        /// Turns the main hand model to point along the line between both hands while the off hand holds it.
        /// Expects the model at its rest rotation. Returns true while two-handed.
        /// </summary>
        public bool AimMain(Transform mainRoot, VRWeaponSpec spec, Transform offAnchor, Vector3 offHand)
        {
            Vector2 range = VRWeaponMeshes.OffHandGripRange(spec.Model, spec.Shape);
            bool allowed = VRSession.Config.TwoHandedGrip && spec.TwoHanded && range != Vector2.zero &&
                           !VRClassicMode.Active && mainRoot.gameObject.activeInHierarchy && offAnchor.gameObject.activeInHierarchy;
            if (!allowed)
            {
                Engaged = false;
                return false;
            }

            Vector3 grip = mainRoot.position;
            Vector3 toOff = offHand - grip;
            if (!Engaged)
            {
                // Take hold when the off hand is close to the weapon's grip stretch at rest
                float along = Vector3.Dot(toOff, mainRoot.forward);
                float clamped = Mathf.Clamp(along, range.x, range.y);
                Vector3 nearest = grip + mainRoot.forward * clamped;
                if (Vector3.Distance(offHand, nearest) > engageDistance || toOff.magnitude < minHandGap)
                    return false;
                Engaged = true;
                direction = clamped >= 0f ? 1f : -1f;
            }

            // Let go when the hands are pulled apart past the grip stretch, or pushed together
            float gap = toOff.magnitude;
            float maxGap = Mathf.Max(Mathf.Abs(range.x), Mathf.Abs(range.y));
            float minGap = range.x * range.y > 0f ? Mathf.Min(Mathf.Abs(range.x), Mathf.Abs(range.y)) : 0f;
            if (gap > maxGap + releaseDistance || gap < Mathf.Max(minHandGap, minGap - releaseDistance))
            {
                Engaged = false;
                return false;
            }

            // Reason: rotate by the smallest turn from the rest direction, so the blade's edge keeps the
            // twist of the main hand instead of spinning around the new axis
            Vector3 weaponDirection = toOff / gap * direction;
            mainRoot.rotation = Quaternion.FromToRotation(mainRoot.forward, weaponDirection) * mainRoot.rotation;
            gripZ = Mathf.Clamp(gap * direction, range.x, range.y);
            return true;
        }

        /// <summary>Closes the off hand around the weapon where it holds it.</summary>
        public void PlaceOffHand(Transform mainRoot, Transform offRoot)
        {
            Vector3 forward = mainRoot.forward;
            offRoot.SetPositionAndRotation(mainRoot.position + forward * gripZ, Quaternion.LookRotation(forward, offRoot.up));
        }
    }
}
