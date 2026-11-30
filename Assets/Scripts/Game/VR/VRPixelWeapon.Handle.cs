// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Handle of a picture weapon. Paper-doll pictures leave the handle empty because the doll's hand
//                  covers it; this finds that empty stretch, so the VR hand closes on it, and fills it with a
//                  leather-wrapped handle so the blade does not float above the fist.
//

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.Game.VR
{
    public static partial class VRPixelWeapon
    {
        /// <summary>
        /// Turns the weapon's axis to run from the pommel to where the picture resumes above the empty handle.
        /// Reason: a heavy axe or hammer head pulls the picture's main axis off the haft, which put the handle
        /// beside the painted haft instead of along it.
        /// </summary>
        static Vector2 HandleAxis(List<Vector2> points, Vector2 mean, Vector2 tip, float gripRatio)
        {
            float tMin, tMax;
            Extent(points, mean, tip, out tMin, out tMax);
            float pictureLength = tMax - tMin + 1f;
            Vector2 side = new Vector2(-tip.y, tip.x);
            float line = SliceCentre(points, mean, tip, side, tMin, tMin + pictureLength * 0.04f);
            float low, high;
            if (!GripGap(points, mean, tip, side, line, Mathf.Max(2f, pictureLength * 0.012f), tMin, pictureLength,
                tMin + gripRatio * pictureLength, out low, out high))
                return tip;
            Vector2 pommel, haft;
            if (!SliceCentroid(points, mean, tip, tMin, low, out pommel) ||
                !SliceCentroid(points, mean, tip, high, high + pictureLength * 0.04f, out haft))
                return tip;
            Vector2 axis = (haft - pommel).normalized;
            return Vector2.Angle(axis, tip) < 25f ? axis : tip;
        }

        static bool SliceCentroid(List<Vector2> points, Vector2 mean, Vector2 tip, float from, float to, out Vector2 centroid)
        {
            centroid = Vector2.zero;
            int count = 0;
            foreach (Vector2 p in points)
            {
                float t = Vector2.Dot(p - mean, tip);
                if (t >= from && t <= to)
                {
                    centroid += p;
                    count++;
                }
            }
            if (count > 0)
                centroid /= count;
            return count > 0;
        }

        /// <summary>Average offset across the axis of the pixels between two points along it.</summary>
        static float SliceCentre(List<Vector2> points, Vector2 mean, Vector2 tip, Vector2 side, float from, float to)
        {
            float sum = 0;
            int count = 0;
            foreach (Vector2 p in points)
            {
                float t = Vector2.Dot(p - mean, tip);
                if (t >= from && t <= to)
                {
                    sum += Vector2.Dot(p - mean, side);
                    count++;
                }
            }
            return count > 0 ? sum / count : 0f;
        }

        /// <summary>
        /// The empty stretch of the handle line nearest the grip (positions along the axis, like gripT), between
        /// pommel and guard: no pixel within band of the line, at least 4% of the length, not touching either end.
        /// </summary>
        static bool GripGap(List<Vector2> points, Vector2 mean, Vector2 tip, Vector2 side, float line, float band, float tMin,
            float pictureLength, float gripT, out float low, out float high)
        {
            low = high = 0f;
            int bins = Mathf.CeilToInt(pictureLength) + 1;
            int[] counts = new int[bins];
            foreach (Vector2 p in points)
            {
                Vector2 d = p - mean;
                if (Mathf.Abs(Vector2.Dot(d, side) - line) > band)
                    continue;
                int bin = Mathf.FloorToInt(Vector2.Dot(d, tip) - tMin);
                if (bin >= 0 && bin < bins)
                    counts[bin]++;
            }
            int origin = Mathf.Clamp(Mathf.FloorToInt(gripT - tMin), 0, bins - 1);
            int start = origin;
            int reach = Mathf.CeilToInt(pictureLength * 0.2f);
            for (int step = 1; step <= reach && counts[start] != 0; step++)
            {
                if (origin + step < bins && counts[origin + step] == 0)
                    start = origin + step;
                else if (origin - step >= 0 && counts[origin - step] == 0)
                    start = origin - step;
            }
            if (counts[start] != 0)
                return false;
            int a = start, b = start;
            while (a > 0 && counts[a - 1] == 0)
                a--;
            while (b < bins - 1 && counts[b + 1] == 0)
                b++;
            if (a == 0 || b == bins - 1 || b - a + 1 < pictureLength * 0.04f)
                return false;
            low = a + tMin;
            high = b + 1 + tMin;
            return true;
        }

        /// <summary>
        /// Paints every empty stretch of the handle line that lies between painted parts (the grip, and breaks in
        /// a staff or haft) with the weapon's own pixels: each row across the handle blends from the painted pixel
        /// just before the gap to the one just after it. Returns whether any pixel was filled.
        /// </summary>
        static bool FillGaps(Color32[] pixels, int width, int height, Vector2 mean, Vector2 tip, Vector2 side, float line,
            float halfWidth, float tMin, float pictureLength)
        {
            int bins = Mathf.CeilToInt(pictureLength) + 1;
            int[] counts = new int[bins];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * width + x].a < opaqueAlpha)
                        continue;
                    Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - mean;
                    if (Mathf.Abs(Vector2.Dot(d, side) - line) > halfWidth)
                        continue;
                    int bin = Mathf.FloorToInt(Vector2.Dot(d, tip) - tMin);
                    if (bin >= 0 && bin < bins)
                        counts[bin]++;
                }
            }

            bool filled = false;
            for (int a = 1; a < bins - 1; a++)
            {
                if (counts[a] != 0 || counts[a - 1] == 0)
                    continue;
                int b = a;
                while (b < bins - 1 && counts[b + 1] == 0)
                    b++;
                // Reason: an empty stretch reaching the end of the picture or a third of its length is not a break in
                // a handle, and one past two thirds of the way up lies inside an axe or hammer head
                if (b < bins - 1 && b - a + 1 <= pictureLength * 0.35f && b <= pictureLength * 0.65f)
                {
                    FillGap(pixels, width, height, mean, tip, side, line, halfWidth, a + tMin, b + 1 + tMin);
                    filled = true;
                }
                a = b;
            }
            return filled;
        }

        static void FillGap(Color32[] pixels, int width, int height, Vector2 mean, Vector2 tip, Vector2 side, float line,
            float halfWidth, float low, float high)
        {
            // Reason: the handle keeps the width of the painted parts at both ends of the gap, tapering from one
            // to the other, instead of a fixed thin strip of another shade
            float window = halfWidth * 3f;
            float lowMin, lowMax, highMin, highMax;
            if (!SliceExtent(pixels, width, height, mean, tip, side, line, window, low - 3f, low, out lowMin, out lowMax))
                lowMin = lowMax = 0f;
            if (!SliceExtent(pixels, width, height, mean, tip, side, line, window, high, high + 3f, out highMin, out highMax))
            {
                highMin = lowMin;
                highMax = lowMax;
            }
            // A narrow end (a pommel's point) would pinch the handle; keep at least the handle width
            Widen(ref lowMin, ref lowMax, halfWidth);
            Widen(ref highMin, ref highMax, halfWidth);
            // Reason: the end at a crossguard or a pommel ball is wider than the grip; the grip keeps the narrower width
            float grip = Mathf.Min(lowMax - lowMin, highMax - highMin) * 0.5f;
            Narrow(ref lowMin, ref lowMax, grip);
            Narrow(ref highMin, ref highMax, grip);
            Color32 lowAverage = SliceAverage(pixels, width, height, mean, tip, side, line, window, low - 3f, low);
            Color32 highAverage = SliceAverage(pixels, width, height, mean, tip, side, line, window, high, high + 3f);

            // Reason: DREAM paints the pommel a little off the line of the grip or haft. Joining them bent or
            // zig-zagged the handle; the handle runs straight along the weapon from the painted part above the gap,
            // and the pommel moves onto that line.
            float lowCentre = (lowMin + lowMax) * 0.5f, highCentre = (highMin + highMax) * 0.5f;
            ShiftBelow(pixels, width, height, mean, tip, low, side * (highCentre - lowCentre));
            lowCentre = highCentre;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (pixels[i].a >= opaqueAlpha)
                        continue;
                    Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - mean;
                    float t = Vector2.Dot(d, tip);
                    if (t < low || t >= high)
                        continue;
                    float f = Mathf.InverseLerp(low, high, t);
                    float centre = highCentre;
                    float sMin = line + centre - grip, sMax = line + centre + grip;
                    float s = Vector2.Dot(d, side);
                    if (s < sMin || s > sMax)
                        continue;
                    // The same place across the handle at each end keeps the painted shading (lit side, dark edge)
                    float u = Mathf.InverseLerp(sMin, sMax, s);
                    Color32 before = PixelAt(pixels, width, height, mean + tip * (low - 1f) + side * (line + Mathf.Lerp(lowMin, lowMax, u)), lowAverage);
                    Color32 after = PixelAt(pixels, width, height, mean + tip * (high + 1f) + side * (line + Mathf.Lerp(highMin, highMax, u)), highAverage);
                    Color32 c = Color32.Lerp(before, after, f);
                    c.a = 255;
                    pixels[i] = c;
                }
            }
        }

        /// <summary>Moves every painted pixel before a point along the axis (the pommel end) by offset pixels.</summary>
        static void ShiftBelow(Color32[] pixels, int width, int height, Vector2 mean, Vector2 tip, float before, Vector2 offset)
        {
            int dx = Mathf.RoundToInt(offset.x), dy = Mathf.RoundToInt(offset.y);
            if (dx == 0 && dy == 0)
                return;
            List<KeyValuePair<int, Color32>> moved = new List<KeyValuePair<int, Color32>>();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (pixels[i].a < opaqueAlpha || Vector2.Dot(new Vector2(x + 0.5f, y + 0.5f) - mean, tip) >= before)
                        continue;
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height)
                        moved.Add(new KeyValuePair<int, Color32>(ny * width + nx, pixels[i]));
                    pixels[i] = new Color32(0, 0, 0, 0);
                }
            }
            foreach (KeyValuePair<int, Color32> p in moved)
                pixels[p.Key] = p.Value;
        }

        static void Narrow(ref float min, ref float max, float halfWidth)
        {
            float centre = (min + max) * 0.5f;
            min = centre - halfWidth;
            max = centre + halfWidth;
        }

        static void Widen(ref float min, ref float max, float halfWidth)
        {
            float centre = (min + max) * 0.5f;
            if (max - min < halfWidth * 2f)
            {
                min = centre - halfWidth;
                max = centre + halfWidth;
            }
        }

        /// <summary>Lowest and highest offset from the handle line of the painted pixels in a slice along the axis.</summary>
        static bool SliceExtent(Color32[] pixels, int width, int height, Vector2 mean, Vector2 tip, Vector2 side, float line,
            float window, float from, float to, out float min, out float max)
        {
            min = float.MaxValue;
            max = float.MinValue;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * width + x].a < opaqueAlpha)
                        continue;
                    Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - mean;
                    float t = Vector2.Dot(d, tip);
                    float s = Vector2.Dot(d, side) - line;
                    if (t < from || t >= to || Mathf.Abs(s) > window)
                        continue;
                    min = Mathf.Min(min, s - 0.5f);
                    max = Mathf.Max(max, s + 0.5f);
                }
            }
            return max > min;
        }

        static Color32 PixelAt(Color32[] pixels, int width, int height, Vector2 p, Color32 fallback)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            if (x < 0 || y < 0 || x >= width || y >= height)
                return fallback;
            Color32 c = pixels[y * width + x];
            return c.a >= opaqueAlpha ? c : fallback;
        }

        /// <summary>Average colour of the painted pixels near the handle line between two points along it.</summary>
        static Color32 SliceAverage(Color32[] pixels, int width, int height, Vector2 mean, Vector2 tip, Vector2 side, float line,
            float halfWidth, float from, float to)
        {
            float r = 0, g = 0, b = 0;
            int count = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color32 c = pixels[y * width + x];
                    if (c.a < opaqueAlpha)
                        continue;
                    Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - mean;
                    float t = Vector2.Dot(d, tip);
                    if (t < from || t >= to || Mathf.Abs(Vector2.Dot(d, side) - line) > halfWidth)
                        continue;
                    r += c.r; g += c.g; b += c.b;
                    count++;
                }
            }
            if (count == 0)
                return new Color32(82, 52, 30, 255);
            return new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
        }
    }
}
