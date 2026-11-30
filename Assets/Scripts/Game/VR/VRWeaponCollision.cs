// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Stops a held weapon and hand at walls, doors, buildings and props instead of passing through.
//                  Only the visual model moves; the controller and the game's attacks are unchanged.
//                  Enemies are ignored so swings still connect. Flat sprites (trees, plants, props) have no
//                  colliders; VRWorldObstacles stands in for them.
//

using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRWeaponCollision
    {
        const float handRadius = 0.035f;
        const float bladeRadius = 0.02f;
        const float maxPush = 0.4f;                 // Hand push beyond this means the head is in a wall; give up rather than jump

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static int mask;
        bool touching;
        Vector3 lastGrip;
        bool hasLastGrip;

        /// <summary>
        /// Moves the model back out of world geometry and flat sprites. Expects the model at its rest pose; reach is
        /// how far the blade extends along the model's +Z (0 checks only the hand); rearReach is how far a staff or
        /// pole sticks out behind the hand along -Z; extremities are model-space edge points of a shield or hand.
        /// </summary>
        public void Resolve(Transform model, float reach, Vector3 head, VRHand device, float rearReach = 0f, Vector3[] extremities = null)
        {
            if (!VRSession.Config.WeaponCollision)
            {
                touching = false;
                hasLastGrip = false;
                return;
            }
            if (mask == 0)
                mask = ~(1 << LayerMask.NameToLayer("Player"));
            VRWorldObstacles.Refresh(head);

            Vector3 grip = model.position;
            Vector3 push = Vector3.zero;
            float hitDistance;

            // Reason: fast swings skip thin walls if we only test the current pose
            if (hasLastGrip)
            {
                Vector3 motion = grip - lastGrip;
                float travelled = motion.magnitude;
                if (travelled > 0.02f && Cast(lastGrip, motion / travelled, handRadius, travelled, out hitDistance))
                    push = lastGrip + (motion / travelled) * hitDistance - grip;
            }
            lastGrip = grip;
            hasLastGrip = true;

            // Hand: the line from the head must reach it, or the hand is through a wall
            Vector3 toGrip = grip - head;
            float gripDistance = toGrip.magnitude;
            if (gripDistance > 0.01f && Cast(head, toGrip / gripDistance, handRadius, gripDistance, out hitDistance))
                push = head + toGrip / gripDistance * hitDistance - grip;
            // Reason: only the hand can be "far inside" (the head itself is in a wall); the blade's slide-back may be
            // as long as the blade, or a long sword held near a wall would be left poking through it
            if (push.sqrMagnitude > maxPush * maxPush)
                push = Vector3.zero;

            // Blade: slide the weapon back along itself until the tip touches the surface
            if (reach > 0.05f && Cast(grip + push, model.forward, bladeRadius, reach, out hitDistance))
                push -= model.forward * (reach - hitDistance);
            // Butt end: slide forward so a staff held in the middle doesn't poke backwards through walls
            if (rearReach > 0.05f && Cast(grip + push, -model.forward, bladeRadius, rearReach, out hitDistance))
                push += model.forward * (rearReach - hitDistance);
            // Shield rim and hand edges: each is a short cast out from the grip, so like the blade it can never
            // tunnel through a thin wall however fast the hand moves
            if (extremities != null)
            {
                for (int i = 0; i < extremities.Length; i++)
                {
                    Vector3 toPoint = model.TransformPoint(extremities[i]) - grip;
                    float length = toPoint.magnitude;
                    if (length < 0.03f)
                        continue;
                    Vector3 direction = toPoint / length;
                    if (Cast(grip + push, direction, bladeRadius, length, out hitDistance))
                        push -= direction * (length - hitDistance);
                }
            }

            bool hit = push.sqrMagnitude > 0.000001f;
            if (hit)
                model.position = grip + push;

            // Reason: one short buzz when contact starts, not every frame, so resting a blade on a wall is quiet
            if (hit && !touching && device != null)
                VRBindingInput.Haptic(device, 0.35f, 0.05f);
            touching = hit;
        }

        /// <summary>
        /// Model-space points around the edge of a shield or hand: corners and edge middles of its mesh box,
        /// across the box's two widest axes (the shield face, the flat of the hand).
        /// </summary>
        public static Vector3[] Extremities(Bounds bounds)
        {
            Vector3 e = bounds.extents;
            int thin = 0;
            if (e.y < e[thin]) thin = 1;
            if (e.z < e[thin]) thin = 2;
            int u = (thin + 1) % 3, v = (thin + 2) % 3;
            Vector3[] points = new Vector3[8];
            int n = 0;
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    if (i == 0 && j == 0)
                        continue;
                    Vector3 p = bounds.center;
                    p[u] += i * e[u];
                    p[v] += j * e[v];
                    points[n++] = p;
                }
            }
            return points;
        }

        /// <summary>
        /// Model-space outline of a weapon (with the hand holding it): the widest points of the mesh in a few slices
        /// along its length, so crossguards, axe and mace heads and the knuckles stop at walls, not only the blade's line.
        /// </summary>
        public static Vector3[] Outline(Mesh mesh)
        {
            const int slices = 6;
            const float minSpacing = 0.015f;
            Vector3[] vertices = mesh.vertices;
            Bounds bounds = mesh.bounds;
            float length = bounds.size.z;
            if (vertices.Length == 0 || length < 0.01f)
                return null;

            // Per slice: the vertices furthest toward -X, +X, -Y and +Y
            Vector3[] extreme = new Vector3[slices * 4];
            bool[] used = new bool[slices];
            foreach (Vector3 v in vertices)
            {
                int s = Mathf.Clamp((int)((v.z - bounds.min.z) / length * slices), 0, slices - 1);
                int i = s * 4;
                if (!used[s])
                {
                    used[s] = true;
                    extreme[i] = extreme[i + 1] = extreme[i + 2] = extreme[i + 3] = v;
                    continue;
                }
                if (v.x < extreme[i].x) extreme[i] = v;
                if (v.x > extreme[i + 1].x) extreme[i + 1] = v;
                if (v.y < extreme[i + 2].y) extreme[i + 2] = v;
                if (v.y > extreme[i + 3].y) extreme[i + 3] = v;
            }

            var points = new System.Collections.Generic.List<Vector3>(extreme.Length);
            for (int i = 0; i < extreme.Length; i++)
            {
                if (!used[i / 4])
                    continue;
                bool duplicate = false;
                foreach (Vector3 p in points)
                    duplicate |= (p - extreme[i]).sqrMagnitude < minSpacing * minSpacing;
                if (!duplicate)
                    points.Add(extreme[i]);
            }
            return points.ToArray();
        }

        /// <summary>
        /// Nearest blocking hit along the ray against world colliders and flat sprites. Living creatures and townsfolk
        /// block too unless SolidCreatures is off; other triggers never do.
        /// </summary>
        static bool Cast(Vector3 origin, Vector3 direction, float radius, float distance, out float hitDistance)
        {
            float spriteDistance;
            bool spriteHit = VRWorldObstacles.Cast(origin, direction, radius, distance, out spriteDistance);
            bool found = CastColliders(origin, direction, radius, spriteHit ? spriteDistance : distance, out hitDistance);
            if (!found && spriteHit)
                hitDistance = spriteDistance;
            return found || spriteHit;
        }

        static bool CastColliders(Vector3 origin, Vector3 direction, float radius, float distance, out float hitDistance)
        {
            hitDistance = distance;
            bool creatures = VRSession.Config.SolidCreatures;
            // Reason: townsfolk only have a trigger capsule, so triggers are included and filtered below
            QueryTriggerInteraction triggers = creatures ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance, mask, triggers);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hits[i];
                // Reason: a distance of 0 means the sphere started inside this collider; there is no surface to stop at
                if (h.distance <= 0f || h.distance >= hitDistance || !Blocks(h.collider, creatures))
                    continue;
                hitDistance = h.distance;
                found = true;
            }
            return found;
        }

        static bool Blocks(Collider c, bool creatures)
        {
            DaggerfallEntityBehaviour entity = c.GetComponentInParent<DaggerfallEntityBehaviour>();
            if (entity)
                return creatures && entity.EntityType != EntityTypes.Player && entity.Entity != null && entity.Entity.CurrentHealth > 0;
            if (c.isTrigger)
                return creatures && c.GetComponentInParent<MobilePersonNPC>();
            return true;
        }
    }
}
