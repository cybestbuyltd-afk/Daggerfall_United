// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Monitor upscaler chosen on the start screen's video page.
//                  Sharpen cleans edges at the full resolution. FSR renders the world smaller and rebuilds it.
//                  Reason: NVIDIA DLSS 4.5 needs DirectX 12 and a newer Unity. This game is Unity 2019.4 on
//                  DirectX 11, so FidelityFX-style upscaling is what can actually run here, on any graphics card.

using DaggerfallWorkshop.Game.VR;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>Applies the saved upscaler to the main camera. Does nothing while a headset is drawing the view.</summary>
    public class GraphicsUpscale : MonoBehaviour
    {
        const string shaderResource = "GraphicsUpscale";

        Camera cam;
        RenderTexture rt;
        CommandBuffer sharpen;
        Material material;
        int mode = -1;

        /// <summary>Reads the saved choice and puts it on the main camera, once the game is running.</summary>
        public static void Apply()
        {
            if (!GameManager.HasInstance || GameManager.Instance.MainCamera == null)
                return;
            Camera camera = GameManager.Instance.MainCamera;
            GraphicsUpscale up = camera.GetComponent<GraphicsUpscale>();
            if (up == null)
                up = camera.gameObject.AddComponent<GraphicsUpscale>();
            up.SetMode(DaggerfallUnity.Settings.Upscaler);
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
        }

        void OnDestroy()
        {
            Clear();
            if (material != null)
                Destroy(material);
        }

        /// <summary>0 leaves the picture alone. 1 sharpens. 2-4 render smaller and rebuild (quality, balanced, performance).</summary>
        public void SetMode(int next)
        {
            if (VRSession.IsActive || XRSettings.enabled)
                next = 0;
            if (next == mode)
                return;
            Clear();
            mode = next;
            if (mode <= 0)
                return;
            Shader shader = Resources.Load<Shader>(shaderResource);
            if (shader == null)
            {
                Debug.LogWarning("Graphics upscaler: shader missing, picture left unchanged.");
                mode = 0;
                return;
            }
            if (material == null)
                material = new Material(shader);
            material.SetFloat("_Sharpness", mode == 1 ? 0.65f : 0.4f);
            material.SetFloat("_Scaled", mode == 1 ? 0f : 1f);
            if (mode == 1)
                AddSharpen();
        }

        void Clear()
        {
            if (sharpen != null && cam != null)
            {
                cam.RemoveCommandBuffer(CameraEvent.AfterImageEffects, sharpen);
                sharpen.Release();
                sharpen = null;
            }
            if (cam != null && rt != null && cam.targetTexture == rt)
                cam.targetTexture = null;
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
                rt = null;
            }
        }

        void AddSharpen()
        {
            sharpen = new CommandBuffer();
            sharpen.name = "GraphicsUpscale";
            int id = Shader.PropertyToID("_DfUpscaleTemp");
            sharpen.GetTemporaryRT(id, -1, -1, 0, FilterMode.Bilinear);
            sharpen.Blit(BuiltinRenderTextureType.CameraTarget, id, material);
            sharpen.Blit(id, BuiltinRenderTextureType.CameraTarget);
            sharpen.ReleaseTemporaryRT(id);
            cam.AddCommandBuffer(CameraEvent.AfterImageEffects, sharpen);
        }

        static float ScaleOf(int chosen)
        {
            if (chosen == 2)
                return 0.77f;
            if (chosen == 3)
                return 0.67f;
            return 0.5f;
        }

        void LateUpdate()
        {
            if (mode < 2 || cam == null)
                return;
            int width = Mathf.Max(16, Mathf.RoundToInt(cam.pixelWidth * ScaleOf(mode)));
            int height = Mathf.Max(16, Mathf.RoundToInt(cam.pixelHeight * ScaleOf(mode)));
            if (rt == null || rt.width != width || rt.height != height)
            {
                if (cam.targetTexture == rt)
                    cam.targetTexture = null;
                if (rt != null)
                {
                    rt.Release();
                    Destroy(rt);
                }
                rt = new RenderTexture(width, height, 24, RenderTextureFormat.Default);
                rt.name = "GraphicsUpscale";
                rt.filterMode = FilterMode.Bilinear;
            }
            cam.targetTexture = rt;
        }

        void OnPostRender()
        {
            if (mode < 2 || rt == null || material == null)
                return;
            cam.targetTexture = null;
            Graphics.Blit(rt, null, material);
        }
    }
}
