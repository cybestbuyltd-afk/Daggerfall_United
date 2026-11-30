// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Dynamic resolution: when the graphics card can't finish a frame in time for the headset
//                  (big cities, many lights), the eyes render smaller so the frame rate holds; when there's
//                  headroom again, sharpness returns up to the "Render resolution" setting. Missed frames in VR
//                  feel far worse than a slightly softer picture: the headset fills them in, which shows as
//                  doubled edges and wobbling lines when turning.
//                  This is the only place that sets the eye texture size (VRPictureQuality decides the maximum).
//

using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRDynamicResolution : MonoBehaviour
    {
        const float lowerAbove = 0.9f;              // Share of the frame budget the GPU may use before scaling down
        const float raiseBelow = 0.65f;             // ... and below which it scales back up
        const float targetLoad = 0.8f;              // Load aimed for after a change
        const float downDelay = 1f;                 // Seconds between changes when too slow
        const float upDelay = 4f;                   // Seconds between changes when there's headroom
        const float maxStepUp = 0.1f;
        const float quantum = 0.05f;
        const float spikeFactor = 4f;               // Frames this many budgets long are loading hitches, not load

        float applied = -1f;
        float gpuAverage;
        float lastChange;

        /// <summary>Eye texture scale in use (1 = the headset's recommended resolution).</summary>
        public static float CurrentScale { get; private set; }

        void OnDisable()
        {
            applied = -1f;
        }

        void Update()
        {
            if (!XRSettings.enabled)
                return;

            // Reason: Daggerfall renders with deferred shading, which ignores XRSettings.renderViewportScale, so the
            // eye texture itself is resized; Unity reallocates it, which costs one short hitch per change
            if (XRSettings.renderViewportScale != 1f)
                XRSettings.renderViewportScale = 1f;

            VRConfig config = VRSession.Config;
            float max = VRPictureQuality.MaxScale;
            float want = config.DynamicResolution ? Steer(config, max) : max;
            if (applied < 0f || !Mathf.Approximately(want, applied) || !Mathf.Approximately(XRSettings.eyeTextureResolutionScale, applied))
                Apply(want);
        }

        float Steer(VRConfig config, float max)
        {
            float current = applied > 0f ? applied : max;
            float refresh = XRDevice.refreshRate;
            float gpuTime;
            // Reason: not every runtime reports GPU time; without it there's nothing safe to steer by
            if (refresh <= 1f || !XRStats.TryGetGPUTimeLastFrame(out gpuTime) || gpuTime <= 0f)
                return Mathf.Min(current, max);

            float budget = 1000f / refresh;
            if (gpuTime < budget * spikeFactor)
                gpuAverage = gpuAverage <= 0f ? gpuTime : Mathf.Lerp(gpuAverage, gpuTime, 0.1f);

            // Reason: MinDynamicResolution is an absolute eye-texture scale (same meaning as the old viewport
            // scale), not a share of Render resolution. Cap it at 1 so a setting of 100% still lets
            // supersampling shed down to the headset's own resolution
            float minScale = VRModOverrides.MinDynamicResolution > 0f ? VRModOverrides.MinDynamicResolution : config.MinDynamicResolution;
            float floor = Mathf.Clamp(Mathf.Min(minScale, 1f), 0.5f, max);
            if (current > max || current < floor)
                return Mathf.Clamp(current, floor, max);

            float load = gpuAverage / budget;
            float since = Time.unscaledTime - lastChange;
            if (load > lowerAbove && since >= downDelay && current > floor)
            {
                // Reason: GPU time grows with the pixel count, the square of the scale, so one step lands near the target
                float next = current * Mathf.Sqrt(targetLoad / load);
                return Mathf.Max(floor, Mathf.Min(Quantize(next), current - quantum));
            }
            if (load < raiseBelow && since >= upDelay && current < max)
            {
                float next = Mathf.Min(current * Mathf.Sqrt(targetLoad / Mathf.Max(load, 0.05f)), current + maxStepUp);
                return Mathf.Min(max, Mathf.Max(Quantize(next), current + quantum));
            }
            return current;
        }

        void Apply(float scale)
        {
            if (applied > 0f && gpuAverage > 0f)
            {
                // The old measurement describes the old size; estimate the new one so the next decision isn't stale
                float ratio = scale / applied;
                gpuAverage *= ratio * ratio;
            }
            XRSettings.eyeTextureResolutionScale = scale;
            applied = scale;
            CurrentScale = scale;
            lastChange = Time.unscaledTime;
        }

        static float Quantize(float value)
        {
            return Mathf.Floor(value / quantum + 0.001f) * quantum;
        }
    }
}
