// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Shared shaders, materials and primitive helpers for VR visuals.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRMaterials
    {
        const string overlayShaderName = "DaggerfallVR/Overlay";
        const string weaponShaderName = "DaggerfallVR/Weapon";
        const string glowShaderName = "DaggerfallVR/Glow";

        static Shader overlayShader;
        static Shader weaponShader;
        static Shader glowShader;
        static Texture2D glowTexture;

        /// <summary>Additive, depth-tested glow for magic effects; a soft round dot unless another texture is given.</summary>
        public static Material CreateGlow(Color color, Texture texture = null)
        {
            if (!glowShader)
                glowShader = FindShader(glowShaderName, "Sprites/Default");
            if (!glowTexture)
                glowTexture = CreateRadialTexture(64, 0f, 1f, true);

            Material material = new Material(glowShader);
            material.color = color;
            material.mainTexture = texture ? texture : glowTexture;
            return material;
        }

        public static Material CreateOverlay(Color color, Texture texture = null, int queueOffset = 0)
        {
            if (!overlayShader)
                overlayShader = FindShader(overlayShaderName, "Sprites/Default");

            Material material = new Material(overlayShader);
            material.color = color;
            if (texture)
                material.mainTexture = texture;
            material.renderQueue = 4000 + queueOffset;
            return material;
        }

        public static Material CreateWeapon(Color color, float metallic, float smoothness)
        {
            if (!weaponShader)
                weaponShader = FindShader(weaponShaderName, "Standard");

            Material material = new Material(weaponShader);
            material.color = color;
            // Property names match both DaggerfallVR/Weapon and the Standard fallback
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        /// <summary>
        /// Creates a unit quad (facing -Z, visible from +Z looking back) without a collider.
        /// </summary>
        public static GameObject CreateQuad(string name, Transform parent, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>
        /// Radial texture: transparent centre fading to opaque edges. Used for cursor dot (inverted) and vignette.
        /// </summary>
        public static Texture2D CreateRadialTexture(int size, float inner, float outer, bool opaqueCentre)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2((x - half) / half, (y - half) / half).magnitude;
                    float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(inner, outer, r));
                    if (opaqueCentre)
                        a = 1 - a;
                    pixels[y * size + x] = new Color(1, 1, 1, a);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        static Shader FindShader(string name, string fallback)
        {
            Shader shader = Shader.Find(name);
            if (!shader)
            {
                Debug.LogWarningFormat("DaggerfallVR: shader '{0}' missing, using '{1}'", name, fallback);
                shader = Shader.Find(fallback);
            }
            return shader;
        }
    }
}
