// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Look of the VR inventory bag: a leather satchel modelled with VRMeshBuilder (rounded body,
//                  front flap with stitching, brass buckle, D-rings and a shoulder strap held at the top),
//                  and painted leather textures for the panel above it (background, item slots, buttons).
//                  Bag space: origin where the hand holds the strap, +Y up, -Z faces the player.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRBagLook
    {
        public const int LeatherSubmesh = 0;
        public const int MetalSubmesh = 1;
        public const int ThreadSubmesh = 2;

        const float bodyHalfWidth = 0.13f;
        const float bodyHalfHeight = 0.095f;
        const float bodyCentreY = -0.19f;
        const float bottomHalfDepth = 0.05f;
        const float topHalfDepth = 0.028f;
        const int sectionPoints = 28;

        static readonly Color leatherColor = new Color(0.5f, 0.32f, 0.18f);
        static readonly Color brassColor = new Color(0.78f, 0.6f, 0.3f);
        static readonly Color threadColor = new Color(0.85f, 0.75f, 0.55f);
        static readonly Color flapTint = new Color(0.78f, 0.76f, 0.74f);
        static readonly Color strapTint = new Color(0.68f, 0.66f, 0.64f);

        static Texture2D panelTexture;
        static Texture2D slotTexture;
        static Texture2D buttonTexture;

        public static Mesh BuildMesh()
        {
            VRMeshBuilder b = new VRMeshBuilder();
            AddBody(b);
            AddFlap(b);
            AddBuckle(b);
            AddStrap(b);
            return b.ToMesh("Bag", false);
        }

        /// <summary>Leather, brass and thread, in submesh order.</summary>
        public static Material[] CreateMaterials()
        {
            Material leather = VRMaterials.CreateWeapon(leatherColor, 0f, 0.3f);
            leather.SetFloat("_Pattern", 2f);
            leather.SetFloat("_PatternScale", 60f);
            return new[]
            {
                leather,
                VRMaterials.CreateWeapon(brassColor, 1f, 0.6f),
                VRMaterials.CreateWeapon(threadColor, 0f, 0.1f),
            };
        }

        #region Model

        // Reason: the satchel narrows towards its opening, so the depth depends on the height within the body
        static float HalfDepth(float y)
        {
            return Mathf.Lerp(bottomHalfDepth, topHalfDepth, (y + bodyHalfHeight) / (2f * bodyHalfHeight));
        }

        /// <summary>Rounded-rectangle cross-section (superellipse) of the body; x is depth, y is height.</summary>
        static Vector2[] Section(float scale)
        {
            Vector2[] points = new Vector2[sectionPoints];
            for (int i = 0; i < sectionPoints; i++)
            {
                float a = i * Mathf.PI * 2f / sectionPoints;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.5f) * bodyHalfHeight;
                float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.5f) * HalfDepth(y);
                points[i] = new Vector2(x, y) * scale;
            }
            return points;
        }

        static void AddBody(VRMeshBuilder b)
        {
            // Reason: Sweep runs along builder +Z; turn it so it runs across the bag's width (bag +X)
            b.Transform = Matrix4x4.TRS(new Vector3(0f, bodyCentreY, 0f), Quaternion.LookRotation(Vector3.right, Vector3.up), Vector3.one);
            b.Tint = Color.white;
            float w = bodyHalfWidth;
            b.Sweep(new[] { Section(0.84f), Section(1f), Section(1f), Section(0.84f) },
                new[] { -w, -w + 0.012f, w - 0.012f, w - 0.002f }, new Vector3(0f, 0f, w), LeatherSubmesh);
            b.Transform = Matrix4x4.identity;
        }

        static void AddFlap(VRMeshBuilder b)
        {
            const float top = 0.075f, bottom = -0.03f;
            float topZ = -HalfDepth(top) * 0.88f, bottomZ = -HalfDepth(bottom);
            float height = top - bottom;
            Quaternion tilt = Quaternion.Euler(Mathf.Atan2(topZ - bottomZ, height) * Mathf.Rad2Deg, 0f, 0f);
            Vector3 centre = new Vector3(0f, bodyCentreY + (top + bottom) * 0.5f, (topZ + bottomZ) * 0.5f - 0.004f);
            const float width = 0.236f, thickness = 0.007f;

            b.Tint = flapTint;
            b.Box(centre, new Vector3(width, height, thickness), LeatherSubmesh, tilt);
            // Part folded over the top of the bag
            b.Box(new Vector3(0f, bodyCentreY + bodyHalfHeight + 0.002f, -0.004f), new Vector3(width, 0.006f, 0.05f), LeatherSubmesh);
            // Rolled lower edge
            Vector3 edge = centre + tilt * new Vector3(0f, -height * 0.5f, 0f);
            b.Capsule(edge + Vector3.left * (width * 0.5f - 0.005f), edge + Vector3.right * (width * 0.5f - 0.005f), 0.0045f, 8, LeatherSubmesh);

            // Stitching just inside the flap's lower and side edges
            b.Tint = Color.white;
            Vector3 front = tilt * new Vector3(0f, 0f, -thickness * 0.5f - 0.0006f);
            for (float x = -width * 0.5f + 0.012f; x <= width * 0.5f - 0.011f; x += 0.012f)
                b.Box(centre + front + tilt * new Vector3(x, -height * 0.5f + 0.009f, 0f), new Vector3(0.007f, 0.0018f, 0.0015f), ThreadSubmesh, tilt);
            for (float y = -height * 0.5f + 0.02f; y <= height * 0.5f - 0.008f; y += 0.012f)
            {
                for (int side = -1; side <= 1; side += 2)
                    b.Box(centre + front + tilt * new Vector3(side * (width * 0.5f - 0.009f), y, 0f), new Vector3(0.0018f, 0.007f, 0.0015f), ThreadSubmesh, tilt);
            }
        }

        static void AddBuckle(VRMeshBuilder b)
        {
            // Tongue strap down the front of the body, buckled to the flap
            float tongueTop = bodyCentreY - 0.02f, tongueBottom = bodyCentreY - 0.075f;
            float z = -HalfDepth(-0.05f) - 0.003f;
            b.Tint = strapTint;
            b.Box(new Vector3(0f, (tongueTop + tongueBottom) * 0.5f, z), new Vector3(0.022f, tongueTop - tongueBottom, 0.005f), LeatherSubmesh);

            // Rectangular brass frame with a prong
            b.Tint = Color.white;
            Vector3 c = new Vector3(0f, bodyCentreY - 0.04f, z - 0.004f);
            const float hw = 0.016f, hh = 0.012f, r = 0.0028f;
            b.Cylinder(c + new Vector3(-hw, -hh, 0f), c + new Vector3(hw, -hh, 0f), r, 6, MetalSubmesh);
            b.Cylinder(c + new Vector3(-hw, hh, 0f), c + new Vector3(hw, hh, 0f), r, 6, MetalSubmesh);
            b.Cylinder(c + new Vector3(-hw, -hh, 0f), c + new Vector3(-hw, hh, 0f), r, 6, MetalSubmesh);
            b.Cylinder(c + new Vector3(hw, -hh, 0f), c + new Vector3(hw, hh, 0f), r, 6, MetalSubmesh);
            b.Cylinder(c + new Vector3(0f, -hh, 0f), c + new Vector3(0f, hh * 0.6f, -0.002f), 0.0016f, 5, MetalSubmesh);
        }

        static void AddStrap(VRMeshBuilder b)
        {
            float ringY = bodyCentreY + bodyHalfHeight - 0.006f;
            float ringX = bodyHalfWidth - 0.008f;
            b.Tint = Color.white;
            for (int side = -1; side <= 1; side += 2)
                b.Torus(new Vector3(side * ringX, ringY + 0.008f, 0f), Vector3.forward, 0.011f, 0.0024f, 12, 5, MetalSubmesh);

            // Arch from one D-ring up through the hand (origin) to the other
            b.Tint = strapTint;
            const int segments = 12;
            float lift = -(ringY + 0.018f);
            Vector3 previous = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 point = new Vector3(Mathf.Lerp(-ringX, ringX, t), ringY + 0.018f + lift * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.6f), 0f);
                if (i > 0)
                {
                    Vector3 dir = point - previous;
                    b.Box((point + previous) * 0.5f, new Vector3(dir.magnitude + 0.003f, 0.004f, 0.022f), LeatherSubmesh,
                        Quaternion.FromToRotation(Vector3.right, dir));
                }
                previous = point;
            }
        }

        #endregion

        #region Panel textures

        /// <summary>Dark tooled leather with a stitched border, for the panel background.</summary>
        public static Texture2D PanelTexture()
        {
            if (panelTexture)
                return panelTexture;
            const int w = 280, h = 240, inset = 10;
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float grain = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.6f + Mathf.PerlinNoise(x * 0.35f + 31f, y * 0.35f + 17f) * 0.4f;
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    float shade = (0.75f + 0.35f * grain) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(edge / 18f));
                    Color c = new Color(0.27f * shade, 0.17f * shade, 0.1f * shade, 0.96f);
                    if (edge < 3)
                        c = new Color(0.12f, 0.07f, 0.04f, 1f);
                    else if (IsStitch(x, y, w, h, inset))
                        c = new Color(0.78f, 0.66f, 0.46f, 1f);
                    pixels[y * w + x] = c;
                }
            }
            panelTexture = MakeTexture(w, h, pixels);
            return panelTexture;
        }

        /// <summary>Sunken item slot: dark centre, lit lower and shadowed upper rim. Tint white normally.</summary>
        public static Texture2D SlotTexture()
        {
            if (!slotTexture)
                slotTexture = Bevel(64, 64, 5, new Color(0.1f, 0.075f, 0.05f, 0.95f), new Color(0.05f, 0.03f, 0.02f, 1f), new Color(0.5f, 0.37f, 0.22f, 1f));
            return slotTexture;
        }

        /// <summary>Raised button: light centre with a lit upper and shadowed lower rim, tinted by the button colour.</summary>
        public static Texture2D ButtonTexture()
        {
            if (!buttonTexture)
                buttonTexture = Bevel(96, 32, 3, new Color(0.82f, 0.82f, 0.82f, 1f), new Color(1f, 1f, 1f, 1f), new Color(0.45f, 0.45f, 0.45f, 1f));
            return buttonTexture;
        }

        // Reason: dashes 6 px long with 4 px gaps along a rectangle inset from the edge, like hand stitching
        static bool IsStitch(int x, int y, int w, int h, int inset)
        {
            bool onVertical = (x == inset || x == inset + 1 || x == w - 1 - inset || x == w - 2 - inset) && y >= inset && y < h - inset;
            bool onHorizontal = (y == inset || y == inset + 1 || y == h - 1 - inset || y == h - 2 - inset) && x >= inset && x < w - inset;
            if (onHorizontal)
                return (x - inset) % 10 < 6;
            if (onVertical)
                return (y - inset) % 10 < 6;
            return false;
        }

        static Texture2D Bevel(int w, int h, int rim, Color centre, Color upper, Color lower)
        {
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    Color c = centre;
                    if (edge < rim)
                    {
                        // Texture row 0 is the bottom; the upper rim is the top and left edges
                        bool upperRim = y >= h - rim || (x < rim && y > x);
                        c = upperRim ? upper : lower;
                    }
                    else
                    {
                        float grain = 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.4f, y * 0.4f);
                        c = new Color(c.r * grain, c.g * grain, c.b * grain, c.a);
                    }
                    pixels[y * w + x] = c;
                }
            }
            return MakeTexture(w, h, pixels);
        }

        static Texture2D MakeTexture(int w, int h, Color[] pixels)
        {
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        #endregion
    }
}
