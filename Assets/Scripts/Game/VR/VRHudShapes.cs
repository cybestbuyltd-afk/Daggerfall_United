// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Quads and generated textures shared by the VR HUD bars and compass.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    /// <summary>One flat HUD element whose colour fades with its group.</summary>
    public class VRHudQuad
    {
        public readonly Transform Transform;
        public readonly Material Material;
        public Color Color;

        public VRHudQuad(string name, Transform parent, Color color, Texture texture, int queueOffset)
        {
            Material = VRMaterials.CreateOverlay(color, texture, queueOffset);
            Transform = VRMaterials.CreateQuad(name, parent, Material).transform;
            Color = color;
        }

        public void Place(Vector2 centre, Vector2 size)
        {
            Transform.localPosition = new Vector3(centre.x, centre.y, 0);
            Transform.localScale = new Vector3(size.x, size.y, 1);
        }

        public void SetActive(bool active)
        {
            if (Transform.gameObject.activeSelf != active)
                Transform.gameObject.SetActive(active);
        }

        public void Apply(float alpha)
        {
            Material.color = new Color(Color.r, Color.g, Color.b, Color.a * alpha);
        }
    }

    /// <summary>
    /// Bronze-rimmed leather plate that forearm-mounted HUD elements are set into. Depth-tested like armour, and
    /// solid: it doesn't fade with the HUD.
    /// </summary>
    public class VRHudPlate
    {
        static readonly Color plateColor = new Color(0.16f, 0.11f, 0.06f, 1f);
        static readonly Color rimColor = new Color(0.55f, 0.42f, 0.2f, 1f);
        const float rimWidth = 0.012f;

        readonly VRHudQuad rim;
        readonly VRHudQuad plate;

        public VRHudPlate(string name, Transform parent, Vector2 centre, Vector2 size)
        {
            rim = new VRHudQuad(name + " Rim", parent, rimColor, null, 8);
            rim.Place(centre, size + Vector2.one * rimWidth * 2f);
            plate = new VRHudQuad(name, parent, plateColor, null, 9);
            plate.Place(centre, size);
            foreach (VRHudQuad quad in new[] { rim, plate })
            {
                quad.Material.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                quad.Apply(1f);
            }
            SetActive(false);
        }

        public void SetActive(bool active)
        {
            rim.SetActive(active);
            plate.SetActive(active);
        }
    }

    public static class VRHudShapes
    {
        public static readonly Color Bronze = new Color(0.62f, 0.48f, 0.24f, 0.95f);
        public static readonly Color DarkBack = new Color(0.04f, 0.03f, 0.02f, 0.8f);
        public static readonly Color Parchment = new Color(0.95f, 0.88f, 0.7f, 1f);

        static Texture2D barGradient;
        static Texture2D edgeFade;

        /// <summary>Vertical shading for bar fills: a bright top edge over a darker base, like a glass tube.</summary>
        public static Texture2D BarGradient
        {
            get
            {
                if (!barGradient)
                {
                    barGradient = Create(1, 32, (x, y) =>
                    {
                        float t = y / 31f;
                        float shade = Mathf.Lerp(0.55f, 1f, t) + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.7f, 0.85f, t)) * 0.35f;
                        return new Color(shade, shade, shade, 1);
                    });
                }
                return barGradient;
            }
        }

        /// <summary>Horizontal fade to transparent at both ends, for the compass strip.</summary>
        public static Texture2D EdgeFade
        {
            get
            {
                if (!edgeFade)
                {
                    edgeFade = Create(64, 1, (x, y) =>
                    {
                        float t = Mathf.Abs(x / 63f * 2f - 1f);
                        return new Color(1, 1, 1, 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1f, t)));
                    });
                }
                return edgeFade;
            }
        }

        static Texture2D Create(int width, int height, System.Func<int, int, Color> pixel)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    texture.SetPixel(x, y, pixel(x, y));
            }
            texture.Apply();
            return texture;
        }
    }
}
