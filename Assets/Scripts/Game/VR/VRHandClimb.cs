// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Hand climbing: squeeze the grip with a hand against a wall to take hold. While either hand holds
//                  on, the player climbs as if pushing forward into the wall in the flat game, so Daggerfall's own
//                  climbing (skill checks, slipping, falling) still decides whether it works. Pushing the gripping
//                  hand up climbs back down; letting go of both grips drops off.
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRHandClimb
    {
        const float grabRadius = 0.07f;
        const float climbDownSpeed = 0.5f;          // Gripping hand moving up this fast (m/s) climbs down

        static readonly Collider[] overlaps = new Collider[16];
        static bool mainHolding;
        static bool offHolding;
        static int worldMask = -1;

        public static bool Holding { get { return mainHolding || offHolding; } }

        /// <summary>Takes hold if the hand is against solid scenery (not a creature, door or item).</summary>
        public static bool TryGrab(bool mainHand, VRHand hand)
        {
            if (!VRSession.Config.HandClimbing || !CanClimb())
                return false;
            Transform anchor = mainHand ? VRHands.Instance.MainAnchor : VRHands.Instance.OffAnchor;
            if (!TouchesWall(anchor.position))
                return false;
            if (mainHand)
                mainHolding = true;
            else
                offHolding = true;
            Debug.LogFormat("DaggerfallVR: {0} hand took hold of a wall to climb", mainHand ? "weapon" : "off");
            VRBindingInput.Haptic(hand, 0.35f, 0.05f);
            return true;
        }

        public static void Release(bool mainHand)
        {
            if (mainHand)
                mainHolding = false;
            else
                offHolding = false;
        }

        public static void ReleaseAll()
        {
            mainHolding = offHolding = false;
        }

        /// <summary>Movement the climb adds this frame: forward into the wall climbs up, back climbs down.</summary>
        public static bool TryGetClimbAction(VRDevices devices, out InputManager.Actions action)
        {
            action = InputManager.Actions.MoveForwards;
            if (!Holding)
                return false;
            if (!CanClimb())
            {
                ReleaseAll();
                return false;
            }
            float up = 0f;
            int hands = 0;
            if (mainHolding && devices.MainHand.Valid)
            {
                up += devices.MainHand.Velocity.y;
                hands++;
            }
            if (offHolding && devices.OffHand.Valid)
            {
                up += devices.OffHand.Velocity.y;
                hands++;
            }
            if (hands > 0 && up / hands > climbDownSpeed)
                action = InputManager.Actions.MoveBackwards;
            return true;
        }

        static bool CanClimb()
        {
            if (!GameManager.HasInstance || !GameManager.Instance.PlayerMotor)
                return false;
            PlayerMotor motor = GameManager.Instance.PlayerMotor;
            return !motor.IsRiding && !motor.IsLevitating && !GameManager.Instance.PlayerEntity.IsParalyzed;
        }

        static bool TouchesWall(Vector3 position)
        {
            if (worldMask == -1)
                worldMask = ~((1 << LayerMask.NameToLayer("Player")) | (1 << LayerMask.NameToLayer("Ignore Raycast")));
            int count = Physics.OverlapSphereNonAlloc(position, grabRadius, overlaps, worldMask, QueryTriggerInteraction.Ignore);
            bool scenery = false;
            for (int i = 0; i < count && !scenery; i++)
                scenery = IsScenery(overlaps[i]);
            if (scenery && FacesWall(position))
                return true;

            // Reason: a hand pushed into the wall, or held just in front of it, misses the wall's mesh with the overlap
            RaycastHit hit;
            return VRHandReach.TryProbe(position, h => !h.collider.isTrigger && Mathf.Abs(h.normal.y) < 0.5f && IsScenery(h.collider), out hit);
        }

        static bool IsScenery(Collider c)
        {
            return !c.GetComponentInParent<DaggerfallEntityBehaviour>() && !c.GetComponentInParent<DaggerfallActionDoor>() &&
                   !c.GetComponentInParent<DaggerfallLoot>() && !c.GetComponentInParent<MobilePersonNPC>();
        }

        /// <summary>
        /// The surface by the hand must be steep: a hand resting on the floor or a table isn't holding a wall.
        /// </summary>
        // Reason: closest-point queries don't work on the non-convex mesh colliders the world is built from, so the
        // surface is probed with short horizontal rays from the body's side of the hand
        static bool FacesWall(Vector3 hand)
        {
            Transform head = VRCameraRig.Instance && VRCameraRig.Instance.Camera ? VRCameraRig.Instance.Camera.transform : null;
            if (!head)
                return false;
            Vector3 outward = Vector3.ProjectOnPlane(hand - head.position, Vector3.up);
            if (outward.sqrMagnitude < 0.0025f)
                outward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            outward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3[] directions = { outward, (outward + side).normalized, (outward - side).normalized };
            foreach (Vector3 direction in directions)
            {
                RaycastHit hit;
                if (Physics.Raycast(hand - direction * 0.12f, direction, out hit, 0.12f + grabRadius * 1.5f, worldMask, QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(hit.normal.y) < 0.5f && IsScenery(hit.collider))
                    return true;
            }
            return false;
        }
    }
}
