// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Shared parts for the procedural weapons: blades, guards, grips, hafts and gems.
//                  Vertex alpha is the glow mask: faces with alpha 0 (honed edges, runes, gems, crystals) light up
//                  in the weapon's glow colour when it is enchanted. Plain weapons have no glow colour, so the
//                  mask changes nothing on them.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRWeaponParts
    {
        public const int Metal = VRWeaponMeshes.MetalSubmesh;
        public const int Handle = VRWeaponMeshes.HandleSubmesh;
        public const int Accent = VRWeaponMeshes.AccentSubmesh;

        public static readonly Color WoodTint = new Color(1.45f, 1.2f, 0.9f);
        public static readonly Color GlowMask = new Color(1f, 1f, 1f, 0f);

        /// <summary>
        /// Quarter turn about the grip. Blades are modelled with their edges on ±X; this puts the edges on ±Y,
        /// the side the knuckles face, so a forward chop lands on the edge like an axe or hammer head.
        /// </summary>
        public static readonly Matrix4x4 EdgeForward = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90));

        #region Blades

        /// <summary>
        /// Straight double-edged blade with bevelled, glowing edges and a fuller (groove) down part of its length.
        /// Runes make the fuller glow too.
        /// </summary>
        public static void Blade(VRMeshBuilder b, float start, float length, float width, float thickness, float tipLength, float fullerFraction, bool runes = false)
        {
            float bodyEnd = start + length - tipLength;
            float[] ts = { 0f, 0.2f, 0.45f, fullerFraction, Mathf.Min(fullerFraction + 0.06f, 0.97f), 1f };
            Vector2[][] sections = new Vector2[ts.Length][];
            Color[][] tints = new Color[ts.Length][];
            float[] zs = new float[ts.Length];

            for (int s = 0; s < ts.Length; s++)
            {
                zs[s] = Mathf.Lerp(start, bodyEnd, ts[s]);
                float w = Mathf.Lerp(width, width * 0.78f, ts[s]) * 0.5f;
                float t = Mathf.Lerp(thickness, thickness * 0.75f, ts[s]) * 0.5f;
                bool fuller = ts[s] < fullerFraction;
                float f = fuller ? t * 0.45f : t;
                sections[s] = new[]
                {
                    new Vector2(w, 0), new Vector2(0.62f * w, 0.75f * t), new Vector2(0.3f * w, t), new Vector2(0.12f * w, f),
                    new Vector2(-0.12f * w, f), new Vector2(-0.3f * w, t), new Vector2(-0.62f * w, 0.75f * t), new Vector2(-w, 0),
                    new Vector2(-0.62f * w, -0.75f * t), new Vector2(-0.3f * w, -t), new Vector2(-0.12f * w, -f), new Vector2(0.12f * w, -f),
                    new Vector2(0.3f * w, -t), new Vector2(0.62f * w, -0.75f * t),
                };

                // Bright honed edges, mid-tone flats, darker fuller groove
                Color groove = runes && fuller ? GlowMask : Gray(fuller ? 0.68f : 0.88f);
                Color wall = Gray(fuller ? 0.76f : 0.88f);
                Color flat = Gray(0.88f);
                tints[s] = new[]
                {
                    GlowMask, flat, wall, groove, wall, flat, GlowMask,
                    GlowMask, flat, wall, groove, wall, flat, GlowMask,
                };
            }

            b.Sweep(sections, zs, new Vector3(0, 0, start + length), Metal, tints);
        }

        /// <summary>
        /// Single-edged curved blade (katana, saber): edge on +X, thick spine on -X, the tip sweeping back toward
        /// the spine by curve metres. Runes light the spine chamfers.
        /// </summary>
        public static void CurvedBlade(VRMeshBuilder b, float start, float length, float width, float thickness, float curve, float tipLength, bool runes = false)
        {
            const int steps = 8;
            float bodyEnd = start + length - tipLength;
            Vector2[][] sections = new Vector2[steps + 1][];
            Color[][] tints = new Color[steps + 1][];
            Vector2[] centres = new Vector2[steps + 1];
            float[] zs = new float[steps + 1];
            Color spine = runes ? GlowMask : Gray(0.8f);

            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                zs[s] = Mathf.Lerp(start, bodyEnd, t);
                float bend = -curve * t * t;
                float w = Mathf.Lerp(width, width * 0.8f, t) * 0.5f;
                float th = Mathf.Lerp(thickness, thickness * 0.7f, t) * 0.5f;
                sections[s] = new[]
                {
                    new Vector2(bend + w, 0), new Vector2(bend + 0.35f * w, 0.8f * th), new Vector2(bend - 0.75f * w, th),
                    new Vector2(bend - w, 0.6f * th), new Vector2(bend - w, -0.6f * th), new Vector2(bend - 0.75f * w, -th),
                    new Vector2(bend + 0.35f * w, -0.8f * th),
                };
                centres[s] = new Vector2(bend - 0.2f * w, 0);
                tints[s] = new[] { GlowMask, Gray(0.9f), spine, Gray(0.72f), spine, Gray(0.9f), GlowMask };
            }

            // Reason: the tip continues the curve past the last section and sits toward the spine, like a kissaki
            float tipT = length / Mathf.Max(length - tipLength, 0.01f);
            float tipX = -curve * tipT * tipT - width * 0.25f;
            b.Sweep(sections, zs, new Vector3(tipX, 0, start + length), Metal, tints, centres);
        }

        public static void Crossguard(VRMeshBuilder b, float z, float halfWidth, float scale)
        {
            float[] ts = { 0f, 0.03f, 0.08f, 0.25f, 0.42f, 0.5f, 0.58f, 0.75f, 0.92f, 0.97f, 1f };
            float[] rs = { 0.004f, 0.0115f, 0.0095f, 0.0072f, 0.0088f, 0.0105f, 0.0088f, 0.0072f, 0.0095f, 0.0115f, 0.004f };
            for (int i = 0; i < rs.Length; i++)
                rs[i] *= scale;
            b.Lathe(new Vector3(-halfWidth, 0, z), new Vector3(halfWidth, 0, z), ts, rs, 12, Accent);
            b.Box(new Vector3(0, 0, z), new Vector3(0.034f, 0.026f, 0.026f) * scale, Accent);
        }

        /// <summary>Round sword guard of Akaviri blades (tsuba), with a collar (habaki) where the blade starts.</summary>
        public static void Tsuba(VRMeshBuilder b, float z, float radius)
        {
            b.Lathe(new Vector3(0, 0, z - 0.004f), new Vector3(0, 0, z + 0.004f), new[] { 0f, 0.25f, 0.75f, 1f },
                new[] { radius * 0.92f, radius, radius, radius * 0.92f }, 24, Accent);
            b.Box(new Vector3(0, 0, z + 0.014f), new Vector3(0.026f, 0.012f, 0.02f), Accent);
        }

        public static void Pommel(VRMeshBuilder b, float z, float radius)
        {
            b.Lathe(new Vector3(0, 0, z - radius * 0.9f), new Vector3(0, 0, z + radius * 0.8f),
                new[] { 0f, 0.12f, 0.35f, 0.6f, 0.85f, 1f },
                new[] { radius * 0.35f, radius * 0.8f, radius, radius * 0.95f, radius * 0.75f, radius * 0.55f }, 14, Accent);
        }

        public static void Ferrule(VRMeshBuilder b, float z0, float z1, float radius)
        {
            b.Lathe(new Vector3(0, 0, z0), new Vector3(0, 0, z1), new[] { 0f, 0.3f, 0.7f, 1f }, new[] { radius * 0.92f, radius, radius, radius * 0.92f }, 14, Accent);
        }

        #endregion

        #region Grips and hafts

        /// <summary>Leather-wrapped grip along Z with raised, alternately shaded bands.</summary>
        public static void LeatherGrip(VRMeshBuilder b, float z0, float z1, float radius)
        {
            int rings = Mathf.Max(4, Mathf.RoundToInt((z1 - z0) / 0.005f));
            b.Lathe(new Vector3(0, 0, z0), new Vector3(0, 0, z1), Steps(rings), Radii(rings, radius), 12, Handle, Bands(rings));
        }

        /// <summary>Cord-wrapped Akaviri grip: tighter, darker bands than a leather wrap.</summary>
        public static void CordGrip(VRMeshBuilder b, float z0, float z1, float radius)
        {
            int rings = Mathf.Max(6, Mathf.RoundToInt((z1 - z0) / 0.009f));
            b.Lathe(new Vector3(0, 0, z0), new Vector3(0, 0, z1), Steps(rings), Radii(rings, radius), 10, Handle, Bands(rings, 0.45f));
        }

        /// <summary>Tapered wooden haft with slight irregularity and grain shading.</summary>
        public static void WoodHaft(VRMeshBuilder b, float z0, float z1, float r0, float r1)
        {
            const int rings = 14;
            float[] ts = new float[rings];
            float[] rs = new float[rings];
            Color[] tints = new Color[rings];
            for (int i = 0; i < rings; i++)
            {
                float t = (float)i / (rings - 1);
                ts[i] = t;
                rs[i] = Mathf.Lerp(r0, r1, t) * (1f + 0.04f * Mathf.Sin(i * 2.7f));
                tints[i] = WoodTint * (0.9f + 0.1f * Mathf.Sin(i * 1.9f));
            }
            b.Lathe(new Vector3(0, 0, z0), new Vector3(0, 0, z1), ts, rs, 10, Handle, tints);
        }

        /// <summary>Small faceted stone that glows when the weapon is enchanted.</summary>
        public static void Gem(VRMeshBuilder b, Vector3 centre, Vector3 axis, float radius, int submesh = Accent)
        {
            Color previous = b.Tint;
            b.Tint = new Color(0.8f, 0.85f, 1.2f, 0f);
            Vector3 dir = axis.normalized;
            b.Lathe(centre - dir * radius, centre + dir * radius, new[] { 0f, 0.5f, 1f }, new[] { 0f, radius, 0f }, 6, submesh);
            b.Tint = previous;
        }

        #endregion

        #region Helpers

        public static float[] Steps(int rings)
        {
            float[] ts = new float[rings];
            for (int i = 0; i < rings; i++)
                ts[i] = (float)i / (rings - 1);
            return ts;
        }

        public static float[] Radii(int rings, float radius)
        {
            float[] rs = new float[rings];
            for (int i = 0; i < rings; i++)
                rs[i] = (i == 0 || i == rings - 1) ? radius * 0.96f : radius * (i % 2 == 0 ? 1f : 1.07f);
            return rs;
        }

        public static Color[] Bands(int rings, float dark = 0.7f)
        {
            Color[] tints = new Color[rings];
            for (int i = 0; i < rings; i++)
                tints[i] = i % 2 == 0 ? Gray(dark) : Color.white;
            return tints;
        }

        public static Vector2[] Ring(int sides, float radius)
        {
            Vector2[] points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            }
            return points;
        }

        /// <summary>Point in the YZ plane (axe and hammer head outlines).</summary>
        public static Vector3 P(float y, float z)
        {
            return new Vector3(0, y, z);
        }

        public static Color Gray(float value)
        {
            return new Color(value, value, value, 1f);
        }

        #endregion
    }
}
