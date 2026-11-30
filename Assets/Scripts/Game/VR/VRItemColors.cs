// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Average colour of an item's inventory picture, so the VR body takes the look of what is
//                  actually worn: Daggerfall tints armour pictures by material (iron, dwarven, ebony...) and
//                  clothing by dye, and texture replacement mods change them further.
//

using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRItemColors
    {
        const int sampleSize = 32;

        // Key: picture archive, record and dye; null when the picture could not be read
        static readonly Dictionary<long, Color?> cache = new Dictionary<long, Color?>();
        static bool warned;

        public static bool TryGetColor(DaggerfallUnityItem item, out Color color)
        {
            color = Color.gray;
            if (item == null || !DaggerfallUnity.Instance)
                return false;

            long key = ((long)item.InventoryTextureArchive << 32) | ((long)item.InventoryTextureRecord << 8) | ((long)item.dyeColor & 0xff);
            Color? cached;
            if (!cache.TryGetValue(key, out cached))
            {
                cached = Sample(item);
                cache[key] = cached;
            }
            if (!cached.HasValue)
                return false;
            color = cached.Value;
            return true;
        }

        static Color? Sample(DaggerfallUnityItem item)
        {
            Texture2D copy = null;
            RenderTexture previous = RenderTexture.active;
            RenderTexture rt = null;
            try
            {
                Texture2D picture = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(item).texture;
                if (!picture)
                    return null;

                // Reason: inventory textures are usually not CPU-readable (and replacements can be large),
                // so shrink a GPU copy and read that back
                rt = RenderTexture.GetTemporary(sampleSize, sampleSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                Graphics.Blit(picture, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(sampleSize, sampleSize, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, sampleSize, sampleSize), 0, 0);
                return Average(copy.GetPixels32());
            }
            catch (Exception ex)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarningFormat("DaggerfallVR: could not read item picture for body colours: {0}", ex.Message);
                }
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                if (rt)
                    RenderTexture.ReleaseTemporary(rt);
                if (copy)
                    UnityEngine.Object.Destroy(copy);
            }
        }

        static Color? Average(Color32[] pixels)
        {
            float r = 0, g = 0, b = 0, weight = 0;
            foreach (Color32 p in pixels)
            {
                if (p.a < 128)
                    continue;
                // Skip the dark outlines Daggerfall draws around item pictures
                if (Mathf.Max(p.r, Mathf.Max(p.g, p.b)) < 20)
                    continue;
                r += p.r;
                g += p.g;
                b += p.b;
                weight += 1f;
            }
            if (weight < 8f)
                return null;
            return new Color(r / weight / 255f, g / weight / 255f, b / weight / 255f);
        }
    }
}
