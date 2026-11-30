// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Item-specific weapon and shield models, so a katana, claymore or kite shield looks like itself
//                  instead of the family's standard model. Same conventions as VRWeaponMeshes.
//

using UnityEngine;
using static DaggerfallWorkshop.Game.VR.VRWeaponParts;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRWeaponShapes
    {
        public const float LongBowHalfHeight = 0.72f;
        public const float ShortBowHalfHeight = 0.52f;

        /// <summary>Builds the item shape; false if the shape is not one of these (standard or artifact).</summary>
        public static bool Build(VRMeshBuilder b, VRWeaponMeshes.Shape shape, bool magic, bool loose)
        {
            switch (shape)
            {
                case VRWeaponMeshes.Shape.Tanto: BuildTanto(b, magic); return true;
                case VRWeaponMeshes.Shape.Shortsword: BuildShortsword(b, magic); return true;
                case VRWeaponMeshes.Shape.Wakazashi: BuildAkaviri(b, -0.12f, 0.46f, 0.03f, 0.018f, magic); return true;
                case VRWeaponMeshes.Shape.Katana: BuildAkaviri(b, -0.24f, 0.72f, 0.032f, 0.03f, magic); return true;
                case VRWeaponMeshes.Shape.DaiKatana: BuildAkaviri(b, -0.3f, 0.92f, 0.036f, 0.04f, magic); return true;
                case VRWeaponMeshes.Shape.Broadsword: BuildBroadsword(b, magic); return true;
                case VRWeaponMeshes.Shape.Saber: BuildSaber(b, magic); return true;
                case VRWeaponMeshes.Shape.Claymore: BuildClaymore(b, magic); return true;
                case VRWeaponMeshes.Shape.WarAxe: BuildWarAxe(b, magic); return true;
                case VRWeaponMeshes.Shape.ShortBow: BuildBow(b, ShortBowHalfHeight, magic, loose); return true;
                case VRWeaponMeshes.Shape.Buckler: BuildBuckler(b, magic); return true;
                case VRWeaponMeshes.Shape.KiteShield: BuildKiteShield(b, magic); return true;
                case VRWeaponMeshes.Shape.TowerShield: BuildTowerShield(b, magic); return true;
                default: return false;
            }
        }

        #region Blades

        static void BuildTanto(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            b.Lathe(new Vector3(0, 0, -0.072f), new Vector3(0, 0, -0.058f), new[] { 0f, 0.4f, 1f }, new[] { 0.008f, 0.013f, 0.013f }, 12, Accent);
            CordGrip(b, -0.06f, 0.035f, 0.012f);
            Tsuba(b, 0.042f, 0.03f);
            CurvedBlade(b, 0.05f, 0.2f, 0.028f, 0.0065f, 0.006f, 0.04f, magic);
            b.Transform = Matrix4x4.identity;
        }

        static void BuildShortsword(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            Pommel(b, -0.08f, 0.02f);
            LeatherGrip(b, -0.066f, 0.05f, 0.0145f);
            Crossguard(b, 0.058f, 0.07f, 0.85f);
            Blade(b, 0.066f, 0.5f, 0.046f, 0.008f, 0.1f, 0.6f, magic);
            if (magic)
                Gem(b, new Vector3(0, 0, -0.1f), Vector3.forward, 0.009f);
            b.Transform = Matrix4x4.identity;
        }

        /// <summary>Wakazashi, katana and dai-katana: cord-wrapped grip of the given length, round guard, curved blade.</summary>
        public static void BuildAkaviri(VRMeshBuilder b, float gripStart, float bladeLength, float width, float curve, bool magic)
        {
            b.Transform = EdgeForward;
            b.Lathe(new Vector3(0, 0, gripStart - 0.016f), new Vector3(0, 0, gripStart), new[] { 0f, 0.4f, 1f }, new[] { 0.009f, 0.0155f, 0.0155f }, 12, Accent);
            CordGrip(b, gripStart, 0.035f, 0.0145f);
            Tsuba(b, 0.043f, 0.033f + width * 0.2f);
            CurvedBlade(b, 0.053f, bladeLength, width, 0.0074f, curve, 0.05f + bladeLength * 0.02f, magic);
            if (magic)
                Gem(b, new Vector3(0, 0, gripStart - 0.02f), Vector3.forward, 0.008f);
            b.Transform = Matrix4x4.identity;
        }

        static void BuildBroadsword(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            b.Lathe(new Vector3(0, 0, -0.12f), new Vector3(0, 0, -0.085f), new[] { 0f, 0.3f, 0.7f, 1f }, new[] { 0.012f, 0.026f, 0.026f, 0.014f }, 16, Accent);
            LeatherGrip(b, -0.085f, 0.07f, 0.016f);
            Crossguard(b, 0.088f, 0.12f, 1.15f);
            KnuckleBow(b, 0.11f, 0.088f, -0.095f);
            Blade(b, 0.098f, 0.76f, 0.064f, 0.009f, 0.1f, 0.75f, magic);
            if (magic)
                Gem(b, new Vector3(0, 0, -0.125f), Vector3.forward, 0.011f);
            b.Transform = Matrix4x4.identity;
        }

        static void BuildSaber(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            b.Lathe(new Vector3(0, 0, -0.105f), new Vector3(0, 0, -0.088f), new[] { 0f, 0.5f, 1f }, new[] { 0.009f, 0.015f, 0.014f }, 12, Accent);
            LeatherGrip(b, -0.09f, 0.06f, 0.0145f);
            Crossguard(b, 0.07f, 0.045f, 0.8f);
            KnuckleBow(b, 0.045f, 0.07f, -0.098f);
            CurvedBlade(b, 0.078f, 0.8f, 0.034f, 0.0072f, 0.045f, 0.12f, magic);
            b.Transform = Matrix4x4.identity;
        }

        /// <summary>Guard bar sweeping from the cross guard round the knuckles (true-edge side, +X before EdgeForward) to the pommel.</summary>
        static void KnuckleBow(VRMeshBuilder b, float guardX, float guardZ, float pommelZ)
        {
            Vector3[] points =
            {
                new Vector3(guardX, 0, guardZ), new Vector3(guardX * 0.6f + 0.035f, 0, guardZ * 0.3f),
                new Vector3(0.05f, 0, pommelZ * 0.55f), new Vector3(0.012f, 0, pommelZ),
            };
            for (int i = 0; i < points.Length - 1; i++)
                b.Capsule(points[i], points[i + 1], 0.0042f, 8, Accent);
        }

        public static void BuildClaymore(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            Pommel(b, -0.29f, 0.028f);
            LeatherGrip(b, -0.27f, 0.07f, 0.017f);
            Ferrule(b, 0.066f, 0.082f, 0.02f);

            // Quillons angled toward the blade, ending in four-lobed (quatrefoil) terminals
            b.Box(new Vector3(0, 0, 0.09f), new Vector3(0.05f, 0.03f, 0.03f), Accent);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end = new Vector3(side * 0.2f, 0, 0.16f);
                b.Capsule(new Vector3(side * 0.02f, 0, 0.09f), end, 0.0085f, 10, Accent);
                for (int lobe = 0; lobe < 4; lobe++)
                {
                    float a = lobe * Mathf.PI * 0.5f;
                    b.Sphere(end + new Vector3(Mathf.Cos(a) * side, 0, Mathf.Sin(a)) * 0.011f, 0.009f, 8, Accent);
                }
            }

            // Lugs (parrying hooks) above the guard on the unsharpened ricasso
            b.Box(new Vector3(0.036f, 0, 0.19f), new Vector3(0.018f, 0.008f, 0.012f), Metal);
            b.Box(new Vector3(-0.036f, 0, 0.19f), new Vector3(0.018f, 0.008f, 0.012f), Metal);
            Blade(b, 0.1f, 1.1f, 0.058f, 0.01f, 0.15f, 0.55f, magic);
            if (magic)
                Gem(b, new Vector3(0, 0, -0.32f), Vector3.forward, 0.012f);
            b.Transform = Matrix4x4.identity;
        }

        #endregion

        #region Axe and bows

        static void BuildWarAxe(VRMeshBuilder b, bool magic)
        {
            WoodHaft(b, -0.2f, 0.6f, 0.016f, 0.015f);
            LeatherGrip(b, -0.16f, 0.04f, 0.0175f);
            b.Lathe(new Vector3(0, 0, -0.215f), new Vector3(0, 0, -0.195f), new[] { 0f, 0.4f, 1f }, new[] { 0.012f, 0.02f, 0.018f }, 12, Accent);
            b.Lathe(new Vector3(0, 0, 0.47f), new Vector3(0, 0, 0.58f), new[] { 0f, 0.15f, 0.85f, 1f }, new[] { 0.019f, 0.023f, 0.023f, 0.019f }, 10, Metal);

            // Narrow single blade flaring to a straight edge, with a back spike for hooking shields
            Vector3[] outline =
            {
                P(0.022f, 0.565f), P(0.06f, 0.58f), P(0.11f, 0.615f), P(0.15f, 0.62f), P(0.165f, 0.56f),
                P(0.165f, 0.49f), P(0.15f, 0.44f), P(0.11f, 0.45f), P(0.06f, 0.48f), P(0.022f, 0.485f),
            };
            b.Tint = Gray(0.86f);
            b.Plate(P(0.09f, 0.525f), Vector3.right, outline, 0.014f, 0.0025f, Metal, new Color(1.16f, 1.16f, 1.16f, 0f));
            b.Tint = Color.white;
            b.Lathe(new Vector3(0, -0.02f, 0.525f), new Vector3(0, -0.11f, 0.505f), new[] { 0f, 0.4f, 1f }, new[] { 0.016f, 0.01f, 0f }, 6, Metal);
            b.Cone(new Vector3(0, 0, 0.578f), new Vector3(0, 0, 0.62f), 0.01f, 8, Metal);
            if (magic)
                Gem(b, new Vector3(0.016f, 0.045f, 0.525f), Vector3.right, 0.009f);
        }

        public static float BowHalfHeight(VRWeaponMeshes.Shape shape)
        {
            return shape == VRWeaponMeshes.Shape.ShortBow ? ShortBowHalfHeight : LongBowHalfHeight;
        }

        /// <summary>Top or bottom string nock of a bow, in its model space.</summary>
        public static Vector3 BowNock(VRWeaponMeshes.Shape shape, bool top)
        {
            return BowPoint(top ? 1f : -1f, BowHalfHeight(shape));
        }

        /// <summary>Vertical recurve bow; limbs bend back toward the archer, tips curl forward. Loose leaves out the string.</summary>
        public static void BuildBow(VRMeshBuilder b, float halfHeight, bool magic, bool loose)
        {
            const int segments = 16;
            b.Tint = WoodTint;
            Vector3 previous = BowPoint(-1f, halfHeight);
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments * 2f - 1f;
                Vector3 point = BowPoint(t, halfHeight);
                float tPrev = (float)(i - 1) / segments * 2f - 1f;
                float r0 = Mathf.Lerp(0.016f, 0.0065f, Mathf.Abs(tPrev));
                float r1 = Mathf.Lerp(0.016f, 0.0065f, Mathf.Abs(t));
                b.Lathe(previous, point, new[] { 0f, 1f }, new[] { r0, r1 }, 10, Handle);
                b.Sphere(point, r1, 10, Handle);
                previous = point;
            }
            b.Tint = Color.white;

            // Leather riser grip, arrow shelf, string and horn nocks
            b.Lathe(new Vector3(0, -0.075f, 0), new Vector3(0, 0.075f, 0), Steps(10), Radii(10, 0.0185f), 12, Handle, Bands(10));
            b.Box(new Vector3(-0.008f, 0.085f, 0.012f), new Vector3(0.012f, 0.012f, 0.02f), Accent);
            Vector3 top = BowPoint(1f, halfHeight);
            Vector3 bottom = BowPoint(-1f, halfHeight);
            if (!loose)
            {
                b.Tint = new Color(1.4f, 1.38f, 1.3f);
                b.Cylinder(bottom, top, 0.0016f, 6, Metal);
            }
            b.Tint = magic ? GlowMask : Color.white;
            b.Sphere(top, 0.0075f, 8, Accent);
            b.Sphere(bottom, 0.0075f, 8, Accent);
            b.Tint = Color.white;
            if (magic)
                Gem(b, new Vector3(0, 0.1f, 0.018f), Vector3.forward, 0.008f);
        }

        static Vector3 BowPoint(float t, float halfHeight)
        {
            float a = Mathf.Abs(t);
            float z = -0.16f * t * t;
            if (a > 0.8f)
                z += 0.05f * Mathf.Pow((a - 0.8f) / 0.2f, 2f);
            return new Vector3(0, t * halfHeight, z);
        }

        #endregion

        #region Shields

        static void BuildBuckler(VRMeshBuilder b, bool magic)
        {
            // Small, steeply domed fist shield with a spiked boss
            b.Lathe(new Vector3(0.055f, 0, 0), new Vector3(0.1f, 0, 0), new[] { 0f, 0.25f, 0.55f, 0.8f, 1f },
                new[] { 0.17f, 0.175f, 0.15f, 0.1f, 0.05f }, 28, Metal, Bands(5, 0.92f));
            b.Tint = magic ? GlowMask : Color.white;
            b.Torus(new Vector3(0.062f, 0, 0), Vector3.right, 0.172f, 0.007f, 32, 8, Accent);
            b.Tint = Color.white;
            b.Lathe(new Vector3(0.095f, 0, 0), new Vector3(0.125f, 0, 0), new[] { 0f, 0.5f, 1f }, new[] { 0.05f, 0.04f, 0.012f }, 16, Accent);
            b.Cone(new Vector3(0.124f, 0, 0), new Vector3(0.165f, 0, 0), 0.012f, 10, Accent);
        }

        static void BuildKiteShield(VRMeshBuilder b, bool magic)
        {
            // Tall teardrop: rounded top, widest near the top, tapering to a point at the bottom (long axis = grip axis)
            const int count = 18;
            Vector3[] outline = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                float y = Mathf.Sin(a);
                float z = Mathf.Cos(a);
                float width = z > 0 ? 0.24f : 0.24f * (1f + z * 0.82f) + 0.02f;
                float height = z > 0 ? 0.3f : 0.52f;
                outline[i] = new Vector3(0.08f, y * width, z * height + 0.06f);
            }
            FacePlate(b, outline, 0.055f, magic);
        }

        static void BuildTowerShield(VRMeshBuilder b, bool magic)
        {
            // Tall rectangle with rounded corners, covering the body from shin to chin
            const float halfWidth = 0.27f;
            const float top = 0.46f;
            const float bottom = -0.58f;
            const float corner = 0.06f;
            Vector3[] outline =
            {
                new Vector3(0.08f, halfWidth, top - corner), new Vector3(0.08f, halfWidth - corner, top),
                new Vector3(0.08f, 0, top + 0.02f),
                new Vector3(0.08f, -halfWidth + corner, top), new Vector3(0.08f, -halfWidth, top - corner),
                new Vector3(0.08f, -halfWidth, 0), new Vector3(0.08f, -halfWidth, bottom + corner),
                new Vector3(0.08f, -halfWidth + corner, bottom), new Vector3(0.08f, 0, bottom),
                new Vector3(0.08f, halfWidth - corner, bottom), new Vector3(0.08f, halfWidth, bottom + corner),
                new Vector3(0.08f, halfWidth, 0),
            };
            FacePlate(b, outline, 0.07f, magic);
            b.Box(new Vector3(0.112f, 0, -0.06f), new Vector3(0.012f, 0.03f, 0.9f), Accent);
        }

        /// <summary>Domed shield face on the outside of the fist with a riveted rim and a central boss.</summary>
        static void FacePlate(VRMeshBuilder b, Vector3[] outline, float dome, bool magic)
        {
            Vector3 centre = Vector3.zero;
            foreach (Vector3 p in outline)
                centre += p;
            centre /= outline.Length;
            b.Plate(centre, Vector3.right, outline, dome, 0.014f, Metal, Gray(0.9f));

            b.Tint = magic ? GlowMask : Color.white;
            for (int i = 0; i < outline.Length; i++)
                b.Capsule(outline[i], outline[(i + 1) % outline.Length], 0.008f, 8, Accent);
            b.Tint = Color.white;
            for (int i = 0; i < outline.Length; i += 2)
                b.Sphere(Vector3.Lerp(outline[i], centre, 0.1f) + Vector3.right * 0.01f, 0.007f, 8, Accent);

            Vector3 boss = centre + Vector3.right * dome * 0.5f;
            b.Lathe(boss - Vector3.right * 0.01f, boss + Vector3.right * 0.03f, new[] { 0f, 0.4f, 1f }, new[] { 0.06f, 0.05f, 0.02f }, 18, Accent);
            if (magic)
                Gem(b, boss + Vector3.right * 0.032f, Vector3.right, 0.013f);
        }

        #endregion
    }
}
