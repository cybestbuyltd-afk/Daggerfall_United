// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Pointer for the small in-game panels (the bag and the wrist menu): a beam from the weapon hand to
//                  where it points on the panel with a dot there, or a ring under the fingertip when touching.
//                  Gold over something that can be pressed, pale otherwise. While a panel shows it, the world
//                  laser (VRLaserPointer) hides so the two beams don't overlap.
//

using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRPanelPointer
    {
        const float beamWidth = 0.003f;
        const float laserDotSize = 0.012f;
        const float touchRingSize = 0.018f;
        const float aboveSurface = 0.002f;
        static readonly Color targetColor = new Color(1f, 0.85f, 0.35f, 0.95f);
        static readonly Color idleColor = new Color(1f, 1f, 1f, 0.55f);

        static int claimedFrame = -10;
        static Texture2D dotTexture;
        static Texture2D ringTexture;

        readonly LineRenderer beam;
        readonly Material beamMaterial;
        readonly Transform dot;
        readonly Material dotMaterial;

        /// <summary>True while a panel shows its pointer (this frame or the last, whatever the update order).</summary>
        public static bool Claimed { get { return Time.frameCount - claimedFrame <= 1; } }

        /// <summary>
        /// Panels drawn with LessEqual instead of always-on-top, so the hand in front of a panel hides it
        /// rather than vanishing behind it.
        /// </summary>
        public static void DepthTest(Transform root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                // Reason: every panel quad and label owns its material instance, so this changes only this panel
                if (renderer.sharedMaterial && renderer.sharedMaterial.HasProperty("_ZTest"))
                    renderer.sharedMaterial.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            }
        }

        public VRPanelPointer(Transform parent, string name)
        {
            if (!dotTexture)
                dotTexture = VRMaterials.CreateRadialTexture(32, 0.45f, 1f, true);
            if (!ringTexture)
                ringTexture = CreateRingTexture(48);

            GameObject beamObject = new GameObject(name + " Beam");
            beamObject.transform.SetParent(parent, false);
            beamMaterial = VRMaterials.CreateOverlay(Color.white, null, 20);
            beam = beamObject.AddComponent<LineRenderer>();
            beam.sharedMaterial = beamMaterial;
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = beamWidth;
            beam.endWidth = beamWidth * 0.6f;
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.enabled = false;

            // The dot stays always-on-top so it shows even under the fingertip pressing it
            dotMaterial = VRMaterials.CreateOverlay(Color.white, dotTexture, 21);
            dot = VRMaterials.CreateQuad(name + " Dot", parent, dotMaterial).transform;
            dot.gameObject.SetActive(false);
        }

        /// <summary>Beam from the hand to a point on the panel, with a dot there.</summary>
        public void ShowLaser(Vector3 from, Vector3 hit, Transform panel, bool onTarget)
        {
            Color color = onTarget ? targetColor : idleColor;
            beam.enabled = true;
            beam.SetPosition(0, from);
            beam.SetPosition(1, hit);
            beamMaterial.color = new Color(color.r, color.g, color.b, color.a * 0.7f);
            ShowDot(hit, panel, laserDotSize, dotTexture, color);
        }

        /// <summary>Ring on the panel under the fingertip, no beam.</summary>
        public void ShowTouch(Vector3 point, Transform panel, bool onTarget)
        {
            beam.enabled = false;
            ShowDot(point, panel, touchRingSize, ringTexture, onTarget ? targetColor : idleColor);
        }

        public void Hide()
        {
            beam.enabled = false;
            if (dot.gameObject.activeSelf)
                dot.gameObject.SetActive(false);
        }

        void ShowDot(Vector3 point, Transform panel, float size, Texture texture, Color color)
        {
            claimedFrame = Time.frameCount;
            if (!dot.gameObject.activeSelf)
                dot.gameObject.SetActive(true);
            // Reason: panel quads face -Z (towards the viewer), so the dot sits just on the viewer's side
            dot.SetPositionAndRotation(point - panel.forward * aboveSurface, panel.rotation);
            dot.localScale = Vector3.one * size;
            dotMaterial.mainTexture = texture;
            dotMaterial.color = color;
        }

        static Texture2D CreateRingTexture(int size)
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
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.16f);
                    float centre = Mathf.Clamp01(1f - r / 0.22f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Max(ring, centre));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
