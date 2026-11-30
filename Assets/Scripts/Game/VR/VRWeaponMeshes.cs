// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Procedural 3D weapon models, so VR needs no extra art assets.
//                  Hand-local space: grip at the origin, +Z along the weapon, +Y up, metres, right hand.
//                  Submeshes: 0 metal (tinted by material type), 1 wood/leather, 2 brass/iron fittings, 3 glove.
//                  Model is the weapon family (how it is held and swung); Shape is the specific item
//                  (katana, claymore, kite shield, artifact...). Item shapes live in VRWeaponShapes and VRWeaponArtifacts.
//

using System;
using UnityEngine;
using static DaggerfallWorkshop.Game.VR.VRWeaponParts;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRWeaponMeshes
    {
        public const int MetalSubmesh = 0;
        public const int HandleSubmesh = 1;
        public const int AccentSubmesh = 2;
        public const int GloveSubmesh = 3;

        /// <summary>Where the flail chain hangs from, and how far the ball's centre swings from there.</summary>
        public static readonly Vector3 FlailPivot = new Vector3(0, 0, 0.36f);
        public const float FlailChainLength = 0.154f;

        public enum Model
        {
            None,
            Sword,
            Dagger,
            Staff,
            Mace,
            Flail,
            Warhammer,
            Battleaxe,
            Bow,
            Fist,
            Claws,
            Shield,
            OpenHand,       // Empty relaxed hand: sheathed weapon, free off hand, menus
        }

        public enum Shape
        {
            Standard,       // The family's own model: longsword, dagger, staff, mace, flail, warhammer, battle axe, long bow, round shield
            Tanto,
            Shortsword,
            Wakazashi,
            Broadsword,
            Saber,
            Katana,
            Claymore,
            DaiKatana,
            WarAxe,
            ShortBow,
            Buckler,
            KiteShield,
            TowerShield,
            MehrunesRazor,
            EbonyBlade,
            Chrysamere,
            MaceOfMolagBal,
            Volendrung,
            StaffOfMagnus,
            Wabbajack,
            AurielsBow,
        }

        [Flags]
        public enum BuildFlags
        {
            None = 0,
            Mirror = 1,         // Left-hand version
            Armoured = 2,       // Gauntlet instead of a bare or gloved hand
            Magic = 4,          // Runes and gems that glow when the weapon is enchanted
            NoHand = 8,         // Weapon alone (carried on the body)
            LooseParts = 16,    // Leave out the flail head and bow string, which are animated separately
            HandOnly = 32,      // The hand gripping nothing visible (the weapon is drawn from its picture, VRPixelWeapon)
        }

        public static Model FromWeaponType(WeaponTypes type)
        {
            switch (type)
            {
                case WeaponTypes.LongBlade:
                case WeaponTypes.LongBlade_Magic:
                    return Model.Sword;
                case WeaponTypes.Dagger:
                case WeaponTypes.Dagger_Magic:
                    return Model.Dagger;
                case WeaponTypes.Staff:
                case WeaponTypes.Staff_Magic:
                    return Model.Staff;
                case WeaponTypes.Mace:
                case WeaponTypes.Mace_Magic:
                    return Model.Mace;
                case WeaponTypes.Flail:
                case WeaponTypes.Flail_Magic:
                    return Model.Flail;
                case WeaponTypes.Warhammer:
                case WeaponTypes.Warhammer_Magic:
                    return Model.Warhammer;
                case WeaponTypes.Battleaxe:
                case WeaponTypes.Battleaxe_Magic:
                    return Model.Battleaxe;
                case WeaponTypes.Bow:
                    return Model.Bow;
                case WeaponTypes.Melee:
                    return Model.Fist;
                case WeaponTypes.Werecreature:
                    return Model.Claws;
                default:
                    return Model.None;
            }
        }

        /// <summary>True for families that are real weapons rather than bare hands.</summary>
        public static bool IsWeapon(Model model)
        {
            return model != Model.None && model != Model.Fist && model != Model.Claws && model != Model.OpenHand;
        }

        /// <summary>Builds a family's standard model with the hand holding it.</summary>
        public static Mesh Build(Model model, bool mirror, bool armoured = true)
        {
            BuildFlags flags = (mirror ? BuildFlags.Mirror : 0) | (armoured ? BuildFlags.Armoured : 0);
            return Build(model, Shape.Standard, flags);
        }

        /// <summary>
        /// Builds a weapon, normally with the hand holding it. Item shapes fall back to the family's
        /// standard model when they don't belong to that family.
        /// </summary>
        public static Mesh Build(Model model, Shape shape, BuildFlags flags)
        {
            VRMeshBuilder b = new VRMeshBuilder();
            bool magic = (flags & BuildFlags.Magic) != 0;
            bool loose = (flags & BuildFlags.LooseParts) != 0;
            bool handOnly = (flags & BuildFlags.HandOnly) != 0;
            if (!handOnly && !VRWeaponArtifacts.Build(b, shape, magic, loose) && !VRWeaponShapes.Build(b, shape, magic, loose))
                BuildStandard(b, model, magic, loose);

            if (model != Model.None && (flags & BuildFlags.NoHand) == 0)
            {
                b.Transform = HandTransform(model);
                VRHandMesh.Add(b, model == Model.Claws, (flags & BuildFlags.Armoured) != 0, model == Model.OpenHand);
                b.Transform = Matrix4x4.identity;
            }

            return b.ToMesh(model + (shape == Shape.Standard ? "" : " " + shape), (flags & BuildFlags.Mirror) != 0);
        }

        static void BuildStandard(VRMeshBuilder b, Model model, bool magic, bool loose)
        {
            switch (model)
            {
                case Model.Sword: BuildSword(b, magic); break;
                case Model.Dagger: BuildDagger(b, magic); break;
                case Model.Staff: BuildStaff(b, magic); break;
                case Model.Mace: BuildMace(b, magic); break;
                case Model.Flail: BuildFlail(b, magic, loose); break;
                case Model.Warhammer: BuildWarhammer(b, magic); break;
                case Model.Battleaxe: BuildBattleaxe(b, magic); break;
                case Model.Bow: VRWeaponShapes.BuildBow(b, VRWeaponShapes.LongBowHalfHeight, magic, loose); break;
                case Model.Shield: BuildShield(b, magic); break;
            }
        }

        /// <summary>Pose of the fist inside a model. The bow grip is vertical, so its fist is turned to grip along +Y.</summary>
        public static Matrix4x4 HandTransform(Model model)
        {
            return model == Model.Bow ? Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)) : Matrix4x4.identity;
        }

        /// <summary>
        /// Stretch of a two-handed weapon (weapon space Z, metres) the off hand can take hold of.
        /// Swords are held on the long grip behind the main hand; hafted weapons anywhere along the haft.
        /// </summary>
        public static Vector2 OffHandGripRange(Model model, Shape shape)
        {
            switch (shape)
            {
                case Shape.Claymore: return new Vector2(-0.3f, -0.08f);
                case Shape.Katana: return new Vector2(-0.26f, -0.08f);
                case Shape.DaiKatana: return new Vector2(-0.32f, -0.08f);
                case Shape.WarAxe: return new Vector2(-0.24f, 0.4f);
            }
            switch (model)
            {
                case Model.Staff: return new Vector2(-0.75f, 0.85f);
                case Model.Warhammer: return new Vector2(-0.16f, 0.55f);
                case Model.Battleaxe: return new Vector2(-0.24f, 0.6f);
                case Model.Sword: return new Vector2(-0.24f, -0.08f);
                default: return Vector2.zero;
            }
        }

        #region Blades

        static void BuildSword(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            Pommel(b, -0.104f, 0.024f);
            LeatherGrip(b, -0.086f, 0.07f, 0.0155f);
            Ferrule(b, 0.068f, 0.08f, 0.018f);
            Crossguard(b, 0.088f, 0.115f, 1f);
            Blade(b, 0.098f, 0.83f, 0.05f, 0.0085f, 0.13f, 0.68f, magic);
            if (magic)
            {
                Gem(b, new Vector3(0, 0, -0.13f), Vector3.forward, 0.011f);
                Gem(b, new Vector3(0, 0.014f, 0.088f), Vector3.up, 0.007f);
            }
            b.Transform = Matrix4x4.identity;
        }

        static void BuildDagger(VRMeshBuilder b, bool magic)
        {
            b.Transform = EdgeForward;
            Pommel(b, -0.068f, 0.017f);
            LeatherGrip(b, -0.056f, 0.046f, 0.0135f);
            Crossguard(b, 0.053f, 0.05f, 0.8f);
            Blade(b, 0.06f, 0.255f, 0.036f, 0.007f, 0.08f, 0.45f, magic);
            if (magic)
                Gem(b, new Vector3(0, 0, -0.087f), Vector3.forward, 0.008f);
            b.Transform = Matrix4x4.identity;
        }

        #endregion

        #region Hafted weapons

        static void BuildStaff(VRMeshBuilder b, bool magic)
        {
            WoodHaft(b, -0.8f, 0.96f, 0.0165f, 0.019f);
            LeatherGrip(b, -0.12f, 0.12f, 0.0195f);
            b.Lathe(new Vector3(0, 0, -0.845f), new Vector3(0, 0, -0.79f), new[] { 0f, 0.3f, 1f }, new[] { 0.011f, 0.018f, 0.0185f }, 12, AccentSubmesh);
            if (magic)
                b.Tint = GlowMask;
            b.Torus(new Vector3(0, 0, 0.6f), Vector3.forward, 0.0195f, 0.0035f, 16, 6, AccentSubmesh);
            b.Torus(new Vector3(0, 0, 0.66f), Vector3.forward, 0.0195f, 0.0035f, 16, 6, AccentSubmesh);
            b.Tint = Color.white;

            // Flared head cradling a faceted crystal
            b.Lathe(new Vector3(0, 0, 0.95f), new Vector3(0, 0, 1.05f), new[] { 0f, 0.3f, 0.65f, 1f }, new[] { 0.019f, 0.024f, 0.03f, 0.022f }, 14, AccentSubmesh);
            b.Tint = new Color(0.75f, 0.9f, 1.15f, 0f);
            Vector2[] small = Ring(6, 0.012f);
            Vector2[] wide = Ring(6, 0.03f);
            b.Sweep(new[] { small, wide }, new[] { 1.03f, 1.085f }, new Vector3(0, 0, 1.18f), MetalSubmesh);
            b.Tint = Color.white;
        }

        static void BuildMace(VRMeshBuilder b, bool magic)
        {
            b.Lathe(new Vector3(0, 0, -0.155f), new Vector3(0, 0, -0.13f), new[] { 0f, 0.4f, 1f }, new[] { 0.012f, 0.02f, 0.018f }, 12, AccentSubmesh);
            LeatherGrip(b, -0.13f, 0.05f, 0.0155f);
            b.Lathe(new Vector3(0, 0, 0.05f), new Vector3(0, 0, 0.44f), new[] { 0f, 0.1f, 0.9f, 1f }, new[] { 0.017f, 0.0145f, 0.0145f, 0.016f }, 12, MetalSubmesh);
            b.Torus(new Vector3(0, 0, 0.43f), Vector3.forward, 0.017f, 0.005f, 16, 6, AccentSubmesh);
            FlangedHead(b, 0.44f, 1f, 7);
            if (magic)
                b.Tint = GlowMask;
            b.Cone(new Vector3(0, 0, 0.62f), new Vector3(0, 0, 0.675f), 0.012f, 10, MetalSubmesh);
            b.Tint = Color.white;
            if (magic)
                Gem(b, new Vector3(0, 0, -0.165f), Vector3.forward, 0.009f);
        }

        /// <summary>Mace head with radial flanges whose edges glow when enchanted.</summary>
        public static void FlangedHead(VRMeshBuilder b, float z, float scale, int flanges)
        {
            b.Lathe(new Vector3(0, 0, z), new Vector3(0, 0, z + 0.185f * scale), new[] { 0f, 0.2f, 0.5f, 0.8f, 1f },
                new[] { 0.018f, 0.026f, 0.029f, 0.024f, 0.012f }, 14, MetalSubmesh);
            for (int i = 0; i < flanges; i++)
            {
                float a = i * Mathf.PI * 2f / flanges;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Vector3 normal = Vector3.Cross(radial, Vector3.forward);
                Vector3[] outline =
                {
                    radial * 0.018f + Vector3.forward * (z + 0.01f * scale), radial * 0.05f * scale + Vector3.forward * (z + 0.03f * scale),
                    radial * 0.063f * scale + Vector3.forward * (z + 0.08f * scale), radial * 0.063f * scale + Vector3.forward * (z + 0.13f * scale),
                    radial * 0.05f * scale + Vector3.forward * (z + 0.172f * scale), radial * 0.018f + Vector3.forward * (z + 0.188f * scale),
                };
                b.Tint = Gray(0.88f);
                b.Plate(radial * 0.036f * scale + Vector3.forward * (z + 0.1f * scale), normal, outline, 0.009f, 0.003f, MetalSubmesh, new Color(1.14f, 1.14f, 1.14f, 0f));
            }
            b.Tint = Color.white;
        }

        static void BuildFlail(VRMeshBuilder b, bool magic, bool loose)
        {
            LeatherGrip(b, -0.12f, 0.08f, 0.016f);
            b.Lathe(new Vector3(0, 0, -0.145f), new Vector3(0, 0, -0.12f), new[] { 0f, 0.4f, 1f }, new[] { 0.012f, 0.02f, 0.018f }, 12, AccentSubmesh);
            WoodHaft(b, 0.08f, 0.32f, 0.0165f, 0.016f);
            b.Lathe(new Vector3(0, 0, 0.318f), new Vector3(0, 0, 0.35f), new[] { 0f, 0.3f, 0.8f, 1f }, new[] { 0.018f, 0.02f, 0.016f, 0.008f }, 12, AccentSubmesh);
            if (magic)
                Gem(b, new Vector3(0, 0, -0.155f), Vector3.forward, 0.009f);
            if (loose)
                return;

            // Hanging forward and down from the eye on the cap
            b.Transform = Matrix4x4.TRS(FlailPivot, Quaternion.LookRotation(new Vector3(0, -0.55f, 0.83f)), Vector3.one);
            AddFlailHead(b, magic);
            b.Transform = Matrix4x4.identity;
        }

        /// <summary>Chain and spiked ball along +Z from the pivot, as one mesh so it can swing on its own.</summary>
        public static Mesh BuildFlailHead(bool magic)
        {
            VRMeshBuilder b = new VRMeshBuilder();
            AddFlailHead(b, magic);
            return b.ToMesh("Flail Head", false);
        }

        static void AddFlailHead(VRMeshBuilder b, bool magic)
        {
            Vector3 linkPos = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                b.Torus(linkPos, i % 2 == 0 ? Vector3.right : Vector3.up, 0.0095f, 0.0026f, 12, 6, MetalSubmesh);
                linkPos += Vector3.forward * 0.019f;
            }

            Vector3 ball = new Vector3(0, 0, FlailChainLength);
            b.Sphere(ball, 0.042f, 18, MetalSubmesh);
            if (magic)
                b.Tint = GlowMask;
            const int spikes = 14;
            for (int i = 0; i < spikes; i++)
            {
                // Fibonacci sphere spreads spikes evenly
                float y = 1f - (i + 0.5f) * 2f / spikes;
                float r = Mathf.Sqrt(1f - y * y);
                float a = i * 2.39996f;
                Vector3 n = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                b.Cone(ball + n * 0.036f, ball + n * 0.072f, 0.0085f, 8, MetalSubmesh);
            }
            b.Tint = Color.white;
        }

        static void BuildWarhammer(VRMeshBuilder b, bool magic)
        {
            LeatherGrip(b, -0.16f, 0.08f, 0.0165f);
            b.Lathe(new Vector3(0, 0, -0.185f), new Vector3(0, 0, -0.16f), new[] { 0f, 0.4f, 1f }, new[] { 0.013f, 0.021f, 0.019f }, 12, AccentSubmesh);
            WoodHaft(b, 0.08f, 0.665f, 0.017f, 0.016f);
            b.Box(new Vector3(0.0165f, 0, 0.59f), new Vector3(0.003f, 0.012f, 0.14f), MetalSubmesh);
            b.Box(new Vector3(-0.0165f, 0, 0.59f), new Vector3(0.003f, 0.012f, 0.14f), MetalSubmesh);

            const float headZ = 0.665f;
            b.Lathe(new Vector3(0, 0, headZ - 0.035f), new Vector3(0, 0, headZ + 0.035f), new[] { 0f, 0.2f, 0.8f, 1f }, new[] { 0.021f, 0.024f, 0.024f, 0.021f }, 8, MetalSubmesh);
            b.Lathe(new Vector3(0, 0.018f, headZ), new Vector3(0, 0.105f, headZ), new[] { 0f, 0.3f, 0.75f, 0.9f, 1f }, new[] { 0.022f, 0.025f, 0.03f, 0.034f, 0.033f }, 8, MetalSubmesh);
            if (magic)
                b.Tint = GlowMask;
            b.Lathe(new Vector3(0, -0.018f, headZ), new Vector3(0, -0.15f, headZ - 0.03f), new[] { 0f, 0.35f, 0.75f, 1f }, new[] { 0.02f, 0.014f, 0.007f, 0f }, 6, MetalSubmesh);
            b.Cone(new Vector3(0, 0, headZ + 0.033f), new Vector3(0, 0, headZ + 0.11f), 0.011f, 8, MetalSubmesh);
            b.Tint = Color.white;
        }

        static void BuildBattleaxe(VRMeshBuilder b, bool magic)
        {
            WoodHaft(b, -0.26f, 0.8f, 0.0175f, 0.016f);
            LeatherGrip(b, -0.22f, 0.02f, 0.0185f);
            b.Lathe(new Vector3(0, 0, -0.28f), new Vector3(0, 0, -0.255f), new[] { 0f, 0.4f, 1f }, new[] { 0.013f, 0.021f, 0.019f }, 12, AccentSubmesh);
            b.Lathe(new Vector3(0, 0, 0.62f), new Vector3(0, 0, 0.78f), new[] { 0f, 0.15f, 0.85f, 1f }, new[] { 0.021f, 0.025f, 0.025f, 0.021f }, 10, MetalSubmesh);

            // Bearded crescent blade on +Y, thick at the eye and honed thin at the edge
            Vector3[] outline =
            {
                P(0.025f, 0.775f), P(0.07f, 0.80f), P(0.13f, 0.85f), P(0.19f, 0.885f), P(0.215f, 0.85f),
                P(0.235f, 0.78f), P(0.242f, 0.70f), P(0.235f, 0.62f), P(0.215f, 0.55f), P(0.185f, 0.52f),
                P(0.15f, 0.555f), P(0.10f, 0.60f), P(0.06f, 0.625f), P(0.025f, 0.635f),
            };
            b.Tint = Gray(0.86f);
            b.Plate(P(0.12f, 0.70f), Vector3.right, outline, 0.016f, 0.0025f, MetalSubmesh, new Color(1.16f, 1.16f, 1.16f, 0f));
            b.Tint = Color.white;

            b.Box(new Vector3(0, -0.036f, 0.70f), new Vector3(0.03f, 0.04f, 0.06f), MetalSubmesh);
            b.Cone(new Vector3(0, 0, 0.778f), new Vector3(0, 0, 0.84f), 0.012f, 8, MetalSubmesh);
            if (magic)
                Gem(b, new Vector3(0.017f, 0.05f, 0.70f), Vector3.right, 0.01f);
        }

        #endregion

        #region Shield

        static void BuildShield(VRMeshBuilder b, bool magic)
        {
            // Round shield on the outside (+X) of the fist: domed face, iron rim, central boss
            b.Lathe(new Vector3(0.06f, 0, 0), new Vector3(0.098f, 0, 0),
                new[] { 0f, 0.2f, 0.45f, 0.65f, 0.85f, 1f },
                new[] { 0.29f, 0.3f, 0.27f, 0.2f, 0.11f, 0.075f }, 32, MetalSubmesh, Bands(6, 0.92f));
            if (magic)
                b.Tint = GlowMask;
            b.Torus(new Vector3(0.07f, 0, 0), Vector3.right, 0.296f, 0.009f, 40, 8, AccentSubmesh);
            b.Tint = Color.white;
            b.Lathe(new Vector3(0.096f, 0, 0), new Vector3(0.134f, 0, 0), new[] { 0f, 0.25f, 0.6f, 0.85f, 1f }, new[] { 0.078f, 0.072f, 0.06f, 0.035f, 0f }, 20, AccentSubmesh);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                b.Sphere(new Vector3(0.082f, Mathf.Cos(a) * 0.24f, Mathf.Sin(a) * 0.24f), 0.008f, 8, AccentSubmesh);
            }
            if (magic)
                Gem(b, new Vector3(0.135f, 0, 0), Vector3.right, 0.014f);
        }

        #endregion
    }
}
