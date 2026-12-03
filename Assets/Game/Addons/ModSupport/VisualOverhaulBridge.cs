// Visual Overhaul writes light, shadows and the screen. These reads let the game keep one writer
// for the values both already set: ambient, shadow distance, and the core bloom, occlusion and vignette.
using System;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class VisualOverhaulBridge
    {
        static float nextRead = -1f;
        static bool postOn, bloomOn, occlusionOn, vignetteOn, shadowsOn, ambientOn;
        static float shadowDistance = 150f, interiorMul = 1f, dungeonMul = 1f;

        static void Refresh()
        {
            if (Time.unscaledTime < nextRead)
                return;
            nextRead = Time.unscaledTime + 1f;
            postOn = bloomOn = occlusionOn = vignetteOn = shadowsOn = ambientOn = false;
            interiorMul = dungeonMul = 1f;
            if (!BuiltInPacks.VisualOverhaulWanted() || ModManager.Instance == null)
                return;
            Mod mod = ModManager.Instance.GetModFromGUID(BuiltInPacks.VisualOverhaulGuid);
            if (mod == null || !mod.Enabled)
                return;
            ModSettings.ModSettings settings;
            try
            {
                settings = mod.GetSettings();
            }
            catch (Exception)
            {
                return;
            }
            if (settings == null)
                return;
            try
            {
                postOn = settings.GetBool("PostProcessing", "Enabled");
                bloomOn = postOn && settings.GetBool("PostProcessing", "Bloom");
                occlusionOn = postOn && settings.GetBool("PostProcessing", "AmbientOcclusion");
                vignetteOn = postOn && settings.GetBool("PostProcessing", "Vignette");
                shadowsOn = settings.GetBool("Shadows", "Enabled");
                shadowDistance = settings.GetFloat("Shadows", "ShadowDistance");
                ambientOn = settings.GetBool("Ambient", "Enabled");
                interiorMul = settings.GetFloat("Ambient", "InteriorAmbient");
                dungeonMul = settings.GetFloat("Ambient", "DungeonAmbient");
            }
            catch (Exception)
            {
                postOn = bloomOn = occlusionOn = vignetteOn = shadowsOn = ambientOn = false;
            }
        }

        /// <summary>True when this post effect is drawn by Visual Overhaul, so the core volume must not draw it too.</summary>
        public static bool PostEffectOn(string key)
        {
            Refresh();
            if (key == "Bloom")
                return bloomOn;
            if (key == "AmbientOcclusion")
                return occlusionOn;
            if (key == "Vignette")
                return vignetteOn;
            return false;
        }

        /// <summary>The one shadow distance while Visual Overhaul shadows are on. False leaves the game's three distances.</summary>
        public static bool TryShadowDistance(out float distance)
        {
            Refresh();
            distance = shadowDistance;
            return shadowsOn;
        }

        /// <summary>Scale for the ambient the game already chose. Outdoors and a turned-off page leave it unchanged.</summary>
        public static float AmbientMul(bool inside, bool dungeon)
        {
            if (!inside)
                return 1f;
            Refresh();
            if (!ambientOn)
                return 1f;
            return dungeon ? dungeonMul : interiorMul;
        }
    }
}
