// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           A soft dark patch on the ground under a person drawn as a picture.

using UnityEngine;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Lays a soft, dark, round patch on the ground at the feet of a person who is drawn as a picture.
    /// Reason: a picture with nothing under it looks stuck onto the scene; the eye reads the dark under the
    /// feet as "this body stands on that ground". It does not depend on the sun, so it is there on dull days,
    /// at night and indoors, where the game casts no shadow of people at all.
    /// The patch is a child of the picture: it turns with it (wide across the shoulders as seen, shallow toward
    /// the viewer) and is switched off and on with it.
    /// </summary>
    public static class PersonGroundShadow
    {
        const float Across = 0.85f;     // metres, as seen from the viewer's side to side
        const float Deep = 0.45f;       // metres, toward and away from the viewer
        const float Lift = 0.03f;       // metres above the feet, so it does not flicker in the ground
        const float Dark = 0.55f;       // how dark the middle is (1 = black)

        static Mesh mesh;
        static Material material;

        /// <summary>Makes the patch for one person's picture.</summary>
        public static Transform Attach(Transform picture)
        {
            if (mesh == null)
                Make();
            GameObject go = new GameObject("GroundShadow");
            go.layer = picture.gameObject.layer;
            go.transform.SetParent(picture, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        /// <summary>
        /// Puts the patch at the feet. size is what the picture is stretched to (its localScale without the sign):
        /// the patch undoes that stretch, so it stays the same size on the ground whichever side is shown.
        /// </summary>
        public static void Place(Transform shadow, Vector2 size)
        {
            if (shadow == null || size.x <= 0 || size.y <= 0)
                return;
            // The picture is a unit square about its middle: its bottom edge, the feet, is at -0.5
            shadow.localPosition = new Vector3(0, -0.5f + Lift / size.y, 0);
            shadow.localRotation = Quaternion.Euler(90f, 0, 0);     // lying down, facing up
            shadow.localScale = new Vector3(Across / size.x, Deep, 1f);
        }

        static void Make()
        {
            mesh = new Mesh();
            mesh.name = "GroundShadow";
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0),
                new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0),
            };
            mesh.uv = new Vector2[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };    // seen from -z, which Place turns to face up
            mesh.normals = new Vector3[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };

            // Darkest in the middle, fading to nothing at the rim
            const int n = 64;
            Texture2D soft = new Texture2D(n, n, TextureFormat.ARGB32, true);
            soft.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float fade = Mathf.Clamp01(1f - (dx * dx + dy * dy));
                    pixels[y * n + x] = new Color32(0, 0, 0, (byte)(255f * Dark * fade * fade));
                }
            }
            soft.SetPixels32(pixels);
            soft.Apply(true, true);

            material = MaterialReader.CreateStandardMaterial(MaterialReader.CustomBlendMode.Fade);
            material.name = "GroundShadow";
            material.mainTexture = soft;
            material.color = Color.white;
            // Reason: a shadow has no shine; without these the patch glints against the sun
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            material.SetFloat("_GlossyReflections", 0f);
        }
    }
}
