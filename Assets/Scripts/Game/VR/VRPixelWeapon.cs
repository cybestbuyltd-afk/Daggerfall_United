// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Turns a weapon's Daggerfall inventory picture into a solid slab model, so the weapon in
//                  the hand is the game's own art (or DREAM's HD repaint of it) with thickness instead of an
//                  invented 3D shape. The picture's long axis becomes the blade (+Z), its grip sits on the hand
//                  (origin), the flat of the picture lies in the YZ plane and shows the picture through UVs.
//                  An asymmetric head (axe blade, hammer pick) is turned to +Y, the cutting side of a held weapon.
//

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.Game.VR
{
    public static partial class VRPixelWeapon
    {
        const byte opaqueAlpha = 128;
        const int maxCells = 128;               // Edge-wall grid cells along the picture's longer side
        const float guardSearch = 0.45f;        // Part of the length, from the grip end, searched for a crossguard
        const float guardWidthRatio = 1.6f;     // A crossguard is this much wider than the grip around it

        static readonly Dictionary<int, Mesh> cache = new Dictionary<int, Mesh>();
        static readonly HashSet<int> unreadable = new HashSet<int>();
        static readonly Dictionary<int, Texture2D> paintedPictures = new Dictionary<int, Texture2D>();

        /// <summary>
        /// The picture model of a held weapon, or null for families that keep their 3D model: bows (drawn string),
        /// flails (swinging head), shields, hands, and weapons without a picture.
        /// </summary>
        public static Mesh ForSpec(VRWeaponSpec spec, VRWeaponModels models)
        {
            if (!spec.ItemArt)
                return null;
            switch (spec.Model)
            {
                case VRWeaponMeshes.Model.Sword:
                case VRWeaponMeshes.Model.Dagger:
                case VRWeaponMeshes.Model.Staff:
                case VRWeaponMeshes.Model.Mace:
                case VRWeaponMeshes.Model.Warhammer:
                case VRWeaponMeshes.Model.Battleaxe:
                case VRWeaponMeshes.Model.Shield:
                    break;
                default:
                    return null;
            }
            // Reason: the 3D model's length and grip are tuned to the game's reach and two-handed grips; the picture keeps them
            Bounds bounds = models.GetMesh(spec, VRWeaponMeshes.BuildFlags.NoHand).bounds;
            if (spec.Model == VRWeaponMeshes.Model.Shield)
                return GetShield(spec.ItemArt, bounds);
            float length = bounds.size.z;
            if (length <= 0.01f)
                return null;
            bool blade = spec.Model == VRWeaponMeshes.Model.Sword || spec.Model == VRWeaponMeshes.Model.Dagger;
            return Get(spec.ItemArt, length, -bounds.min.z / length, blade);
        }

        /// <summary>
        /// Shows a weapon carried on the body (sheathed or in a holster) the same way as in the hand:
        /// its picture model with a white material, or the 3D model with the per-part materials.
        /// </summary>
        public static void ShowCarried(MeshFilter filter, Material[] materials, ref Material pictureMaterial, VRWeaponSpec spec)
        {
            VRWeaponModels models = VRWeaponModels.Instance;
            Mesh picture = VRSession.Config.PixelWeapons ? ForSpec(spec, models) : null;
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (picture)
            {
                if (!pictureMaterial)
                    pictureMaterial = VRWeaponLook.CreatePictureMaterial();
                filter.sharedMesh = picture;
                renderer.sharedMaterials = new[] { pictureMaterial };
            }
            else
            {
                filter.sharedMesh = models.GetMesh(spec, VRWeaponMeshes.BuildFlags.NoHand);
                renderer.sharedMaterials = materials;
            }
        }

        /// <summary>
        /// Solid model of a weapon picture, or null when the picture can't be read. length is the weapon's
        /// overall length in metres; gripRatio is how far along it the hand holds when no crossguard is found.
        /// </summary>
        public static Mesh Get(Texture picture, float length, float gripRatio, bool findGuard)
        {
            if (!picture || length <= 0.01f)
                return null;
            int key = (picture.GetInstanceID() * 397 + Mathf.RoundToInt(length * 1000f)) * 31 + (findGuard ? 1 : 0);
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh)
                return mesh;
            if (unreadable.Contains(key))
                return null;

            Color32[] pixels;
            int width, height;
            bool filled = false;
            if (ReadPixels(picture, out pixels, out width, out height))
                mesh = Build(pixels, width, height, length, gripRatio, findGuard, picture.name, out filled);
            if (mesh && filled && !paintedPictures.ContainsKey(picture.GetInstanceID()))
                paintedPictures[picture.GetInstanceID()] = MakePicture(pixels, width, height, picture);
            if (mesh)
                cache[key] = mesh;
            else
                unreadable.Add(key);
            return mesh;
        }

        /// <summary>A shield picture standing face-on where the 3D shield was: facing +X, its top toward +Z.</summary>
        public static Mesh GetShield(Texture picture, Bounds bounds)
        {
            int key = picture.GetInstanceID() * 397 + 1;
            Mesh mesh;
            if (cache.TryGetValue(key, out mesh) && mesh)
                return mesh;
            if (unreadable.Contains(key))
                return null;

            Color32[] pixels;
            int width, height;
            if (ReadPixels(picture, out pixels, out width, out height) && bounds.size.z > 0.05f)
            {
                float scale = bounds.size.z / height;
                // Seen from outside (+X) with +Z up, the picture's right-hand side is -Y
                Vector2 grip = new Vector2(width * 0.5f + bounds.center.y / scale, height * 0.5f - bounds.center.z / scale);
                mesh = Extrude(pixels, width, height, grip, Vector2.up, Vector2.left, scale, Mathf.Clamp(bounds.size.z * 0.012f, 0.004f, 0.01f), picture.name);
                if (mesh)
                {
                    Vector3[] vertices = mesh.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                        vertices[i].x += bounds.center.x;
                    mesh.vertices = vertices;
                    mesh.RecalculateBounds();
                }
            }
            if (mesh)
                cache[key] = mesh;
            else
                unreadable.Add(key);
            return mesh;
        }

        /// <summary>Reads a texture's pixels, bottom row first. Item textures are not CPU-readable, so this copies them on the GPU.</summary>
        public static bool ReadPixels(Texture source, out Color32[] pixels, out int width, out int height)
        {
            pixels = null;
            width = source ? source.width : 0;
            height = source ? source.height : 0;
            if (width <= 0 || height <= 0)
                return false;

            // Reason: an sRGB target keeps the stored values the same as the game's picture (gamma encoded)
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            pixels = copy.GetPixels32();
            if (Application.isPlaying)
                Object.Destroy(copy);
            else
                Object.DestroyImmediate(copy);
            return true;
        }

        /// <summary>Builds the model; filled tells whether pixels was changed by painting the handle in.</summary>
        public static Mesh Build(Color32[] pixels, int width, int height, float length, float gripRatio, bool findGuard, string name, out bool filled)
        {
            filled = false;
            List<Vector2> points = new List<Vector2>();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (pixels[y * width + x].a >= opaqueAlpha)
                        points.Add(new Vector2(x + 0.5f, y + 0.5f));
            if (points.Count < 8)
                return null;

            Vector2 mean = Vector2.zero;
            foreach (Vector2 p in points)
                mean += p;
            mean /= points.Count;
            float cxx = 0, cyy = 0, cxy = 0;
            foreach (Vector2 p in points)
            {
                Vector2 d = p - mean;
                cxx += d.x * d.x;
                cyy += d.y * d.y;
                cxy += d.x * d.y;
            }
            float angle = 0.5f * Mathf.Atan2(2f * cxy, cxx - cyy);
            Vector2 axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            float tMin, tMax;
            Extent(points, mean, axis, out tMin, out tMax);
            // Reason: Daggerfall draws weapons with the grip on the right (lying flat) or at the top (diagonal)
            Vector2 lowEnd = mean + axis * tMin, highEnd = mean + axis * tMax;
            bool gripAtHigh = Mathf.Abs(axis.y) > 0.45f ? highEnd.y > lowEnd.y : highEnd.x > lowEnd.x;
            Vector2 tip = gripAtHigh ? -axis : axis;
            // Reason: a blade already runs along the main axis; a slanted crossguard would tilt the pommel line
            if (!findGuard)
                tip = HandleAxis(points, mean, tip, gripRatio);
            Extent(points, mean, tip, out tMin, out tMax);
            float pictureLength = tMax - tMin + 1f;
            float scale = length / pictureLength;

            float gripT = tMin + gripRatio * pictureLength;
            float guardT;
            if (findGuard && FindGuard(points, mean, tip, tMin, pictureLength, out guardT))
                gripT = Mathf.Lerp(tMin, guardT, 0.55f);

            Vector2 side = new Vector2(-tip.y, tip.x);
            // Reason: paper-doll pictures leave the handle empty because the doll's hand covers it. The pommel
            // marks the handle's line; the empty stretch on that line is where the VR hand must close.
            float handleLine = SliceCentre(points, mean, tip, side, tMin, tMin + pictureLength * 0.04f);
            float band = Mathf.Max(2f, 0.012f / scale);
            float gapLow, gapHigh;
            bool gap = GripGap(points, mean, tip, side, handleLine, band, tMin, pictureLength, gripT, out gapLow, out gapHigh);
            // Reason: an empty handle (or a broken staff) looked unfinished; paint it from the weapon's own art
            filled = FillGaps(pixels, width, height, mean, tip, side, handleLine, band, tMin, pictureLength);
            Vector2 grip;
            if (gap)
            {
                gripT = (gapLow + gapHigh) * 0.5f;
                if (filled)
                {
                    // The painted-in handle may sit off the pommel's old line; the hand closes on the handle itself
                    points.Clear();
                    for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++)
                            if (pixels[y * width + x].a >= opaqueAlpha)
                                points.Add(new Vector2(x + 0.5f, y + 0.5f));
                    handleLine = CrossCentre(points, mean, tip, side, gripT);
                }
                grip = mean + tip * gripT + side * handleLine;
            }
            else
                grip = mean + tip * gripT + side * CrossCentre(points, mean, tip, side, gripT);
            if (HeadSide(points, grip, tip, side, tMin, tMax, mean) < 0f)
                side = -side;

            // Reason: thickness from the weapon's size, not the pixel size, so HD and original pictures look as solid
            float halfThickness = Mathf.Clamp(length * 0.007f, 0.003f, 0.009f);
            return Extrude(pixels, width, height, grip, tip, side, scale, halfThickness, name);
        }

        /// <summary>The picture a weapon's faces show: its copy with the handle painted in, when it had gaps.</summary>
        public static Texture PictureFor(Texture picture)
        {
            Texture2D painted;
            return picture && paintedPictures.TryGetValue(picture.GetInstanceID(), out painted) && painted ? painted : picture;
        }

        /// <summary>A texture of filled-in picture pixels, filtered like the item picture it replaces.</summary>
        public static Texture2D MakePicture(Color32[] pixels, int width, int height, Texture like)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "VR Weapon Picture " + (like ? like.name : string.Empty),
                wrapMode = TextureWrapMode.Clamp,
                filterMode = like ? like.filterMode : FilterMode.Bilinear,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static void Extent(List<Vector2> points, Vector2 mean, Vector2 dir, out float min, out float max)
        {
            min = float.MaxValue;
            max = float.MinValue;
            foreach (Vector2 p in points)
            {
                float t = Vector2.Dot(p - mean, dir);
                min = Mathf.Min(min, t);
                max = Mathf.Max(max, t);
            }
        }

        /// <summary>The widest slice near the grip end, when it clearly stands out (a sword or dagger crossguard).</summary>
        static bool FindGuard(List<Vector2> points, Vector2 mean, Vector2 tip, float tMin, float pictureLength, out float guardT)
        {
            int bins = Mathf.Max(3, Mathf.CeilToInt(pictureLength * guardSearch));
            int[] widths = new int[bins];
            foreach (Vector2 p in points)
            {
                int bin = Mathf.FloorToInt(Vector2.Dot(p - mean, tip) - tMin);
                if (bin >= 0 && bin < bins)
                    widths[bin]++;
            }
            int best = 0;
            for (int i = 1; i < bins; i++)
                if (widths[i] > widths[best])
                    best = i;
            int[] sorted = (int[])widths.Clone();
            System.Array.Sort(sorted);
            float median = Mathf.Max(1, sorted[bins / 2]);
            guardT = tMin + best + 0.5f;
            return best > 1 && widths[best] >= median * guardWidthRatio;
        }

        /// <summary>Middle of the picture across the axis at one point along it, so the hand closes around the handle.</summary>
        static float CrossCentre(List<Vector2> points, Vector2 mean, Vector2 tip, Vector2 side, float t)
        {
            float sum = 0;
            int count = 0;
            foreach (Vector2 p in points)
            {
                Vector2 d = p - mean;
                if (Mathf.Abs(Vector2.Dot(d, tip) - t) <= 1.5f)
                {
                    sum += Vector2.Dot(d, side);
                    count++;
                }
            }
            return count > 0 ? sum / count : 0f;
        }

        /// <summary>Which side of the handle the far end's mass lies on (positive toward side).</summary>
        static float HeadSide(List<Vector2> points, Vector2 grip, Vector2 tip, Vector2 side, float tMin, float tMax, Vector2 mean)
        {
            float headStart = Mathf.Lerp(tMin, tMax, 0.65f);
            float sum = 0;
            foreach (Vector2 p in points)
            {
                if (Vector2.Dot(p - mean, tip) >= headStart)
                    sum += Vector2.Dot(p - grip, side);
            }
            return sum;
        }

        /// <summary>
        /// A slab in the shape of the picture. Its two flat faces show the picture itself through UVs (the shader
        /// cuts out the see-through pixels), its edge walls follow a grid of at most maxCells cells per side.
        /// </summary>
        static Mesh Extrude(Color32[] pixels, int width, int height, Vector2 grip, Vector2 tip, Vector2 side, float scale, float half, string name)
        {
            // Reason: HD pictures (DREAM) have up to 16x the pixels; one block each made meshes of millions of vertices
            int cell = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(width, height) / (float)maxCells));
            int cw = (width + cell - 1) / cell, ch = (height + cell - 1) / cell;
            bool[] solid = new bool[cw * ch];
            Color[] edges = new Color[cw * ch];
            for (int cy = 0; cy < ch; cy++)
                for (int cx = 0; cx < cw; cx++)
                    solid[cy * cw + cx] = Coverage(pixels, width, height, cx * cell, cy * cell, cell, out edges[cy * cw + cx]);

            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Color> colors = new List<Color>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            Vector3 front = Vector3.right * half;
            Vector2 noPicture = new Vector2(-1f, -1f);

            for (int cy = 0; cy < ch; cy++)
            {
                for (int cx = 0; cx < cw; cx++)
                {
                    if (!solid[cy * cw + cx])
                        continue;
                    // One face quad per run of solid cells along the row
                    int run = cx;
                    while (run + 1 < cw && solid[cy * cw + run + 1])
                        run++;
                    float x0 = cx * cell, x1 = Mathf.Min((run + 1) * cell, width);
                    float y0 = cy * cell, y1 = Mathf.Min((cy + 1) * cell, height);
                    Vector3 p00 = Map(x0, y0, grip, tip, side, scale), p10 = Map(x1, y0, grip, tip, side, scale);
                    Vector3 p11 = Map(x1, y1, grip, tip, side, scale), p01 = Map(x0, y1, grip, tip, side, scale);
                    Vector2 u00 = new Vector2(x0 / width, y0 / height), u10 = new Vector2(x1 / width, y0 / height);
                    Vector2 u11 = new Vector2(x1 / width, y1 / height), u01 = new Vector2(x0 / width, y1 / height);
                    Quad(vertices, normals, colors, uvs, triangles, p00 + front, p10 + front, p11 + front, p01 + front, Vector3.right, Color.white, u00, u10, u11, u01);
                    Quad(vertices, normals, colors, uvs, triangles, p00 - front, p10 - front, p11 - front, p01 - front, Vector3.left, Color.white, u00, u10, u11, u01);
                    cx = run;
                }
            }

            // Edge walls only where the neighbouring cell is empty, so the inside of the solid has no faces
            for (int cy = 0; cy < ch; cy++)
            {
                for (int cx = 0; cx < cw; cx++)
                {
                    if (!solid[cy * cw + cx])
                        continue;
                    Color edge = edges[cy * cw + cx];
                    float x0 = cx * cell, x1 = Mathf.Min((cx + 1) * cell, width);
                    float y0 = cy * cell, y1 = Mathf.Min((cy + 1) * cell, height);
                    Vector3 p00 = Map(x0, y0, grip, tip, side, scale), p10 = Map(x1, y0, grip, tip, side, scale);
                    Vector3 p11 = Map(x1, y1, grip, tip, side, scale), p01 = Map(x0, y1, grip, tip, side, scale);
                    if (!Solid(solid, cw, ch, cx - 1, cy))
                        Quad(vertices, normals, colors, uvs, triangles, p00 - front, p01 - front, p01 + front, p00 + front, Direction(-1, 0, tip, side), edge, noPicture, noPicture, noPicture, noPicture);
                    if (!Solid(solid, cw, ch, cx + 1, cy))
                        Quad(vertices, normals, colors, uvs, triangles, p10 - front, p11 - front, p11 + front, p10 + front, Direction(1, 0, tip, side), edge, noPicture, noPicture, noPicture, noPicture);
                    if (!Solid(solid, cw, ch, cx, cy - 1))
                        Quad(vertices, normals, colors, uvs, triangles, p00 - front, p10 - front, p10 + front, p00 + front, Direction(0, -1, tip, side), edge, noPicture, noPicture, noPicture, noPicture);
                    if (!Solid(solid, cw, ch, cx, cy + 1))
                        Quad(vertices, normals, colors, uvs, triangles, p01 - front, p11 - front, p11 + front, p01 + front, Direction(0, 1, tip, side), edge, noPicture, noPicture, noPicture, noPicture);
                }
            }

            Mesh mesh = new Mesh { name = "VR Pixel Weapon " + name };
            if (vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Whether a grid cell is part of the solid (a third of its pixels opaque), and the darkened average
        /// colour of those pixels for its edge walls.
        /// </summary>
        static bool Coverage(Color32[] pixels, int width, int height, int x0, int y0, int cell, out Color edge)
        {
            int total = 0, opaque = 0;
            float r = 0, g = 0, b = 0;
            for (int y = y0; y < Mathf.Min(y0 + cell, height); y++)
            {
                for (int x = x0; x < Mathf.Min(x0 + cell, width); x++)
                {
                    total++;
                    Color32 c = pixels[y * width + x];
                    if (c.a < opaqueAlpha)
                        continue;
                    opaque++;
                    r += c.r; g += c.g; b += c.b;
                }
            }
            edge = Color.black;
            if (opaque == 0 || opaque * 3 < total)
                return false;
            // Reason: the project renders in linear space and vertex colours are not converted like textures are
            Color average = new Color(r / (opaque * 255f), g / (opaque * 255f), b / (opaque * 255f), 1f);
            edge = average.linear * 0.8f;
            edge.a = 1f;
            return true;
        }

        static bool Solid(bool[] solid, int cw, int ch, int x, int y)
        {
            return x >= 0 && y >= 0 && x < cw && y < ch && solid[y * cw + x];
        }

        /// <summary>Picture position (pixels) to hand space: along the blade is +Z, across it is +Y.</summary>
        static Vector3 Map(float x, float y, Vector2 grip, Vector2 tip, Vector2 side, float scale)
        {
            Vector2 d = new Vector2(x, y) - grip;
            return new Vector3(0f, Vector2.Dot(d, side) * scale, Vector2.Dot(d, tip) * scale);
        }

        static Vector3 Direction(float dx, float dy, Vector2 tip, Vector2 side)
        {
            Vector2 d = new Vector2(dx, dy);
            return new Vector3(0f, Vector2.Dot(d, side), Vector2.Dot(d, tip));
        }

        /// <summary>Adds a flat quad wound so it faces along normal.</summary>
        static void Quad(List<Vector3> v, List<Vector3> n, List<Color> c, List<Vector2> u, List<int> t, Vector3 a, Vector3 b, Vector3 d, Vector3 e,
            Vector3 normal, Color colour, Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue)
        {
            int index = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            u.Add(ua); u.Add(ub); u.Add(ud); u.Add(ue);
            for (int i = 0; i < 4; i++)
            {
                n.Add(normal);
                c.Add(colour);
            }
            bool forward = Vector3.Dot(Vector3.Cross(b - a, d - a), normal) >= 0f;
            if (forward)
            {
                t.Add(index); t.Add(index + 1); t.Add(index + 2);
                t.Add(index); t.Add(index + 2); t.Add(index + 3);
            }
            else
            {
                t.Add(index); t.Add(index + 2); t.Add(index + 1);
                t.Add(index); t.Add(index + 3); t.Add(index + 2);
            }
        }
    }
}
