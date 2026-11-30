// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Every 10 seconds of play, one line in Player.log with the frame rate against the headset's
//                  refresh rate, the graphics card's time per frame, frames the headset had to make up, the
//                  render resolution and where the player is. From that it can be told whether the graphics
//                  card (resolution, shadows, grass, reflections) or the processor (mods, scripts, draw calls)
//                  is what drops the frame rate.
//

using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRPerformanceLog : MonoBehaviour
    {
        const float interval = 10f;

        float windowStart = -1f;
        int frames;
        float gpuTotal;
        int gpuSamples;
        float worstFrame;
        int droppedAtStart = -1;

        void Update()
        {
            if (!XRSettings.enabled || VRUIPanel.IsMenuMode)
            {
                windowStart = -1f;
                return;
            }
            if (windowStart < 0f)
            {
                StartWindow();
                return;
            }

            frames++;
            worstFrame = Mathf.Max(worstFrame, Time.unscaledDeltaTime);
            float gpu;
            if (XRStats.TryGetGPUTimeLastFrame(out gpu) && gpu > 0f)
            {
                gpuTotal += gpu;
                gpuSamples++;
            }

            float elapsed = Time.unscaledTime - windowStart;
            if (elapsed < interval)
                return;

            float refresh = XRDevice.refreshRate;
            float fps = frames / elapsed;
            float budget = refresh > 1f ? 1000f / refresh : 0f;
            float gpuAverage = gpuSamples > 0 ? gpuTotal / gpuSamples : -1f;
            int dropped;
            string droppedText = XRStats.TryGetDroppedFrameCount(out dropped) && droppedAtStart >= 0
                ? (dropped - droppedAtStart).ToString() : "?";

            Debug.LogFormat("DaggerfallVR: performance {0:0} fps of {1:0} Hz (budget {2:0.0} ms), frame {3:0.0} ms (worst {4:0}), graphics card {5} ms, frames made up by the headset {6}, resolution {7:0.00} of {8:0.00}, {9} rendering, {10}: {11}",
                fps, refresh, budget, 1000f / Mathf.Max(fps, 1f), worstFrame * 1000f,
                gpuAverage >= 0f ? gpuAverage.ToString("0.0") : "?", droppedText,
                XRSettings.eyeTextureResolutionScale, VRPictureQuality.MaxScale,
                VRPictureQuality.DeferredCamera ? "deferred" : "forward", Place(), Verdict(fps, refresh, gpuAverage, budget));
            StartWindow();
        }

        void StartWindow()
        {
            windowStart = Time.unscaledTime;
            frames = 0;
            gpuTotal = 0f;
            gpuSamples = 0;
            worstFrame = 0f;
            int dropped;
            droppedAtStart = XRStats.TryGetDroppedFrameCount(out dropped) ? dropped : -1;
        }

        // Reason: a frame rate below refresh with the GPU well under budget means the GPU is waiting on the CPU
        static string Verdict(float fps, float refresh, float gpu, float budget)
        {
            if (refresh <= 1f || fps >= refresh * 0.95f)
                return "keeping up";
            if (gpu < 0f)
                return "too slow (graphics card time not reported)";
            return gpu > budget * 0.9f ? "too slow, graphics card is the limit" : "too slow, processor is the limit";
        }

        static string Place()
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerEnterExit && gm.PlayerEnterExit.IsPlayerInside)
                return gm.PlayerEnterExit.IsPlayerInsideDungeon ? "in a dungeon" : "inside a building";
            PlayerGPS gps = gm.PlayerGPS;
            return gps && gps.IsPlayerInLocationRect ? "outdoors in " + gps.CurrentLocation.Name : "outdoors in the wilderness";
        }
    }
}
