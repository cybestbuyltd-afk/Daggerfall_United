// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Finds the surface a hand is touching by casting from the head through the hand.
//                  Daggerfall's walls, buildings and doorways are mesh colliders, which overlap tests only find
//                  when the test touches the surface itself; a hand a little in front of a wall, or pushed into
//                  it, finds nothing. Building doors are only areas on the wall and need the exact surface point.
//

using System;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRHandReach
    {
        const float pastSurface = 0.3f;             // The hand may be this far into a wall and still count as on it
        const float beforeSurface = 0.1f;           // or this far in front of it

        static readonly RaycastHit[] hits = new RaycastHit[24];
        static int mask = -1;

        /// <summary>
        /// The nearest surface around the hand (on the line from the head through it) that accept agrees to.
        /// Anything solid between the head and the hand, well before it, means the hand is behind a wall and stops the search.
        /// </summary>
        public static bool TryProbe(Vector3 hand, Func<RaycastHit, bool> accept, out RaycastHit result)
        {
            result = default(RaycastHit);
            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return false;
            if (mask == -1)
                mask = ~(1 << LayerMask.NameToLayer("Player"));

            Vector3 head = rig.Camera.transform.position;
            Vector3 toHand = hand - head;
            float handDistance = toHand.magnitude;
            if (handDistance < 0.05f)
                return false;
            Vector3 direction = toHand / handDistance;
            int count = Physics.RaycastNonAlloc(head, direction, hits, handDistance + beforeSurface, mask, QueryTriggerInteraction.Collide);
            SortByDistance(count);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                bool solid = !hit.collider.isTrigger;
                if (hit.distance < handDistance - pastSurface)
                {
                    if (solid && !IsCreature(hit.collider))
                        return false;
                    continue;
                }
                if (accept(hit))
                {
                    result = hit;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Short description of what is around the hand, for the log when a grip finds nothing to use.</summary>
        public static string Describe(Vector3 hand, Collider[] overlaps, int overlapCount)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            for (int i = 0; i < overlapCount && i < 4; i++)
                text.Append(i == 0 ? "" : ", ").Append(overlaps[i].name);
            if (overlapCount == 0)
                text.Append("nothing");
            RaycastHit hit;
            if (TryProbe(hand, h => true, out hit))
                text.AppendFormat("; surface {0} ({1:0.00} m from head)", hit.collider.name, hit.distance);
            return text.ToString();
        }

        static bool IsCreature(Collider c)
        {
            return c.GetComponentInParent<Entity.DaggerfallEntityBehaviour>() || c.GetComponentInParent<MobilePersonNPC>();
        }

        static void SortByDistance(int count)
        {
            for (int i = 1; i < count; i++)
            {
                RaycastHit key = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > key.distance)
                {
                    hits[j + 1] = hits[j];
                    j--;
                }
                hits[j + 1] = key;
            }
        }
    }
}
