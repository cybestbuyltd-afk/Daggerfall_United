// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Decides how a held item looks in VR: which item shape (katana, kite shield, artifact...),
//                  whether it carries glowing runes, and the glow colour taken from its enchantments' spell element.
//

using DaggerfallConnect.FallExe;
using DaggerfallConnect.Save;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    /// <summary>Everything that decides one hand model's mesh and materials.</summary>
    public struct VRWeaponSpec
    {
        public VRWeaponMeshes.Model Model;
        public VRWeaponMeshes.Shape Shape;
        public MetalTypes Metal;
        public bool Magic;              // Enchanted: runes, gems and edge glow
        public bool TwoHanded;          // Can be steadied with the off hand
        public Color Glow;              // Black when the item does not glow
        public float RimGlow;           // Glow around the silhouette; artifacts are brighter
        public bool ShiftingGlow;       // Glow colour cycles (Wabbajack)
        public Texture ItemArt;         // Inventory picture, so the blade is not the same grey as the armour

        public static VRWeaponSpec Plain(VRWeaponMeshes.Model model, MetalTypes metal = MetalTypes.None)
        {
            return new VRWeaponSpec { Model = model, Metal = metal, Glow = Color.black };
        }

        public bool SameMesh(VRWeaponSpec other)
        {
            return Model == other.Model && Shape == other.Shape && Magic == other.Magic && ItemArt == other.ItemArt;
        }
    }

    public static class VRWeaponStyle
    {
        static readonly Color defaultGlow = new Color(0.45f, 0.55f, 1f);

        /// <summary>Describes a held item. Shields and custom items without a matching shape use the family's standard model.</summary>
        public static VRWeaponSpec Describe(DaggerfallUnityItem item, VRWeaponMeshes.Model model, MetalTypes metal)
        {
            VRWeaponSpec spec = VRWeaponSpec.Plain(model, metal);
            if (item == null)
                return spec;

            // Reason: mods can add items that reuse a weapon family's animation; only shape items the game itself
            // would draw with this family, otherwise a modded spear could turn up looking like a katana
            if (model != VRWeaponMeshes.Model.Shield &&
                VRWeaponMeshes.FromWeaponType(DaggerfallUnity.Instance.ItemHelper.ConvertItemToAPIWeaponType(item)) != model)
                return spec;

            spec.Shape = ShapeFor(item);
            spec.TwoHanded = model != VRWeaponMeshes.Model.Bow && ItemEquipTable.GetItemHands(item) == ItemHands.Both;
            if (DaggerfallUnity.Instance)
                spec.ItemArt = DaggerfallUnity.Instance.ItemHelper.GetItemImage(item, true, false).texture;
            if (!item.IsEnchanted)
                return spec;

            spec.Magic = true;
            if (!VRSession.Config.MagicWeaponGlow)
                return spec;

            Color artifactColour;
            if (item.IsArtifact && ArtifactGlow(spec.Shape, out artifactColour))
            {
                spec.Glow = artifactColour * 1.2f;
                spec.RimGlow = 0.45f;
                spec.ShiftingGlow = spec.Shape == VRWeaponMeshes.Shape.Wabbajack;
            }
            else
            {
                spec.Glow = ElementColour(EnchantmentElement(item)) * 0.9f;
                spec.RimGlow = 0.18f;
            }
            return spec;
        }

        public static VRWeaponMeshes.Shape ShapeFor(DaggerfallUnityItem item)
        {
            if (item.ItemGroup == ItemGroups.Armor)
            {
                switch ((Armor)item.TemplateIndex)
                {
                    case Armor.Buckler: return VRWeaponMeshes.Shape.Buckler;
                    case Armor.Kite_Shield: return VRWeaponMeshes.Shape.KiteShield;
                    case Armor.Tower_Shield: return VRWeaponMeshes.Shape.TowerShield;
                    default: return VRWeaponMeshes.Shape.Standard;
                }
            }
            if (item.ItemGroup != ItemGroups.Weapons)
                return VRWeaponMeshes.Shape.Standard;

            if (item.IsArtifact)
            {
                // Same artifact identification as WeaponBasics.GetModdedWeaponFilename
                switch ((Weapons)item.TemplateIndex)
                {
                    case Weapons.Dagger: return VRWeaponMeshes.Shape.MehrunesRazor;
                    case Weapons.Staff: return IsWabbajack(item) ? VRWeaponMeshes.Shape.Wabbajack : VRWeaponMeshes.Shape.StaffOfMagnus;
                    case Weapons.Katana: return VRWeaponMeshes.Shape.EbonyBlade;
                    case Weapons.Claymore: return VRWeaponMeshes.Shape.Chrysamere;
                    case Weapons.Mace: return VRWeaponMeshes.Shape.MaceOfMolagBal;
                    case Weapons.Warhammer: return VRWeaponMeshes.Shape.Volendrung;
                    case Weapons.Long_Bow: return VRWeaponMeshes.Shape.AurielsBow;
                }
            }

            switch ((Weapons)item.TemplateIndex)
            {
                case Weapons.Tanto: return VRWeaponMeshes.Shape.Tanto;
                case Weapons.Shortsword: return VRWeaponMeshes.Shape.Shortsword;
                case Weapons.Wakazashi: return VRWeaponMeshes.Shape.Wakazashi;
                case Weapons.Broadsword: return VRWeaponMeshes.Shape.Broadsword;
                case Weapons.Saber: return VRWeaponMeshes.Shape.Saber;
                case Weapons.Katana: return VRWeaponMeshes.Shape.Katana;
                case Weapons.Claymore: return VRWeaponMeshes.Shape.Claymore;
                case Weapons.Dai_Katana: return VRWeaponMeshes.Shape.DaiKatana;
                case Weapons.War_Axe: return VRWeaponMeshes.Shape.WarAxe;
                case Weapons.Short_Bow: return VRWeaponMeshes.Shape.ShortBow;
                default: return VRWeaponMeshes.Shape.Standard;
            }
        }

        static bool IsWabbajack(DaggerfallUnityItem item)
        {
            DaggerfallEnchantment[] enchantments = item.LegacyEnchantments;
            if (enchantments == null)
                return false;
            foreach (DaggerfallEnchantment enchantment in enchantments)
            {
                if (enchantment.type == EnchantmentTypes.SpecialArtifactEffect && enchantment.param == (int)ArtifactsSubTypes.Wabbajack)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Element of the spell an enchantment casts, preferring "cast when strikes" (what the weapon does to
        /// enemies), then "cast when used" and "cast when held". None when no enchantment casts a classic spell.
        /// </summary>
        public static ElementTypes EnchantmentElement(DaggerfallUnityItem item)
        {
            DaggerfallEnchantment[] enchantments = item.LegacyEnchantments;
            if (enchantments == null || !GameManager.HasInstance || GameManager.Instance.EntityEffectBroker == null)
                return ElementTypes.None;

            ElementTypes best = ElementTypes.None;
            int bestRank = int.MaxValue;
            foreach (DaggerfallEnchantment enchantment in enchantments)
            {
                int rank = SpellRank(enchantment.type);
                if (rank >= bestRank)
                    continue;
                SpellRecord.SpellRecordData spell;
                if (!GameManager.Instance.EntityEffectBroker.GetClassicSpellRecord(enchantment.param, out spell))
                    continue;
                ElementTypes element = ClassicElement(spell.element);
                if (element == ElementTypes.None)
                    continue;
                best = element;
                bestRank = rank;
            }
            return best;
        }

        static int SpellRank(EnchantmentTypes type)
        {
            switch (type)
            {
                case EnchantmentTypes.CastWhenStrikes: return 0;
                case EnchantmentTypes.CastWhenUsed: return 1;
                case EnchantmentTypes.CastWhenHeld: return 2;
                default: return int.MaxValue;
            }
        }

        /// <summary>Same mapping as EntityEffectBroker.ClassicElementIndexToElementType, without throwing on bad data.</summary>
        static ElementTypes ClassicElement(int index)
        {
            switch (index)
            {
                case 0: return ElementTypes.Fire;
                case 1: return ElementTypes.Cold;
                case 2: return ElementTypes.Poison;
                case 3: return ElementTypes.Shock;
                case 4: return ElementTypes.Magic;
                default: return ElementTypes.None;
            }
        }

        public static Color ElementColour(ElementTypes element)
        {
            switch (element)
            {
                case ElementTypes.Fire: return new Color(1f, 0.42f, 0.12f);
                case ElementTypes.Cold: return new Color(0.45f, 0.8f, 1f);
                case ElementTypes.Poison: return new Color(0.35f, 0.95f, 0.3f);
                case ElementTypes.Shock: return new Color(0.7f, 0.75f, 1f);
                case ElementTypes.Magic: return new Color(0.8f, 0.35f, 1f);
                default: return defaultGlow;
            }
        }

        static bool ArtifactGlow(VRWeaponMeshes.Shape shape, out Color colour)
        {
            switch (shape)
            {
                case VRWeaponMeshes.Shape.MehrunesRazor: colour = new Color(1f, 0.3f, 0.12f); return true;
                case VRWeaponMeshes.Shape.EbonyBlade: colour = new Color(0.85f, 0.08f, 0.1f); return true;
                case VRWeaponMeshes.Shape.Chrysamere: colour = new Color(1f, 0.8f, 0.35f); return true;
                case VRWeaponMeshes.Shape.MaceOfMolagBal: colour = new Color(0.65f, 0.2f, 1f); return true;
                case VRWeaponMeshes.Shape.Volendrung: colour = new Color(1f, 0.62f, 0.2f); return true;
                case VRWeaponMeshes.Shape.StaffOfMagnus: colour = new Color(0.55f, 0.75f, 1f); return true;
                case VRWeaponMeshes.Shape.Wabbajack: colour = new Color(0.9f, 0.3f, 1f); return true;
                case VRWeaponMeshes.Shape.AurielsBow: colour = new Color(1f, 0.85f, 0.4f); return true;
                default: colour = defaultGlow; return false;
            }
        }

        /// <summary>Colour of the Wabbajack's shifting glow at a given time.</summary>
        public static Color Shifting(float time, Color baseColour)
        {
            Color hue = Color.HSVToRGB(Mathf.Repeat(time * 0.15f, 1f), 0.75f, 1f);
            return hue * baseColour.maxColorComponent;
        }
    }
}
