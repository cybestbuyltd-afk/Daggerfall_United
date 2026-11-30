// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Unique models for Daggerfall's artifact weapons, so Mehrunes' Razor, the Ebony Blade, Chrysamere,
//                  the Mace of Molag Bal, Volendrung, the Staff of Magnus, the Wabbajack and Auriel's Bow
//                  each have their own silhouette. Artifacts always carry their glowing runes and gems.
//

using UnityEngine;
using static DaggerfallWorkshop.Game.VR.VRWeaponParts;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRWeaponArtifacts
    {
        /// <summary>Builds an artifact shape; false if the shape is not an artifact.</summary>
        public static bool Build(VRMeshBuilder b, VRWeaponMeshes.Shape shape, bool magic, bool loose)
        {
            switch (shape)
            {
                case VRWeaponMeshes.Shape.MehrunesRazor: BuildMehrunesRazor(b); return true;
                case VRWeaponMeshes.Shape.EbonyBlade: BuildEbonyBlade(b); return true;
                case VRWeaponMeshes.Shape.Chrysamere: BuildChrysamere(b); return true;
                case VRWeaponMeshes.Shape.MaceOfMolagBal: BuildMaceOfMolagBal(b); return true;
                case VRWeaponMeshes.Shape.Volendrung: BuildVolendrung(b); return true;
                case VRWeaponMeshes.Shape.StaffOfMagnus: BuildStaffOfMagnus(b); return true;
                case VRWeaponMeshes.Shape.Wabbajack: BuildWabbajack(b); return true;
                case VRWeaponMeshes.Shape.AurielsBow: BuildAurielsBow(b, loose); return true;
                default: return false;
            }
        }

        static void BuildMehrunesRazor(VRMeshBuilder b)
        {
            b.Transform = EdgeForward;
            b.Cone(new Vector3(0, 0, -0.07f), new Vector3(0, 0, -0.11f), 0.012f, 8, Accent);
            LeatherGrip(b, -0.07f, 0.045f, 0.0135f);

            // Daedric guard: horns sweeping toward the blade
            b.Box(new Vector3(0, 0, 0.052f), new Vector3(0.04f, 0.022f, 0.018f), Accent);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Capsule(new Vector3(side * 0.018f, 0, 0.052f), new Vector3(side * 0.05f, 0, 0.065f), 0.006f, 8, Accent);
                b.Cone(new Vector3(side * 0.05f, 0, 0.065f), new Vector3(side * 0.058f, 0, 0.1f), 0.006f, 8, Accent);
            }
            Blade(b, 0.06f, 0.29f, 0.04f, 0.0075f, 0.09f, 0.6f, true);

            // Hooked teeth on the back edge near the guard
            b.Tint = GlowMask;
            for (int i = 0; i < 3; i++)
            {
                float z = 0.09f + i * 0.035f;
                b.Cone(new Vector3(-0.016f, 0, z), new Vector3(-0.032f, 0, z + 0.022f), 0.005f, 6, Metal);
            }
            b.Tint = Color.white;
            Gem(b, new Vector3(0, 0.012f, 0.052f), Vector3.up, 0.008f);
            b.Transform = Matrix4x4.identity;
        }

        static void BuildEbonyBlade(VRMeshBuilder b)
        {
            VRWeaponShapes.BuildAkaviri(b, -0.25f, 0.8f, 0.034f, 0.034f, true);

            // Spiked guard ring around the round tsuba
            b.Transform = EdgeForward;
            b.Tint = GlowMask;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                b.Cone(radial * 0.036f + Vector3.forward * 0.043f, radial * 0.052f + Vector3.forward * 0.05f, 0.005f, 6, Accent);
            }
            b.Tint = Color.white;
            b.Transform = Matrix4x4.identity;
        }

        static void BuildChrysamere(VRMeshBuilder b)
        {
            VRWeaponShapes.BuildClaymore(b, true);

            // Paladin's claymore: winged guard plates and a large central stone
            b.Transform = EdgeForward;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3[] wing =
                {
                    new Vector3(side * 0.02f, 0, 0.1f), new Vector3(side * 0.07f, 0, 0.13f), new Vector3(side * 0.13f, 0, 0.19f),
                    new Vector3(side * 0.11f, 0, 0.14f), new Vector3(side * 0.06f, 0, 0.105f),
                };
                b.Plate(new Vector3(side * 0.07f, 0, 0.13f), Vector3.up, wing, 0.008f, 0.002f, Accent, GlowMask);
            }
            Gem(b, new Vector3(0, 0.017f, 0.09f), Vector3.up, 0.014f);
            Gem(b, new Vector3(0, -0.017f, 0.09f), Vector3.down, 0.014f);
            b.Transform = Matrix4x4.identity;
        }

        static void BuildMaceOfMolagBal(VRMeshBuilder b)
        {
            b.Lathe(new Vector3(0, 0, -0.2f), new Vector3(0, 0, -0.165f), new[] { 0f, 0.4f, 1f }, new[] { 0.012f, 0.024f, 0.02f }, 12, Accent);
            LeatherGrip(b, -0.165f, 0.06f, 0.016f);
            b.Lathe(new Vector3(0, 0, 0.06f), new Vector3(0, 0, 0.5f), new[] { 0f, 0.1f, 0.9f, 1f }, new[] { 0.018f, 0.015f, 0.015f, 0.018f }, 12, Metal);
            VRWeaponMeshes.FlangedHead(b, 0.49f, 1.25f, 8);

            // Crown of spikes ringing the head and a long spike on top
            b.Tint = GlowMask;
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.25f;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                b.Cone(radial * 0.03f + Vector3.forward * 0.6f, radial * 0.1f + Vector3.forward * 0.64f, 0.008f, 6, Metal);
            }
            b.Cone(new Vector3(0, 0, 0.72f), new Vector3(0, 0, 0.82f), 0.014f, 8, Metal);
            b.Tint = Color.white;
            Gem(b, new Vector3(0, 0, -0.21f), Vector3.forward, 0.012f);
        }

        static void BuildVolendrung(VRMeshBuilder b)
        {
            LeatherGrip(b, -0.22f, 0.1f, 0.018f);
            b.Lathe(new Vector3(0, 0, -0.25f), new Vector3(0, 0, -0.22f), new[] { 0f, 0.4f, 1f }, new[] { 0.014f, 0.024f, 0.021f }, 12, Accent);
            b.Lathe(new Vector3(0, 0, 0.1f), new Vector3(0, 0, 0.76f), new[] { 0f, 0.5f, 1f }, new[] { 0.019f, 0.017f, 0.02f }, 12, Metal);

            // Massive dwarven head: a heavy block with glowing rune bands and flat striking faces both ways
            const float headZ = 0.8f;
            b.Box(new Vector3(0, 0, headZ), new Vector3(0.08f, 0.26f, 0.11f), Metal);
            b.Tint = GlowMask;
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(0, side * 0.07f, headZ), new Vector3(0.084f, 0.012f, 0.114f), Accent);
                b.Box(new Vector3(0, side * 0.135f, headZ), new Vector3(0.09f, 0.012f, 0.12f), Accent);
            }
            b.Tint = Color.white;
            b.Cone(new Vector3(0, 0, headZ + 0.055f), new Vector3(0, 0, headZ + 0.14f), 0.016f, 8, Metal);
            Gem(b, new Vector3(0.042f, 0, headZ), Vector3.right, 0.016f);
            Gem(b, new Vector3(-0.042f, 0, headZ), Vector3.left, 0.016f);
        }

        static void BuildStaffOfMagnus(VRMeshBuilder b)
        {
            WoodHaft(b, -0.8f, 0.98f, 0.016f, 0.018f);
            LeatherGrip(b, -0.12f, 0.12f, 0.0195f);
            b.Lathe(new Vector3(0, 0, -0.845f), new Vector3(0, 0, -0.79f), new[] { 0f, 0.3f, 1f }, new[] { 0.011f, 0.018f, 0.0185f }, 12, Accent);

            // Three silver prongs cradling a glowing orb
            const float orbZ = 1.1f;
            b.Lathe(new Vector3(0, 0, 0.96f), new Vector3(0, 0, 1.02f), new[] { 0f, 0.5f, 1f }, new[] { 0.019f, 0.026f, 0.022f }, 14, Accent);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                b.Capsule(Vector3.forward * 1.01f + radial * 0.015f, Vector3.forward * (orbZ - 0.02f) + radial * 0.058f, 0.0055f, 8, Accent);
                b.Capsule(Vector3.forward * (orbZ - 0.02f) + radial * 0.058f, Vector3.forward * (orbZ + 0.05f) + radial * 0.035f, 0.0045f, 8, Accent);
            }
            b.Tint = new Color(0.8f, 0.9f, 1.2f, 0f);
            b.Sphere(new Vector3(0, 0, orbZ), 0.045f, 18, Metal);
            b.Tint = Color.white;
        }

        static void BuildWabbajack(VRMeshBuilder b)
        {
            WoodHaft(b, -0.75f, 0.85f, 0.015f, 0.02f);
            LeatherGrip(b, -0.1f, 0.12f, 0.019f);

            // Twisting bands climbing the haft
            b.Tint = GlowMask;
            for (int i = 0; i < 9; i++)
            {
                float z = 0.18f + i * 0.07f;
                Vector3 offset = new Vector3(Mathf.Cos(i * 1.3f), Mathf.Sin(i * 1.3f), 0) * 0.004f;
                b.Torus(new Vector3(0, 0, z) + offset, new Vector3(Mathf.Sin(i * 0.9f) * 0.3f, Mathf.Cos(i * 0.7f) * 0.3f, 1f), 0.02f, 0.003f, 14, 6, Accent);
            }

            // Lopsided, grinning head of mismatched bulbs
            b.Sphere(new Vector3(0, 0, 0.93f), 0.04f, 16, Metal);
            b.Sphere(new Vector3(0.03f, 0.018f, 0.99f), 0.026f, 14, Metal);
            b.Sphere(new Vector3(-0.025f, -0.02f, 1.0f), 0.02f, 12, Metal);
            b.Tint = Color.white;
            b.Cone(new Vector3(0.012f, 0.03f, 1.0f), new Vector3(0.05f, 0.06f, 1.08f), 0.01f, 8, Accent);
            b.Cone(new Vector3(-0.015f, -0.03f, 1.0f), new Vector3(-0.055f, -0.05f, 1.06f), 0.009f, 8, Accent);
        }

        static void BuildAurielsBow(VRMeshBuilder b, bool loose)
        {
            VRWeaponShapes.BuildBow(b, VRWeaponShapes.LongBowHalfHeight, true, loose);

            // Golden sun disc behind the grip, with rays
            b.Tint = GlowMask;
            b.Torus(new Vector3(0, 0, -0.03f), Vector3.forward, 0.055f, 0.006f, 28, 8, Accent);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                b.Cone(radial * 0.06f + Vector3.forward * -0.03f, radial * (i % 2 == 0 ? 0.1f : 0.082f) + Vector3.forward * -0.03f, 0.006f, 6, Accent);
            }
            b.Tint = Color.white;
        }
    }
}
