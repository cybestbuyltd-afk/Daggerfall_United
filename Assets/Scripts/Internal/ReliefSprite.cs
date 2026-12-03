// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Gives a flat picture of a person a rounded body, so it is lit like a body and has depth.

using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Builds, for one picture of a person, a mesh that bulges toward the viewer where the body is: thin limbs
    /// become round limbs, the trunk a rounded trunk. The picture is drawn on it exactly as on the flat card.
    /// Reason: a person drawn on a flat card is lit evenly whatever the sun does, and both eyes of a headset see
    /// the same flat sheet - it looks like paper. A rounded body takes light on the side that faces the sun and
    /// has real depth between the eyes.
    /// The shape comes from the outline alone (any picture works: original, DREAM, repainted): the height h over
    /// the body solves "h bends down by the same amount everywhere and is 0 at the outline"; its square root is a
    /// half circle across a limb and a half ball across a head.
    /// Off with "-flatpeople"; "-relief depth light" (two numbers) changes how deep and how strongly lit.
    /// </summary>
    public static class ReliefSprite
    {
        const int Rows = 72;               // cells from feet to head; columns follow the picture's shape
        const float MaxDepth = 0.15f;      // metres; nobody is rounder than this in front of their own outline
        const int Passes = 90;

        static readonly Dictionary<long, Mesh> cache = new Dictionary<long, Mesh>();
        static Texture2D readback;
        static int known = -1;
        static float depth = 0.8f;         // 1 = a limb as deep as it is wide
        static float light = 0.55f;        // 0 = lit as the flat card was, 1 = lit by its own shape alone

        /// <summary>False when the player turned rounded bodies off, or the game was started with "-flatpeople".</summary>
        public static bool Enabled
        {
            get
            {
                if (known < 0)
                {
                    known = SceneControl.HasLaunchArg("-flatpeople") ? 0 : 1;
                    string[] args = System.Environment.GetCommandLineArgs();
                    for (int i = 0; i < args.Length - 2; i++)
                    {
                        float d, l;
                        if (args[i] == "-relief" &&
                            float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out d) &&
                            float.TryParse(args[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out l))
                        {
                            depth = Mathf.Clamp(d, 0f, 2f);
                            light = Mathf.Clamp01(l);
                        }
                    }
                }
                // Reason: the player's own choice (add-on page "New Townspeople" > Rounded bodies) is asked each
                // time, so it counts as soon as it is changed
                return known == 1 && DaggerfallUnity.Settings.RoundedPeople;
            }
        }

        /// <summary>
        /// The rounded mesh for one picture. It fills the same unit square as the flat card (x and y from -0.5
        /// to 0.5, scaled by the caller to the body's size) and bulges along +z, toward the viewer.
        /// </summary>
        /// <param name="texture">The picture, or the sheet it is part of.</param>
        /// <param name="uv">The part of the texture that is this picture (0,0,1,1 for a whole texture).</param>
        /// <param name="part">Which picture of a sheet this is (0 for a whole texture); only tells meshes apart.</param>
        /// <param name="size">Width and height of the body in metres.</param>
        public static Mesh Get(Texture texture, Rect uv, int part, Vector2 size)
        {
            if (texture == null || size.x <= 0 || size.y <= 0)
                return null;
            long key = ((long)texture.GetInstanceID() << 16) ^ (long)part;
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh != null)
                return mesh;

            // Reason: pictures of towns left behind are never asked for again; their meshes are let go in one sweep
            if (cache.Count > 1200)
            {
                foreach (Mesh old in cache.Values)
                    if (old != null)
                        Object.Destroy(old);
                cache.Clear();
            }

            float cell = size.y / Rows;
            int cols = Mathf.Clamp(Mathf.RoundToInt(size.x / cell), 8, 96);
            bool[] body = Outline(texture, uv, cols, Rows);
            float[] height = Inflate(body, cols, Rows);
            mesh = Build(body, height, cols, Rows, uv, size);
            if (SceneControl.HasLaunchArg("-reliefdump"))
                Dump(texture, part, body, height, cols, Rows, mesh);
            cache[key] = mesh;
            return mesh;
        }

        // Where the body is, one answer per cell, row 0 at the feet
        static bool[] Outline(Texture texture, Rect uv, int cols, int rows)
        {
            // Reason: pictures from packs cannot be read by a script, but any picture can be drawn small and read back
            RenderTexture small = RenderTexture.GetTemporary(cols, rows, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(texture, small, new Vector2(uv.width, uv.height), new Vector2(uv.x, uv.y));
            RenderTexture.active = small;
            if (readback == null || readback.width != cols || readback.height != rows)
                readback = new Texture2D(cols, rows, TextureFormat.ARGB32, false, true);
            readback.ReadPixels(new Rect(0, 0, cols, rows), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);

            Color32[] pixels = readback.GetPixels32();
            bool[] body = new bool[cols * rows];
            for (int i = 0; i < body.Length; i++)
                body[i] = pixels[i].a > 127;
            return body;
        }

        // Height over the body in cells: a half circle across a limb, a half ball across a round part
        static float[] Inflate(bool[] body, int cols, int rows)
        {
            float[] h = new float[cols * rows];
            const float over = 1.7f;    // each pass oversteps a little, which settles far sooner
            for (int pass = 0; pass < Passes; pass++)
            {
                for (int y = 0; y < rows; y++)
                {
                    for (int x = 0; x < cols; x++)
                    {
                        int i = y * cols + x;
                        if (!body[i])
                            continue;
                        float left = x > 0 ? h[i - 1] : 0, right = x < cols - 1 ? h[i + 1] : 0;
                        float down = y > 0 ? h[i - cols] : 0, up = y < rows - 1 ? h[i + cols] : 0;
                        // Reason: the bend is shared between across and along, so the constant is 2 for a long
                        // limb; a little more keeps short round parts (head, hands) from coming out too shallow
                        float want = (left + right + down + up + 3f) * 0.25f;
                        h[i] += (want - h[i]) * over;
                    }
                }
            }
            for (int i = 0; i < h.Length; i++)
                h[i] = h[i] > 0 ? Mathf.Sqrt(h[i]) : 0;
            return h;
        }

        static Mesh Build(bool[] body, float[] height, int cols, int rows, Rect uv, Vector2 size)
        {
            int vw = cols + 1, vh = rows + 1;
            float cellX = size.x / cols, cellY = size.y / rows;

            // Height at the corners of the cells (metres): the mean of the cells that meet there
            float[] z = new float[vw * vh];
            for (int y = 0; y < vh; y++)
            {
                for (int x = 0; x < vw; x++)
                {
                    float sum = 0;
                    for (int dy = -1; dy <= 0; dy++)
                        for (int dx = -1; dx <= 0; dx++)
                        {
                            int cx = x + dx, cy = y + dy;
                            if (cx >= 0 && cy >= 0 && cx < cols && cy < rows)
                                sum += height[cy * cols + cx];
                        }
                    // Reason: a trunk is wider than it is deep; the height levels off toward MaxDepth smoothly,
                    // because a hard cut would leave a flat plate with a sharp rim
                    float metres = sum * 0.25f * cellY * depth;
                    z[y * vw + x] = MaxDepth * (1f - Mathf.Exp(-metres / MaxDepth));
                }
            }

            // Only the cells on or beside the body are drawn
            int[] index = new int[vw * vh];
            for (int i = 0; i < index.Length; i++)
                index[i] = -1;
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            // Reason: the flat card is lit as if it leaned back toward the sky; the body keeps part of that, or
            // people would turn dark at noon, when little light reaches an upright surface
            Vector3 flat = new Vector3(0, 1f / size.y, 1f).normalized;

            for (int cy = 0; cy < rows; cy++)
            {
                for (int cx = 0; cx < cols; cx++)
                {
                    if (!Near(body, cols, rows, cx, cy))
                        continue;
                    int[] corner = new int[4];
                    for (int k = 0; k < 4; k++)
                    {
                        int x = cx + (k & 1), y = cy + (k >> 1);
                        int at = y * vw + x;
                        if (index[at] < 0)
                        {
                            index[at] = vertices.Count;
                            float u = (float)x / cols, v = (float)y / rows;
                            // The picture's left edge is at +x, as on the flat card
                            vertices.Add(new Vector3(0.5f - u, v - 0.5f, z[at]));
                            uvs.Add(new Vector2(uv.x + u * uv.width, uv.y + v * uv.height));

                            float zl = z[y * vw + Mathf.Max(x - 1, 0)], zr = z[y * vw + Mathf.Min(x + 1, cols)];
                            float zd = z[Mathf.Max(y - 1, 0) * vw + x], zu = z[Mathf.Min(y + 1, rows) * vw + x];
                            // Slope in metres; x runs against u
                            Vector3 shaped = new Vector3((zr - zl) / (2f * cellX), -(zu - zd) / (2f * cellY), 1f).normalized;
                            Vector3 world = Vector3.Lerp(flat, shaped, light).normalized;
                            // Reason: the card is stretched to the body's size, and the game turns normals by the
                            // inverse of that stretch - so they are stored pre-stretched
                            normals.Add(new Vector3(world.x * size.x, world.y * size.y, world.z).normalized);
                        }
                        corner[k] = index[at];
                    }
                    // corner 0 = right-bottom as seen (larger x), 1 = left-bottom, 2 = right-top, 3 = left-top
                    triangles.Add(corner[2]); triangles.Add(corner[3]); triangles.Add(corner[0]);
                    triangles.Add(corner[1]); triangles.Add(corner[0]); triangles.Add(corner[3]);
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "ReliefSprite";
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Test help ("-reliefdump"): the outline and the height of each body built, as a picture in UiShots
        static void Dump(Texture texture, int part, bool[] body, float[] height, int cols, int rows, Mesh mesh)
        {
            Texture2D picture = new Texture2D(cols, rows, TextureFormat.RGB24, false);
            Color32[] pixels = new Color32[cols * rows];
            int cells = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte h = (byte)Mathf.Clamp(height[i] * 40f, 0, 255);
                pixels[i] = body[i] ? new Color32(h, h, 255, 255) : new Color32(0, 0, 0, 255);
                if (body[i])
                    cells++;
            }
            picture.SetPixels32(pixels);
            string folder = System.IO.Path.Combine(Application.persistentDataPath, "UiShots");
            string name = string.Format("relief-{0}-{1}-{2}x{3}.png", Mathf.Abs(texture.GetInstanceID()), part, texture.width, texture.height);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name), picture.EncodeToPNG());
            Object.Destroy(picture);
            Debug.Log(string.Format("ReliefSprite: {0} - {1}x{2} cells, {3} of them body, {4} vertices, bounds {5}", name, cols, rows, cells, mesh.vertexCount, mesh.bounds));
        }

        // True when this cell or one beside it holds body (the outline of the picture is finer than a cell)
        static bool Near(bool[] body, int cols, int rows, int cx, int cy)
        {
            for (int y = Mathf.Max(cy - 1, 0); y <= Mathf.Min(cy + 1, rows - 1); y++)
                for (int x = Mathf.Max(cx - 1, 0); x <= Mathf.Min(cx + 1, cols - 1); x++)
                    if (body[y * cols + x])
                        return true;
            return false;
        }
    }
}
