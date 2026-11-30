// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Materials of the VR hand and weapon models: one per procedural submesh (metal, wood/leather,
//                  fittings, glove), and the metal tint and enchantment glow applied to them.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRWeaponLook
    {
        static readonly Color leather = new Color(0.28f, 0.18f, 0.1f);
        static readonly Color brass = new Color(0.72f, 0.56f, 0.25f);
        static readonly Color glove = new Color(0.17f, 0.12f, 0.09f);

        /// <summary>One material per VRWeaponMeshes submesh: metal, wood/leather, fittings, glove.</summary>
        public static Material[] CreateMaterials()
        {
            return new[]
            {
                VRMaterials.CreateWeapon(Color.gray, 0.9f, 0.72f),
                VRMaterials.CreateWeapon(leather, 0f, 0.22f),
                VRMaterials.CreateWeapon(brass, 0.85f, 0.6f),
                VRMaterials.CreateWeapon(glove, 0f, 0.3f),
            };
        }

        /// <summary>Material of a weapon made from its picture: the pixels carry the colour, so the tint stays white.</summary>
        public static Material CreatePictureMaterial()
        {
            return VRMaterials.CreateWeapon(Color.white, 0.25f, 0.4f);
        }

        /// <summary>Enchantment glow of a picture weapon (its silhouette only; pixels have no glowing faces).</summary>
        public static void ApplyPictureLook(Material material, VRWeaponSpec spec)
        {
            if (material.HasProperty("_PictureTex"))
            {
                material.SetTexture("_PictureTex", VRPixelWeapon.PictureFor(spec.ItemArt));
                material.SetFloat("_UsePicture", spec.ItemArt ? 1f : 0f);
            }
            Color glow = spec.ShiftingGlow ? VRWeaponStyle.Shifting(Time.time, spec.Glow) : spec.Glow;
            SetGlow(material, glow, Mathf.Max(spec.RimGlow, spec.Magic ? 0.3f : 0f), spec.RimGlow > 0.3f ? 1f : 0.4f);
        }

        /// <summary>Metal tint and enchantment glow of a weapon's materials.</summary>
        public static void ApplyLook(Material[] materials, VRWeaponSpec spec)
        {
            Material metal = materials[VRWeaponMeshes.MetalSubmesh];
            metal.color = MetalColor(spec.Metal, spec.Model);
            if (metal.HasProperty("_ItemTex"))
            {
                // Reason: the inventory icon sat on the blade as a second, broken sword
                metal.SetTexture("_ItemTex", null);
                metal.SetFloat("_UseItemTex", 0f);
            }
            // Leather shields, wooden staves and bows have no metal type: keep them matte
            bool isMetal = spec.Metal != MetalTypes.None;
            metal.SetFloat("_Metallic", isMetal ? 0.9f : 0.1f);
            metal.SetFloat("_Smoothness", isMetal ? 0.72f : 0.35f);

            Color glow = spec.ShiftingGlow ? VRWeaponStyle.Shifting(Time.time, spec.Glow) : spec.Glow;
            // Artifacts pulse clearly; ordinary enchantments only shimmer
            float pulse = spec.RimGlow > 0.3f ? 1f : 0.4f;
            SetGlow(metal, glow, spec.RimGlow, pulse);
            SetGlow(materials[VRWeaponMeshes.AccentSubmesh], glow, spec.RimGlow, pulse);
        }

        static void SetGlow(Material material, Color glow, float rim, float pulse)
        {
            material.SetColor("_EmissionColor", glow);
            material.SetFloat("_RimGlow", rim);
            material.SetFloat("_GlowPulse", pulse);
        }

        public static Color MetalColor(MetalTypes metal, VRWeaponMeshes.Model model)
        {
            switch (metal)
            {
                case MetalTypes.Iron: return new Color(0.42f, 0.42f, 0.44f);
                case MetalTypes.Steel: return new Color(0.68f, 0.7f, 0.74f);
                case MetalTypes.Silver: return new Color(0.86f, 0.87f, 0.9f);
                case MetalTypes.Elven: return new Color(0.72f, 0.84f, 0.66f);
                case MetalTypes.Dwarven: return new Color(0.78f, 0.6f, 0.33f);
                case MetalTypes.Mithril: return new Color(0.62f, 0.78f, 0.92f);
                case MetalTypes.Adamantium: return new Color(0.33f, 0.38f, 0.44f);
                case MetalTypes.Ebony: return new Color(0.1f, 0.08f, 0.1f);
                case MetalTypes.Orcish: return new Color(0.33f, 0.42f, 0.28f);
                case MetalTypes.Daedric: return new Color(0.45f, 0.07f, 0.07f);
                default:
                    // Wooden staves/bows and leather shields have no metal type
                    return model == VRWeaponMeshes.Model.Shield ? new Color(0.45f, 0.3f, 0.16f) : new Color(0.55f, 0.55f, 0.57f);
            }
        }
    }
}
