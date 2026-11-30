// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Daggerfall's flat sprites (props, plants, lamps, loot, standing people, and the trees, bushes and
//                  rocks outside) have no solid collider. For VR hand, weapon and body contact they are treated as
//                  upright cylinders, found near the player a few times a second. They never become physics
//                  colliders, so aiming, activation and enemy movement stay exactly as in the flat game.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRWorldObstacles
    {
        const float scanRadius = 3f;                // Hands and weapons never reach further from the head
        const float scanInterval = 0.25f;
        const float widthToRadius = 0.3f;           // Sprites have transparent margins; the solid part is narrower
        const float minRadius = 0.04f;
        const float maxRadius = 0.6f;
        const float minHeight = 0.12f;              // Smaller sprites (coins, candles) are too small to bump into

        struct Cylinder
        {
            public Vector2 Centre;                  // World X, Z
            public float Radius, Bottom, Top;
            public bool Walkable;                   // Loot piles and corpses: the hands touch them, the body walks over
        }

        static readonly List<Cylinder> nearby = new List<Cylinder>();
        static readonly List<Bounds> batchItems = new List<Bounds>();
        static float nextScan = -1f;

        /// <summary>Refreshes the obstacles around the head; cheap to call every frame (it rescans only occasionally).</summary>
        public static void Refresh(Vector3 head)
        {
            if (Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + scanInterval;
            nearby.Clear();

            float rangeSq = scanRadius * scanRadius;
            foreach (DaggerfallBillboard billboard in DaggerfallBillboard.Live)
            {
                if (!billboard)
                    continue;
                BillboardSummary summary = billboard.Summary;
                if (summary.FlatType == FlatTypes.Editor || summary.IsMobile)
                    continue;
                Vector3 position = billboard.transform.position;
                float dx = position.x - head.x, dz = position.z - head.z;
                if (dx * dx + dz * dz > rangeSq)
                    continue;
                Renderer renderer = billboard.GetComponent<Renderer>();
                if (!renderer)
                    continue;
                // Reason: a mod (e.g. Voxel Sprites) may hide the flat and draw its own model; a hidden renderer
                // reports empty bounds, so fall back to the sprite's own size around its centre
                Bounds bounds = renderer.enabled ? renderer.bounds : new Bounds(position, summary.Size);
                bool walkable = billboard.GetComponent<DaggerfallLoot>();
                Add(new Vector2(bounds.center.x, bounds.center.z), summary.Size.x, bounds.min.y, bounds.max.y, walkable);
            }

            batchItems.Clear();
            foreach (DaggerfallBillboardBatch batch in DaggerfallBillboardBatch.Live)
            {
                if (batch)
                    batch.GetNearby(head, scanRadius, batchItems);
            }
            foreach (Bounds item in batchItems)
                Add(new Vector2(item.center.x, item.center.z), item.size.x, item.min.y, item.max.y, false);
        }

        static void Add(Vector2 centre, float width, float bottom, float top, bool walkable)
        {
            if (top - bottom < minHeight)
                return;
            nearby.Add(new Cylinder
            {
                Centre = centre,
                Radius = Mathf.Clamp(width * widthToRadius, minRadius, maxRadius),
                Bottom = bottom,
                Top = top,
                Walkable = walkable,
            });
        }

        /// <summary>
        /// Nearest hit of a sphere moving from origin along direction (unit) against the sprite cylinders.
        /// A sphere that starts inside a sprite ignores it, like Unity's own casts.
        /// </summary>
        public static bool Cast(Vector3 origin, Vector3 direction, float radius, float distance, out float hitDistance)
        {
            hitDistance = distance;
            bool found = false;
            for (int i = 0; i < nearby.Count; i++)
            {
                float t;
                if (CastCylinder(nearby[i], origin, direction, radius, hitDistance, out t))
                {
                    hitDistance = t;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Horizontal move that takes an upright capsule (centre, bottom and top heights, radius) out of every sprite
        /// it overlaps. Sprites whose top is below stepTop are low enough to step over and are ignored.
        /// </summary>
        public static Vector3 PushOut(Vector3 centre, float bottom, float top, float radius, float stepTop, float maxObstacleRadius)
        {
            Vector3 push = Vector3.zero;
            for (int i = 0; i < nearby.Count; i++)
            {
                Cylinder c = nearby[i];
                if (c.Walkable || c.Top < stepTop || c.Bottom > top || c.Top < bottom)
                    continue;
                float r = Mathf.Min(c.Radius, maxObstacleRadius) + radius;
                Vector2 d = new Vector2(centre.x + push.x - c.Centre.x, centre.z + push.z - c.Centre.y);
                float distance = d.magnitude;
                if (distance >= r)
                    continue;
                Vector2 away = distance > 0.001f ? d / distance : Vector2.right;
                push += new Vector3(away.x, 0f, away.y) * (r - distance);
            }
            return push;
        }

        static bool CastCylinder(Cylinder c, Vector3 o, Vector3 d, float radius, float maxDistance, out float t)
        {
            t = 0f;
            float r = c.Radius + radius;
            float bottom = c.Bottom - radius, top = c.Top + radius;
            float ox = o.x - c.Centre.x, oz = o.z - c.Centre.y;
            float cq = ox * ox + oz * oz - r * r;
            bool insideHeight = o.y >= bottom && o.y <= top;
            if (cq <= 0f && insideHeight)
                return false;

            // Side wall
            float a = d.x * d.x + d.z * d.z;
            if (a > 1e-8f && cq > 0f)
            {
                float b = ox * d.x + oz * d.z;
                float disc = b * b - a * cq;
                if (disc >= 0f)
                {
                    float hit = (-b - Mathf.Sqrt(disc)) / a;
                    float y = o.y + d.y * hit;
                    if (hit > 0f && hit < maxDistance && y >= bottom && y <= top)
                    {
                        t = hit;
                        return true;
                    }
                }
            }

            // Top or bottom cap
            if (Mathf.Abs(d.y) > 1e-6f && !insideHeight)
            {
                float capY = o.y > top ? top : bottom;
                float hit = (capY - o.y) / d.y;
                if (hit > 0f && hit < maxDistance)
                {
                    float x = ox + d.x * hit, z = oz + d.z * hit;
                    if (x * x + z * z <= r * r)
                    {
                        t = hit;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
