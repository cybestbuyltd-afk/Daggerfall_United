// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Crisp world-space text for the VR HUD, built directly from a dynamic font's glyphs
//                  (exact size in metres, drop shadow, drawn on top of the world).
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRHudText
    {
        public enum Align { Left, Center, Right }

        const int fontSize = 64;                    // Atlas resolution of each glyph, in font pixels
        const float capCentre = 0.36f;              // Fraction of the em height where capitals are vertically centred
        static readonly Color shadowColor = new Color(0, 0, 0, 0.85f);

        static Font font;
        static Material material;
        static readonly List<VRHudText> instances = new List<VRHudText>();

        readonly Mesh mesh;
        readonly float height;
        readonly Align align;
        readonly GameObject gameObject;
        string text;
        Color color;
        bool dirty = true;

        public Transform Transform { get { return gameObject.transform; } }

        /// <param name="height">Em height in metres (capitals are about 70% of this).</param>
        public VRHudText(string name, Transform parent, float height, Align align, int queueOffset)
        {
            EnsureFont();
            this.height = height;
            this.align = align;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            gameObject = new GameObject(name);
            gameObject.transform.SetParent(parent, false);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Material instance = new Material(material) { renderQueue = 4000 + queueOffset };
            renderer.sharedMaterial = instance;
            instances.Add(this);
        }

        public void Destroy()
        {
            instances.Remove(this);
            Object.Destroy(mesh);
        }

        public void SetActive(bool active)
        {
            if (gameObject.activeSelf != active)
                gameObject.SetActive(active);
        }

        /// <summary>Depth test (UnityEngine.Rendering.CompareFunction): Always on top, or LessEqual when worn on the arm.</summary>
        public void SetZTest(float compareFunction)
        {
            gameObject.GetComponent<MeshRenderer>().sharedMaterial.SetFloat("_ZTest", compareFunction);
        }

        public void Set(string newText, Color newColor)
        {
            if (newText == text && newColor == color && !dirty)
                return;
            text = newText;
            color = newColor;
            Rebuild();
        }

        void Rebuild()
        {
            dirty = false;
            mesh.Clear();
            if (string.IsNullOrEmpty(text) || !font)
                return;

            font.RequestCharactersInTexture(text, fontSize);
            gameObject.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = font.material.mainTexture;

            float scale = height / fontSize;
            float width = 0;
            CharacterInfo info;
            foreach (char c in text)
            {
                if (font.GetCharacterInfo(c, out info, fontSize))
                    width += info.advance;
            }
            float startX = align == Align.Left ? 0 : align == Align.Center ? -width * 0.5f : -width;
            float baseY = -fontSize * capCentre;

            List<Vector3> vertices = new List<Vector3>(text.Length * 8);
            List<Vector2> uvs = new List<Vector2>(text.Length * 8);
            List<Color> colors = new List<Color>(text.Length * 8);
            List<int> triangles = new List<int>(text.Length * 12);
            // Reason: the shadow is emitted first so later triangles (the text) blend over it
            Vector2 shadowOffset = new Vector2(fontSize * 0.05f, -fontSize * 0.05f);
            Color shadow = new Color(shadowColor.r, shadowColor.g, shadowColor.b, shadowColor.a * color.a);
            AddGlyphs(startX + shadowOffset.x, baseY + shadowOffset.y, scale, shadow, vertices, uvs, colors, triangles);
            AddGlyphs(startX, baseY, scale, color, vertices, uvs, colors, triangles);

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        void AddGlyphs(float x, float y, float scale, Color tint, List<Vector3> vertices, List<Vector2> uvs, List<Color> colors, List<int> triangles)
        {
            CharacterInfo info;
            foreach (char c in text)
            {
                if (!font.GetCharacterInfo(c, out info, fontSize))
                    continue;
                int start = vertices.Count;
                vertices.Add(new Vector3((x + info.minX) * scale, (y + info.minY) * scale, 0));
                vertices.Add(new Vector3((x + info.minX) * scale, (y + info.maxY) * scale, 0));
                vertices.Add(new Vector3((x + info.maxX) * scale, (y + info.maxY) * scale, 0));
                vertices.Add(new Vector3((x + info.maxX) * scale, (y + info.minY) * scale, 0));
                uvs.Add(info.uvBottomLeft);
                uvs.Add(info.uvTopLeft);
                uvs.Add(info.uvTopRight);
                uvs.Add(info.uvBottomRight);
                for (int i = 0; i < 4; i++)
                    colors.Add(tint);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
                x += info.advance;
            }
        }

        static void EnsureFont()
        {
            if (material)
                return;
            // Daggerfall Unity's own TES-style font; Arial if it is missing
            font = Resources.Load<Font>("Fonts/TESFonts/Kingthings Petrock");
            if (!font)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            Shader shader = Shader.Find("DaggerfallVR/OverlayText");
            if (!shader)
                shader = Shader.Find("GUI/Text Shader");
            material = new Material(shader);
            Font.textureRebuilt += OnFontTextureRebuilt;
        }

        static void OnFontTextureRebuilt(Font rebuilt)
        {
            // Reason: a rebuilt atlas moves every glyph, so all labels need new UVs; they rebuild on their next Set
            // (not here, where requesting characters could trigger another rebuild)
            if (rebuilt != font)
                return;
            foreach (VRHudText label in instances)
                label.dirty = true;
        }
    }
}
