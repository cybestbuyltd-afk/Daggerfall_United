// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Makes the "Anti-aliasing (edges)" setting actually smooth edges. Daggerfall renders with deferred
//                  shading, where hardware MSAA does nothing except cost memory and bandwidth for the eye images.
//                  With a deferred camera the setting is applied as SMAA (post-processing, works in multi-pass
//                  stereo) instead, and MSAA is turned off. Temporal AA is never used in the headset: it smears
//                  and ghosts every time the head turns. The flat game's choice is restored on exit.
//

using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace DaggerfallWorkshop.Game.VR
{
    public class VREdgeSmoothing
    {
        PostProcessLayer layer;
        PostProcessLayer.Antialiasing savedMode;
        SubpixelMorphologicalAntialiasing.Quality savedQuality;
        PostProcessLayer.Antialiasing lastSet;

        /// <summary>True when the last camera seen renders deferred (so MSAA has no effect).</summary>
        public bool Deferred { get; private set; }

        /// <summary>Applies the edge smoothing for this frame and returns the MSAA sample count to use.</summary>
        public int Apply(Camera camera, int msaa)
        {
            Deferred = camera && camera.actualRenderingPath == RenderingPath.DeferredShading;
            PostProcessLayer current = camera ? camera.GetComponent<PostProcessLayer>() : null;
            if (current != layer)
            {
                Restore();
                layer = current;
                if (layer)
                {
                    savedMode = layer.antialiasingMode;
                    savedQuality = layer.subpixelMorphologicalAntialiasing.quality;
                    lastSet = savedMode;
                }
            }

            if (layer)
            {
                // Reason: Daggerfall re-applies its own choice when its settings change; that becomes the one to restore
                if (layer.antialiasingMode != lastSet)
                    savedMode = layer.antialiasingMode;
                PostProcessLayer.Antialiasing mode = savedMode;
                SubpixelMorphologicalAntialiasing.Quality quality = savedQuality;
                if (Deferred && msaa > 0)
                {
                    mode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
                    quality = msaa >= 4 ? SubpixelMorphologicalAntialiasing.Quality.High : SubpixelMorphologicalAntialiasing.Quality.Medium;
                }
                else if (mode == PostProcessLayer.Antialiasing.TemporalAntialiasing)
                {
                    mode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
                }
                if (layer.antialiasingMode != mode)
                    layer.antialiasingMode = mode;
                lastSet = mode;
                if (layer.subpixelMorphologicalAntialiasing.quality != quality)
                    layer.subpixelMorphologicalAntialiasing.quality = quality;
            }

            return Deferred ? 0 : msaa;
        }

        /// <summary>Puts back the flat game's anti-aliasing choice.</summary>
        public void Restore()
        {
            if (layer)
            {
                layer.antialiasingMode = savedMode;
                layer.subpixelMorphologicalAntialiasing.quality = savedQuality;
            }
            layer = null;
        }
    }
}
