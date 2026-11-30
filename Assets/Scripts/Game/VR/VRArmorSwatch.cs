// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Cuts a square of the painted material out of an armour or clothing picture (the chain links,
//                  plate, leather or cloth of the item as Daggerfall or DREAM painted it), to be tiled over the VR
//                  body. The square is taken where the picture is furthest from any see-through pixel, so it holds
//                  only the item's surface and no outline.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRArmorSwatch
    {
        const byte opaqueAlpha = 128;
        const int minHalfSize = 3;              // Pixels; smaller interiors give no usable surface
        const int maxSize = 256;                // Swatch texture side, pixels

        static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

        /// <summary>The swatch of a picture, or null when the picture has no solid interior.</summary>
        public static Texture2D Get(Texture picture)
        {
            if (!picture)
                return null;
            int key = picture.GetInstanceID();
            Texture2D swatch;
            if (cache.TryGetValue(key, out swatch))
                return swatch;

            Color32[] pixels;
            int width, height;
            swatch = null;
            if (VRPixelWeapon.ReadPixels(picture, out pixels, out width, out height))
                swatch = Cut(pixels, width, height, picture.name);
            cache[key] = swatch;
            return swatch;
        }

        static Texture2D Cut(Color32[] pixels, int width, int height, string name)
        {
            int[] distance = DistanceToEdge(pixels, width, height);
            int best = -1, bestDistance = 0;
            for (int i = 0; i < distance.Length; i++)
            {
                if (distance[i] > bestDistance)
                {
                    bestDistance = distance[i];
                    best = i;
                }
            }
            // Reason: a square inside the circle of clear surface around the deepest pixel
            int half = Mathf.FloorToInt(bestDistance * 0.7f);
            if (best < 0 || half < minHalfSize)
                return null;

            int cx = best % width, cy = best / width;
            int size = half * 2;
            int step = Mathf.Max(1, Mathf.CeilToInt(size / (float)maxSize));
            int side = size / step;
            Color32[] cut = new Color32[side * side];
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    Color32 c = pixels[(cy - half + y * step) * width + (cx - half + x * step)];
                    c.a = 255;
                    cut[y * side + x] = c;
                }
            }
            // Reason: mirrored tiling has no seams, so a patch of painted links or plate covers a whole sleeve
            Texture2D texture = new Texture2D(side, side, TextureFormat.RGBA32, true)
            {
                name = "VR Armour Swatch " + name,
                wrapMode = TextureWrapMode.Mirror,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            texture.SetPixels32(cut);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>Chessboard distance from each opaque pixel to the nearest see-through pixel or picture edge.</summary>
        static int[] DistanceToEdge(Color32[] pixels, int width, int height)
        {
            int[] d = new int[width * height];
            const int far = 1 << 20;
            for (int i = 0; i < d.Length; i++)
                d[i] = pixels[i].a >= opaqueAlpha ? far : 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (d[i] == 0)
                        continue;
                    int v = Mathf.Min(x, y) + 1;
                    if (x > 0) v = Mathf.Min(v, d[i - 1] + 1);
                    if (y > 0) v = Mathf.Min(v, d[i - width] + 1);
                    if (x > 0 && y > 0) v = Mathf.Min(v, d[i - width - 1] + 1);
                    if (x < width - 1 && y > 0) v = Mathf.Min(v, d[i - width + 1] + 1);
                    d[i] = Mathf.Min(d[i], v);
                }
            }
            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = width - 1; x >= 0; x--)
                {
                    int i = y * width + x;
                    if (d[i] == 0)
                        continue;
                    int v = Mathf.Min(width - x, height - y);
                    if (x < width - 1) v = Mathf.Min(v, d[i + 1] + 1);
                    if (y < height - 1) v = Mathf.Min(v, d[i + width] + 1);
                    if (x < width - 1 && y < height - 1) v = Mathf.Min(v, d[i + width + 1] + 1);
                    if (x > 0 && y < height - 1) v = Mathf.Min(v, d[i + width - 1] + 1);
                    d[i] = Mathf.Min(d[i], v);
                }
            }
            return d;
        }
    }
}
