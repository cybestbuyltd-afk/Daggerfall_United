// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Reads Daggerfall's painted sky images for the VR sky (VRSky). The headset never shows the
//                  images themselves (512 pixels per half circle: every painted tree is a blob the size of a
//                  hill). It shows what they say: the colour of the sky in each direction and height, the
//                  colours of cloud, distant land and haze, and how much of the sky is cloud.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRSkyImages
    {
        public const int FieldWidth = 64;       // Colour samples around the full circle
        public const int FieldHeight = 16;      // Colour samples from the horizon up
        // Reason: in an even sky with a few bright specks (the stars painted into the night image) the average
        // lies just above the sky itself; without a margin only the specks would count as "the brighter half"
        const int brightMargin = 4;
        const int evenSky = 8;                  // Cloud and open sky closer in brightness than this: no clouds

        /// <summary>What the live sky needs to know about one pair of painted images.</summary>
        public struct Look
        {
            public Color Open;          // Open sky between the clouds
            public Color Cloud;         // Cloud colour
            public Color Land;          // Distant trees and mountains
            public Color Haze;          // Haze at the foot of the images (also Daggerfall's fog colour)
            public float Cover;         // Share of the sky that is cloud
        }

        static readonly int[] binCount = new int[256];
        static readonly int[] binR = new int[256];
        static readonly int[] binG = new int[256];
        static readonly int[] binB = new int[256];
        /// <summary>Colour of the sky straight overhead, from the last Field call.</summary>
        public static Color Top = Color.gray;

        static Color32[] fieldPixels;
        static readonly Color32[] fieldRow = new Color32[FieldWidth];
        static int[] fieldSums;

        /// <summary>
        /// Measures the images (bottom row first, as DaggerfallSky builds them). skyFrom is the share of the image
        /// height above which rows hold sky and clouds; below it are the painted land and its haze.
        /// </summary>
        public static Look Measure(DaggerfallSky.SkyColors colors, float skyFrom)
        {
            Look look = new Look { Open = Color.gray, Cloud = Color.gray, Land = Color.gray, Haze = Color.gray, Cover = 0.5f };
            int width = colors.imageSize.x, height = colors.imageSize.y;
            Color32[][] images = { colors.west, colors.east };
            if (!Usable(colors.west, width, height) || !Usable(colors.east, width, height))
                return look;

            int skyRow = Mathf.Clamp(Mathf.FloorToInt(height * skyFrom), 1, height - 1);
            // Reason: large replacement images are sampled sparsely, the colours do not need every pixel
            int step = Mathf.Max(1, width / 512);

            // Sky: in every classic sky the painted clouds are darker than the open sky around them, so the
            // brightest quarter is open sky and the darkest quarter is cloud
            int total = Collect(images, width, skyRow, height, step);
            if (total > 0)
            {
                look.Cloud = Share(total / 4, false);
                look.Open = Share(total / 4, true);
                int middle = (Tone(look.Cloud) + Tone(look.Open)) / 2, cloudy = 0;
                for (int i = 0; i < middle; i++)
                    cloudy += binCount[i];
                look.Cover = Mathf.Clamp((float)cloudy / total, 0.2f, 0.9f);
                // An even sky (the night images) has no clouds to speak of; drawing some would only hide stars
                if (Tone(look.Open) - Tone(look.Cloud) < evenSky)
                    look.Cover = 0f;
            }

            // Land: the darker half of the rows under the sky (trees and mountains stand dark against it)
            total = Collect(images, width, Mathf.Min(height / 10, skyRow - 1), skyRow, step);
            if (total > 0)
                look.Land = Share(total / 2, false);

            // Haze: the bottom rows
            total = Collect(images, width, 0, Mathf.Max(1, height / 50), step);
            if (total > 0)
                look.Haze = Share(total, false);
            return look;
        }

        /// <summary>
        /// The colour of the open sky in every direction and height, as a small texture: left image on the left
        /// half, rows from skyFrom (bottom row of the texture) to the top of the images. Reuses target.
        /// </summary>
        // Reason: this keeps what matters of the painting at any resolution: where the sunrise glows, how the
        // sky darkens upward, which side is brighter. Each sample is the brighter half of its block of pixels,
        // so painted clouds and the tops of mountains do not darken it; clouds are drawn live on top.
        public static Texture2D Field(Color32[] left, Color32[] right, int width, int height, float skyFrom, Texture2D target)
        {
            if (!Usable(left, width, height) || !Usable(right, width, height))
                return target;
            if (!target)
            {
                target = new Texture2D(FieldWidth, FieldHeight, TextureFormat.RGBA32, false) { name = "VR Sky Colours" };
                target.filterMode = FilterMode.Bilinear;
                target.wrapModeU = TextureWrapMode.Repeat;
                target.wrapModeV = TextureWrapMode.Clamp;
            }
            if (fieldPixels == null)
            {
                fieldPixels = new Color32[FieldWidth * FieldHeight];
                fieldSums = new int[FieldWidth * 5];
            }

            int skyRow = Mathf.Clamp(Mathf.FloorToInt(height * skyFrom), 0, height - FieldHeight);
            int step = Mathf.Max(1, width / 512);
            int half = FieldWidth / 2;
            for (int row = 0; row < FieldHeight; row++)
            {
                int from = skyRow + (height - skyRow) * row / FieldHeight, to = skyRow + (height - skyRow) * (row + 1) / FieldHeight;
                // Per block: [0..2] colour sum, [3] brightness sum then average, [4] pixel count
                System.Array.Clear(fieldSums, 0, fieldSums.Length);
                for (int pass = 0; pass < 2; pass++)
                {
                    // Pass 0 finds each block's average brightness, pass 1 averages the pixels at least that bright
                    if (pass == 1)
                        for (int cell = 0; cell < FieldWidth; cell++)
                        {
                            fieldSums[cell * 5 + 3] /= Mathf.Max(1, fieldSums[cell * 5 + 4]);
                            fieldSums[cell * 5 + 4] = 0;
                        }

                    for (int side = 0; side < 2; side++)
                    {
                        Color32[] image = side == 0 ? left : right;
                        for (int y = from; y < to; y += step)
                        {
                            int start = y * width;
                            for (int x = 0; x < width; x += step)
                            {
                                Color32 c = image[start + x];
                                int at = (side * half + x * half / width) * 5;
                                int tone = (77 * c.r + 151 * c.g + 28 * c.b) >> 8;
                                if (pass == 0)
                                {
                                    fieldSums[at + 3] += tone;
                                    fieldSums[at + 4]++;
                                }
                                else if (tone >= fieldSums[at + 3] - brightMargin)
                                {
                                    fieldSums[at] += c.r;
                                    fieldSums[at + 1] += c.g;
                                    fieldSums[at + 2] += c.b;
                                    fieldSums[at + 4]++;
                                }
                            }
                        }
                    }
                }
                for (int cell = 0; cell < FieldWidth; cell++)
                {
                    int n = Mathf.Max(1, fieldSums[cell * 5 + 4]);
                    fieldPixels[row * FieldWidth + cell] = new Color32((byte)(fieldSums[cell * 5] / n), (byte)(fieldSums[cell * 5 + 1] / n), (byte)(fieldSums[cell * 5 + 2] / n), 255);
                }
            }

            // Reason: towards the top the directions close in on each other, so side-to-side differences there
            // would show as streaks pointing at the zenith; each row is averaged over more of the circle
            for (int row = 1; row < FieldHeight; row++)
            {
                int reach = (row + 1) / 2;
                for (int cell = 0; cell < FieldWidth; cell++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int k = -reach; k <= reach; k++)
                    {
                        Color32 c = fieldPixels[row * FieldWidth + (cell + k + FieldWidth) % FieldWidth];
                        r += c.r;
                        g += c.g;
                        b += c.b;
                    }
                    int n = reach * 2 + 1;
                    fieldRow[cell] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
                System.Array.Copy(fieldRow, 0, fieldPixels, row * FieldWidth, FieldWidth);
            }

            // Straight overhead every direction meets, so the sky there is the average of the top row
            int topR = 0, topG = 0, topB = 0;
            for (int cell = 0; cell < FieldWidth; cell++)
            {
                Color32 c = fieldPixels[(FieldHeight - 1) * FieldWidth + cell];
                topR += c.r;
                topG += c.g;
                topB += c.b;
            }
            Top = new Color(topR / (255f * FieldWidth), topG / (255f * FieldWidth), topB / (255f * FieldWidth), 1f);

            target.SetPixels32(fieldPixels);
            target.Apply(false);
            return target;
        }

        static bool Usable(Color32[] image, int width, int height)
        {
            return image != null && width > 0 && height >= FieldHeight * 2 && image.Length >= width * height;
        }

        static int Tone(Color c)
        {
            return Mathf.Clamp(Mathf.RoundToInt((0.3f * c.r + 0.59f * c.g + 0.11f * c.b) * 255f), 0, 255);
        }

        /// <summary>Sorts the pixels of rows [fromRow, toRow) of both images into brightness bins; returns how many.</summary>
        static int Collect(Color32[][] images, int width, int fromRow, int toRow, int step)
        {
            System.Array.Clear(binCount, 0, 256);
            System.Array.Clear(binR, 0, 256);
            System.Array.Clear(binG, 0, 256);
            System.Array.Clear(binB, 0, 256);
            int total = 0;
            for (int n = 0; n < images.Length; n++)
            {
                Color32[] image = images[n];
                for (int y = fromRow; y < toRow; y += step)
                {
                    int start = y * width;
                    for (int x = 0; x < width; x += step, total++)
                    {
                        Color32 c = image[start + x];
                        int tone = (77 * c.r + 151 * c.g + 28 * c.b) >> 8;
                        binCount[tone]++;
                        binR[tone] += c.r;
                        binG[tone] += c.g;
                        binB[tone] += c.b;
                    }
                }
            }
            return total;
        }

        /// <summary>Average colour of about the `take` darkest (or brightest) pixels collected.</summary>
        static Color Share(int take, bool brightest)
        {
            long r = 0, g = 0, b = 0, taken = 0;
            for (int i = 0; i < 256 && taken < take; i++)
            {
                int bin = brightest ? 255 - i : i;
                // Reason: the last bin is taken whole; a few pixels more or less do not change the average
                r += binR[bin];
                g += binG[bin];
                b += binB[bin];
                taken += binCount[bin];
            }
            if (taken == 0)
                return Color.gray;
            return new Color(r / (255f * taken), g / (255f * taken), b / (255f * taken), 1f);
        }
    }
}
