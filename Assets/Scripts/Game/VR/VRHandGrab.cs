// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Using things by touching them: squeeze the grip with a hand on a door, lever, chest, corpse,
//                  loot pile or person to use it, and push a closed door with an open hand to open it. Each goes
//                  through Daggerfall's normal activation (locks, quests, steal / info / talk modes), aimed at the
//                  touched spot instead of along the laser.
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-205)]
    public class VRHandGrab : MonoBehaviour
    {
        const float grabRadius = 0.12f;
        const float pushRadius = 0.08f;
        const float pushSpeed = 0.6f;               // Open hand moving at least this fast (m/s) pushes
        const float pushCooldown = 1.2f;
        const float rayBack = 0.5f;                 // Activation ray starts this far before the touched spot

        static readonly Collider[] overlaps = new Collider[24];
        static int mask = -1;
        float nextPush;

        /// <summary>Uses whatever usable object the hand is touching; false if there is none.</summary>
        public static bool TryGrab(bool mainHand, VRHand hand)
        {
            if (!VRSession.Config.HandInteraction)
                return false;
            Vector3 position = (mainHand ? VRHands.Instance.MainAnchor : VRHands.Instance.OffAnchor).position;
            Vector3 point;
            Collider target;
            if (!FindUsable(position, grabRadius, false, out point, out target))
                return false;
            Debug.LogFormat("DaggerfallVR: {0} hand grabbed '{1}'{2}", mainHand ? "weapon" : "off", target.name,
                GameManager.Instance.PlayerEffectManager.HasReadySpell ? " (a readied spell may take the press instead)" : "");
            Activate(point, hand);
            return true;
        }

        /// <summary>What the hand was near when a grip found nothing to use or climb, for the log.</summary>
        public static string DescribeNearby(bool mainHand)
        {
            Vector3 position = (mainHand ? VRHands.Instance.MainAnchor : VRHands.Instance.OffAnchor).position;
            int count = Physics.OverlapSphereNonAlloc(position, grabRadius, overlaps, Mask(), QueryTriggerInteraction.Collide);
            return VRHandReach.Describe(position, overlaps, count);
        }

        void Update()
        {
            if (!VRSession.Config.HandInteraction || Time.time < nextPush || !VRGripActions.InGameplay())
                return;
            VRDevices devices = VRDevices.Instance;
            if (TryPush(devices, true) || TryPush(devices, false))
                nextPush = Time.time + pushCooldown;
        }

        static bool TryPush(VRDevices devices, bool mainHand)
        {
            VRHand hand = mainHand ? devices.MainHand : devices.OffHand;
            VRWeaponModels models = VRWeaponModels.Instance;
            if (!hand.Valid || !models || hand.Velocity.magnitude < pushSpeed)
                return false;
            Vector3 palm, normal;
            if (!models.TryGetPalm(mainHand, out palm, out normal))
                return false;
            Vector3 point;
            Collider door;
            if (!FindUsable(palm, pushRadius, true, out point, out door))
                return false;

            // Only a shove away from the body opens it; pulling the hand back past a door doesn't
            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return false;
            Vector3 away = Vector3.ProjectOnPlane(palm - rig.Camera.transform.position, Vector3.up);
            Vector3 velocity = rig.TrackingToWorldRotation(Quaternion.identity) * hand.Velocity;
            if (away.sqrMagnitude < 0.0001f || Vector3.Dot(velocity, away.normalized) < pushSpeed)
                return false;
            Activate(point, hand);
            return true;
        }

        static void Activate(Vector3 point, VRHand hand)
        {
            VRCameraRig rig = VRCameraRig.Instance;
            Vector3 head = rig && rig.Camera ? rig.Camera.transform.position : point - Vector3.forward;
            Vector3 direction = point - head;
            if (direction.sqrMagnitude < 0.0001f)
                direction = Vector3.forward;
            direction.Normalize();
            // Reason: Daggerfall activates whatever its ray hits first, so the ray starts just before the touched spot
            VRLaserPointer.ForceActivation(new Ray(point - direction * rayBack, direction));
            VRHandSpells.SuspendReadySpell();
            VRInputBridge.QueueAction(InputManager.Actions.ActivateCenterObject);
            VRBindingInput.Haptic(hand, 0.4f, 0.06f);
        }

        static int Mask()
        {
            if (mask == -1)
                mask = ~(1 << LayerMask.NameToLayer("Player"));
            return mask;
        }

        /// <summary>Nearest usable object around a point; doorsOnly finds closed doors for pushing.</summary>
        static bool FindUsable(Vector3 position, float radius, bool doorsOnly, out Vector3 point, out Collider target)
        {
            point = position;
            target = null;
            int count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, Mask(), QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider c = overlaps[i];
                if (!IsUsable(c, position, doorsOnly))
                    continue;
                // Reason: Collider.ClosestPoint only supports convex shapes; the bounds work for every collider
                Vector3 closest = c.bounds.ClosestPoint(position);
                float distance = (closest - position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    point = closest;
                    target = c;
                }
            }
            if (target)
                return true;

            // Walls, building entrances and doors the overlap missed: the surface on the line from the head through the hand
            RaycastHit hit;
            if (!VRHandReach.TryProbe(position, h => IsUsable(h.collider, h.point, doorsOnly), out hit))
                return false;
            point = hit.point;
            target = hit.collider;
            return true;
        }

        static bool IsUsable(Collider c, Vector3 position, bool doorsOnly)
        {
            DaggerfallActionDoor door = c.GetComponentInParent<DaggerfallActionDoor>();
            if (door)
                return !doorsOnly || (!door.IsOpen && !door.IsMoving);
            if (doorsOnly)
                return false;

            DaggerfallEntityBehaviour entity = c.GetComponentInParent<DaggerfallEntityBehaviour>();
            // Reason: grabbing a living enemy would only "info" it; hands fight with weapons and spells instead
            if (entity && (entity.EntityType == EntityTypes.EnemyMonster || entity.EntityType == EntityTypes.EnemyClass))
                return false;
            if (c.GetComponentInParent<DaggerfallLoot>() || c.GetComponentInParent<DaggerfallAction>() ||
                c.GetComponentInParent<StaticNPC>() || c.GetComponentInParent<MobilePersonNPC>())
                return true;

            // Building entrances are part of the building's wall mesh; only the door area counts
            DaggerfallStaticDoors staticDoors = c.GetComponentInParent<DaggerfallStaticDoors>();
            StaticDoor staticDoor;
            return staticDoors && staticDoors.HasHit(position, out staticDoor);
        }
    }
}
