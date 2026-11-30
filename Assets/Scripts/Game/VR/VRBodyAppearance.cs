// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Turns the player's equipped armour and clothing into the VR body's outfit: which pieces
//                  are worn (cuirass or tunic, pauldrons, greaves, boots, gauntlets, cloak, robe) and the colour,
//                  shine and surface pattern (cloth, leather, chain mail, plate) of each.
//

using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public enum VRArmorKind { None, Cloth, Leather, Chain, Plate }

    /// <summary>Colour, shine and procedural pattern of one body region.</summary>
    public struct VRSurface
    {
        public Color Color;
        public float Metallic;
        public float Smoothness;
        public VRArmorKind Kind;
        public Texture ItemArt;

        public VRSurface(Color color, float metallic, float smoothness, VRArmorKind kind)
        {
            Color = color;
            Metallic = metallic;
            Smoothness = smoothness;
            Kind = kind;
            ItemArt = null;
        }

        public void ApplyTo(Material material)
        {
            material.color = Color;
            material.SetFloat("_Metallic", Metallic);
            material.SetFloat("_Smoothness", Smoothness);
            material.SetFloat("_Glossiness", Smoothness);
            // Pattern ids match DaggerfallVR/Weapon: 1 cloth, 2 leather, 3 chain, 4 plate
            material.SetFloat("_Pattern", (int)Kind);
            material.SetFloat("_PatternScale", PatternScale(Kind));
            if (material.HasProperty("_ItemTex"))
            {
                // Reason: the whole inventory picture stretched on the body was a pixel smear, and the procedural
                // rings did not look like Daggerfall. A tiled patch of the item's own painted surface does both.
                Texture2D swatch = Kind != VRArmorKind.None ? VRArmorSwatch.Get(ItemArt) : null;
                material.SetTexture("_ItemTex", swatch);
                material.SetFloat("_UseItemTex", swatch ? 1f : 0f);
                material.SetFloat("_ItemScale", SwatchSize(Kind));
                if (swatch)
                    material.color = Color.white;
            }
        }

        /// <summary>Metres of body covered by one swatch tile: chain links and cloth weave stay small.</summary>
        static float SwatchSize(VRArmorKind kind)
        {
            switch (kind)
            {
                case VRArmorKind.Cloth: return 0.09f;
                case VRArmorKind.Leather: return 0.14f;
                case VRArmorKind.Chain: return 0.08f;
                default: return 0.18f;
            }
        }

        static float PatternScale(VRArmorKind kind)
        {
            switch (kind)
            {
                case VRArmorKind.Cloth: return 220f;
                case VRArmorKind.Leather: return 45f;
                case VRArmorKind.Chain: return 110f;
                default: return 30f;
            }
        }

        public override int GetHashCode()
        {
            int art = ItemArt ? ItemArt.GetInstanceID() : 0;
            return Color.GetHashCode() ^ (Metallic.GetHashCode() * 3) ^ (Smoothness.GetHashCode() * 7) ^ ((int)Kind * 131) ^ art;
        }
    }

    public static class VRBodyAppearance
    {
        static readonly VRSurface padding = new VRSurface(new Color(0.5f, 0.44f, 0.34f), 0f, 0.15f, VRArmorKind.Cloth);
        static readonly VRSurface skinDefault = new VRSurface(new Color(0.9f, 0.72f, 0.58f), 0f, 0.22f, VRArmorKind.None);
        public static VRSurface Chest = padding;        // Cuirass, or the shirt / tunic when no cuirass
        public static bool HasCuirass;
        public static bool HasGreaves;
        public static VRSurface Under = padding;        // Clothes showing below a cuirass and under pauldrons
        public static VRSurface Sleeves = padding;
        public static VRSurface RightPauldron = padding;
        public static VRSurface LeftPauldron = padding;
        public static bool HasRightPauldron;
        public static bool HasLeftPauldron;
        public static VRSurface RightSleeve = padding;  // Arm armour when worn, else the shirt's sleeves
        public static VRSurface LeftSleeve = padding;
        public static VRSurface Legs = padding;
        public static VRSurface Feet = padding;
        public static bool TallBoots;
        public static VRSurface Gloves = skinDefault;
        public static bool HasGauntlets;                 // Armour gauntlets: hands get plates and a flared cuff
        public static VRSurface Skin = skinDefault;
        public static VRSurface Cloak = padding;
        public static bool HasCloak;
        public static VRSurface Robe = padding;
        public static bool HasRobe;

        /// <summary>Incremented whenever the outfit changes, so renderers only update when needed.</summary>
        public static int Version { get; private set; }
        static int lastSignature;

        /// <summary>Re-reads equipment. Cheap enough to call a couple of times per second.</summary>
        public static void Refresh()
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null)
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            ItemEquipTable equip = player.ItemEquipTable;
            Skin = SkinFor(player.Race);

            DaggerfallUnityItem shirt = equip.GetItem(EquipSlots.ChestClothes);
            DaggerfallUnityItem cuirass = equip.GetItem(EquipSlots.ChestArmor);
            Under = shirt != null ? SurfaceOf(shirt) : (cuirass != null ? padding : Skin);
            Chest = cuirass != null ? SurfaceOf(cuirass) : Under;
            HasCuirass = cuirass != null;
            // Mail shirts have mail sleeves; plate and leather cuirasses show the shirt's (or padding) sleeves
            if (Chest.Kind == VRArmorKind.Chain)
                Sleeves = Chest;
            else if (shirt != null && !IsSleeveless(shirt))
                Sleeves = Under;
            else
                Sleeves = cuirass != null ? padding : Skin;

            HasRightPauldron = TryArmour(equip, EquipSlots.RightArm, out RightPauldron);
            HasLeftPauldron = TryArmour(equip, EquipSlots.LeftArm, out LeftPauldron);
            // Daggerfall's arm armour covers the whole arm on the paper doll, not only the shoulder
            RightSleeve = HasRightPauldron ? RightPauldron : Sleeves;
            LeftSleeve = HasLeftPauldron ? LeftPauldron : Sleeves;

            DaggerfallUnityItem greaves = equip.GetItem(EquipSlots.LegsArmor);
            DaggerfallUnityItem trousers = equip.GetItem(EquipSlots.LegsClothes);
            bool bareLegs = trousers != null && IsTemplate(trousers, (int)MensClothing.Loincloth, (int)WomensClothing.Loincloth);
            Legs = greaves != null ? SurfaceOf(greaves) : (trousers != null && !bareLegs ? SurfaceOf(trousers) : Skin);
            HasGreaves = greaves != null;

            DaggerfallUnityItem shoes = equip.GetItem(EquipSlots.Feet);
            Feet = shoes != null ? SurfaceOf(shoes) : Skin;
            TallBoots = shoes != null && (shoes.ItemGroup == ItemGroups.Armor || IsTemplate(shoes,
                (int)MensClothing.Tall_Boots, (int)MensClothing.Boots, (int)WomensClothing.Tall_boots, (int)WomensClothing.Boots));

            DaggerfallUnityItem gauntlets = equip.GetItem(EquipSlots.Gloves);
            Gloves = gauntlets != null ? SurfaceOf(gauntlets) : Skin;
            HasGauntlets = gauntlets != null && gauntlets.ItemGroup == ItemGroups.Armor;

            DaggerfallUnityItem cloak = equip.GetItem(EquipSlots.Cloak1) ?? equip.GetItem(EquipSlots.Cloak2);
            HasCloak = cloak != null;
            if (HasCloak)
                Cloak = SurfaceOf(cloak);

            DaggerfallUnityItem robe = IsRobe(shirt) ? shirt : (IsRobe(trousers) ? trousers : null);
            HasRobe = robe != null;
            if (HasRobe)
                Robe = SurfaceOf(robe);

            int signature = Signature();
            if (signature != lastSignature)
            {
                lastSignature = signature;
                Version++;
                Debug.LogFormat("DaggerfallVR: body outfit {0}{1}{2}{3}{4}{5}{6}{7}{8}{9}(chest look {10})",
                    Describe("cuirass", cuirass), Describe("shirt", shirt), Describe("right arm", equip.GetItem(EquipSlots.RightArm)),
                    Describe("left arm", equip.GetItem(EquipSlots.LeftArm)), Describe("greaves", greaves), Describe("legs", trousers),
                    Describe("feet", shoes), Describe("gloves", gauntlets), Describe("cloak", cloak), Describe("robe", robe), Chest.Kind);
            }
        }

        static int Signature()
        {
            int hash = 17;
            foreach (VRSurface s in new[] { Chest, Under, Sleeves, RightPauldron, LeftPauldron, Legs, Feet, Gloves, Skin, Cloak, Robe })
                hash = hash * 31 + s.GetHashCode();
            hash = hash * 31 + (HasRightPauldron ? 1 : 0) + (HasLeftPauldron ? 2 : 0) + (TallBoots ? 4 : 0) + (HasCloak ? 8 : 0) + (HasRobe ? 16 : 0) + (HasGauntlets ? 32 : 0)
                + (HasCuirass ? 64 : 0) + (HasGreaves ? 128 : 0);
            return hash;
        }

        static bool TryArmour(ItemEquipTable equip, EquipSlots slot, out VRSurface surface)
        {
            DaggerfallUnityItem item = equip.GetItem(slot);
            surface = item != null ? SurfaceOf(item) : padding;
            return item != null;
        }

        static bool IsClothing(DaggerfallUnityItem item)
        {
            return item != null && (item.ItemGroup == ItemGroups.MensClothing || item.ItemGroup == ItemGroups.WomensClothing);
        }

        static bool IsTemplate(DaggerfallUnityItem item, params int[] templates)
        {
            if (!IsClothing(item))
                return false;
            foreach (int template in templates)
            {
                if (item.TemplateIndex == template)
                    return true;
            }
            return false;
        }

        static bool IsSleeveless(DaggerfallUnityItem item)
        {
            return IsTemplate(item,
                (int)MensClothing.Straps, (int)MensClothing.Armbands, (int)MensClothing.Fancy_Armbands, (int)MensClothing.Sash,
                (int)MensClothing.Challenger_Straps, (int)WomensClothing.Brassier, (int)WomensClothing.Formal_brassier,
                (int)WomensClothing.Vest, (int)WomensClothing.Strapless_dress);
        }

        /// <summary>Long garments that hang below the knees.</summary>
        static bool IsRobe(DaggerfallUnityItem item)
        {
            return IsTemplate(item,
                (int)MensClothing.Kimono, (int)MensClothing.Plain_robes, (int)MensClothing.Priest_robes, (int)MensClothing.Long_Skirt,
                (int)WomensClothing.Evening_gown, (int)WomensClothing.Day_gown, (int)WomensClothing.Casual_dress,
                (int)WomensClothing.Strapless_dress, (int)WomensClothing.Plain_robes, (int)WomensClothing.Priestess_robes,
                (int)WomensClothing.Long_skirt);
        }

        static VRSurface SurfaceOf(DaggerfallUnityItem item)
        {
            VRSurface surface;
            if (item.ItemGroup != ItemGroups.Armor)
            {
                surface = new VRSurface(DyeColor(item.dyeColor), 0f, 0.15f, VRArmorKind.Cloth);
            }
            else
            {
                switch ((ArmorMaterialTypes)item.nativeMaterialValue)
                {
                    case ArmorMaterialTypes.Leather:
                        surface = new VRSurface(new Color(0.36f, 0.23f, 0.13f), 0f, 0.35f, VRArmorKind.Leather);
                        break;
                    case ArmorMaterialTypes.Chain:
                    case ArmorMaterialTypes.Chain2:
                        surface = new VRSurface(new Color(0.55f, 0.55f, 0.57f), 0.7f, 0.45f, VRArmorKind.Chain);
                        break;
                    default:
                        MetalTypes metal = DaggerfallUnity.Instance.ItemHelper.ConvertItemMaterialToAPIMetalType(item);
                        // Reason: fully metallic surfaces turn almost black away from bright reflections
                        surface = new VRSurface(VRWeaponLook.MetalColor(metal, VRWeaponMeshes.Model.None), 0.7f, 0.6f, VRArmorKind.Plate);
                        break;
                }
            }

            // The item's own picture carries its real colour (material tint, dye, artifact or replacement art)
            Color pictureColor;
            if (VRItemColors.TryGetColor(item, out pictureColor))
                surface.Color = Color.Lerp(surface.Color, pictureColor, 0.75f);
            if (DaggerfallUnity.Instance)
            {
                ImageData picture = DaggerfallUnity.Instance.ItemHelper.GetItemImage(item, true, true);
                surface.ItemArt = picture.texture;
            }
            return surface;
        }

        static string Describe(string slot, DaggerfallUnityItem item)
        {
            return item != null ? string.Format("{0}: {1}; ", slot, item.LongName) : string.Empty;
        }

        static Color DyeColor(DyeColors dye)
        {
            switch (dye)
            {
                case DyeColors.Blue: return new Color(0.2f, 0.27f, 0.52f);
                case DyeColors.Grey: return new Color(0.42f, 0.42f, 0.42f);
                case DyeColors.Red: return new Color(0.52f, 0.12f, 0.1f);
                case DyeColors.DarkBrown: return new Color(0.27f, 0.17f, 0.1f);
                case DyeColors.Purple: return new Color(0.36f, 0.17f, 0.42f);
                case DyeColors.LightBrown: return new Color(0.52f, 0.4f, 0.26f);
                case DyeColors.White: return new Color(0.8f, 0.78f, 0.72f);
                case DyeColors.Aquamarine: return new Color(0.24f, 0.52f, 0.52f);
                case DyeColors.Yellow: return new Color(0.72f, 0.62f, 0.24f);
                case DyeColors.Green: return new Color(0.21f, 0.4f, 0.19f);
                default: return padding.Color;
            }
        }

        static VRSurface SkinFor(Races race)
        {
            switch (race)
            {
                case Races.Redguard: return new VRSurface(new Color(0.45f, 0.3f, 0.2f), 0f, 0.25f, VRArmorKind.None);
                case Races.DarkElf: return new VRSurface(new Color(0.42f, 0.44f, 0.48f), 0f, 0.25f, VRArmorKind.None);
                case Races.HighElf: return new VRSurface(new Color(0.85f, 0.75f, 0.5f), 0f, 0.25f, VRArmorKind.None);
                case Races.WoodElf: return new VRSurface(new Color(0.68f, 0.52f, 0.36f), 0f, 0.25f, VRArmorKind.None);
                case Races.Khajiit: return new VRSurface(new Color(0.72f, 0.55f, 0.32f), 0f, 0.2f, VRArmorKind.Leather);
                case Races.Argonian: return new VRSurface(new Color(0.35f, 0.45f, 0.3f), 0f, 0.4f, VRArmorKind.Leather);
                default: return skinDefault;
            }
        }
    }
}
