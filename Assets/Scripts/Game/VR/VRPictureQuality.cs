// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Picture sharpness in the headset (VR Settings > Video). Daggerfall's defaults suit a monitor:
//                  no anti-aliasing and pixelated textures that switch to tiny, blurry texture levels a few
//                  metres away. In VR that reads as a blurry, shimmering distance. This applies:
//                    - the highest render resolution (VRDynamicResolution sets the eye texture scale below it),
//                    - anti-aliasing: MSAA on forward cameras, SMAA on deferred ones (VREdgeSmoothing),
//                    - texture filtering: smooth (trilinear + 16x anisotropic, sharp at angles and far away)
//                      or pixelated, for world textures only (menus and text are left alone),
//                    - distance sharpness: a negative mip bias so far textures keep more detail.
//                  Everything is in memory only; the flat game's settings and textures are restored on exit.
//

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRPictureQuality : MonoBehaviour
    {
        // Reason: finding every loaded texture allocates; area changes trigger an early scan, this catches the rest
        const float scanInterval = 8f;

        /// <summary>One-click combinations: name, resolution, MSAA, filter, distance sharpness, lowest dynamic resolution.</summary>
        public struct Preset
        {
            public string Name;
            public float RenderScale;
            public int Msaa;
            public int Filter;
            public float Sharpness;
            public float MinDynamic;
        }

        public static readonly Preset[] Presets =
        {
            new Preset { Name = "Fast", RenderScale = 0.9f, Msaa = 0, Filter = -1, Sharpness = 0f, MinDynamic = 0.7f },
            new Preset { Name = "Balanced", RenderScale = 1.0f, Msaa = 2, Filter = 1, Sharpness = 0.25f, MinDynamic = 0.75f },
            new Preset { Name = "Sharp", RenderScale = 1.3f, Msaa = 4, Filter = 1, Sharpness = 0.5f, MinDynamic = 0.85f },
            new Preset { Name = "Very sharp", RenderScale = 1.6f, Msaa = 4, Filter = 1, Sharpness = 0.75f, MinDynamic = 0.9f },
        };

        struct Original
        {
            public Texture Texture;
            public FilterMode Filter;
            public float Bias;
            public int Aniso;
        }

        readonly Dictionary<int, Original> textures = new Dictionary<int, Original>();
        readonly List<int> lost = new List<int>();
        readonly VREdgeSmoothing edges = new VREdgeSmoothing();
        float nextScan;
        int appliedFilter = int.MinValue;
        float appliedSharpness = float.NaN;
        int savedMsaa = -1;

        /// <summary>Highest eye resolution allowed (VR setting, capped by mods); VRDynamicResolution works below it.</summary>
        public static float MaxScale
        {
            get
            {
                float scale = Mathf.Clamp(VRSession.Config.RenderScale, 0.5f, 2.5f);
                if (VRModOverrides.MaxRenderScale > 0f)
                    scale = Mathf.Min(scale, Mathf.Max(VRModOverrides.MaxRenderScale, 0.5f));
                return scale;
            }
        }

        /// <summary>True when the camera renders deferred, so anti-aliasing is done as SMAA post-processing.</summary>
        public static bool DeferredCamera { get; private set; }

        /// <summary>Index of the preset the current settings match, or -1 (custom).</summary>
        public static int CurrentPreset()
        {
            VRConfig c = VRSession.Config;
            for (int i = 0; i < Presets.Length; i++)
            {
                Preset p = Presets[i];
                if (Mathf.Approximately(c.RenderScale, p.RenderScale) && c.Msaa == p.Msaa && c.TextureFilter == p.Filter &&
                    Mathf.Approximately(c.DistanceSharpness, p.Sharpness) && Mathf.Approximately(c.MinDynamicResolution, p.MinDynamic))
                    return i;
            }
            return -1;
        }

        public static void ApplyPreset(int index)
        {
            Preset p = Presets[Mathf.Clamp(index, 0, Presets.Length - 1)];
            VRConfig c = VRSession.Config;
            c.RenderScale = p.RenderScale;
            c.Msaa = p.Msaa;
            c.TextureFilter = p.Filter;
            c.DistanceSharpness = p.Sharpness;
            c.MinDynamicResolution = p.MinDynamic;
        }

        void OnEnable()
        {
            savedMsaa = QualitySettings.antiAliasing;
            PlayerEnterExit.OnTransitionInterior += OnTransition;
            PlayerEnterExit.OnTransitionExterior += OnTransition;
            PlayerEnterExit.OnTransitionDungeonInterior += OnTransition;
            PlayerEnterExit.OnTransitionDungeonExterior += OnTransition;
            StreamingWorld.OnUpdateTerrainsEnd += ScanSoon;
            Serialization.SaveLoadManager.OnLoad += OnLoad;
        }

        void OnDisable()
        {
            PlayerEnterExit.OnTransitionInterior -= OnTransition;
            PlayerEnterExit.OnTransitionExterior -= OnTransition;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnTransition;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnTransition;
            StreamingWorld.OnUpdateTerrainsEnd -= ScanSoon;
            Serialization.SaveLoadManager.OnLoad -= OnLoad;
            edges.Restore();
            if (savedMsaa >= 0)
                QualitySettings.antiAliasing = savedMsaa;
            Texture.SetGlobalAnisotropicFilteringLimits(9, 16);
            foreach (Original o in textures.Values)
            {
                if (!o.Texture)
                    continue;
                o.Texture.filterMode = o.Filter;
                o.Texture.mipMapBias = o.Bias;
                o.Texture.anisoLevel = o.Aniso;
            }
            textures.Clear();
            appliedFilter = int.MinValue;
            appliedSharpness = float.NaN;
        }

        void Update()
        {
            VRConfig config = VRSession.Config;

            // Reason: changing Daggerfall's quality level resets anti-aliasing, so it is checked every frame
            int msaa = config.Msaa >= 8 ? 8 : config.Msaa >= 4 ? 4 : config.Msaa >= 2 ? 2 : 0;
            Camera camera = GameManager.HasInstance ? GameManager.Instance.MainCamera : null;
            msaa = edges.Apply(camera, msaa);
            DeferredCamera = edges.Deferred;
            if (QualitySettings.antiAliasing != msaa)
                QualitySettings.antiAliasing = msaa;

            // Reason: the outdoor shadow range is 150 m and is drawn for both eyes. Past 40 m it costs frames and adds nothing in a headset.
            if (QualitySettings.shadowDistance > 40f)
                QualitySettings.shadowDistance = 40f;

            bool changed = config.TextureFilter != appliedFilter || !Mathf.Approximately(config.DistanceSharpness, appliedSharpness);
            if (changed)
            {
                appliedFilter = config.TextureFilter;
                appliedSharpness = config.DistanceSharpness;
                Texture.SetGlobalAnisotropicFilteringLimits(appliedFilter == 1 ? 16 : 9, 16);
                foreach (Original o in textures.Values)
                    Apply(o);
            }
            if (changed || Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + scanInterval;
                Scan();
            }
        }

        void OnTransition(PlayerEnterExit.TransitionEventArgs args)
        {
            ScanSoon();
        }

        void OnLoad(Serialization.SaveData_v1 saveData)
        {
            ScanSoon();
        }

        /// <summary>New area: textures were just loaded, so look at them now instead of waiting for the next scan.</summary>
        void ScanSoon()
        {
            nextScan = Mathf.Min(nextScan, Time.unscaledTime + 0.5f);
        }

        /// <summary>Finds world textures loaded since the last scan (new areas, enemies, mods) and adjusts them.</summary>
        void Scan()
        {
            lost.Clear();
            foreach (KeyValuePair<int, Original> pair in textures)
            {
                if (!pair.Value.Texture)
                    lost.Add(pair.Key);
            }
            foreach (int id in lost)
                textures.Remove(id);

            foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
                Track(t, t.mipmapCount);
            foreach (Texture2DArray t in Resources.FindObjectsOfTypeAll<Texture2DArray>())
                Track(t, 2);
        }

        void Track(Texture texture, int mipCount)
        {
            // Reason: menus, fonts and HUD art have no mip levels; only world textures (which do) are changed,
            // so the interface keeps its crisp pixel look
            if (mipCount <= 1 || textures.ContainsKey(texture.GetInstanceID()))
                return;
            Original o = new Original { Texture = texture, Filter = texture.filterMode, Bias = texture.mipMapBias, Aniso = texture.anisoLevel };
            textures.Add(texture.GetInstanceID(), o);
            Apply(o);
        }

        void Apply(Original o)
        {
            if (!o.Texture)
                return;
            int filter = appliedFilter;
            o.Texture.filterMode = filter == 1 ? FilterMode.Trilinear : filter == 0 ? FilterMode.Point : o.Filter;
            o.Texture.anisoLevel = filter == 1 ? 16 : o.Aniso;
            // Reason: pixelated textures don't blend between detail levels, so a negative bias only adds shimmer
            // and crawling lines when turning; distance sharpness applies to smooth textures only
            bool smooth = o.Texture.filterMode != FilterMode.Point;
            o.Texture.mipMapBias = o.Bias - (smooth ? Mathf.Clamp(appliedSharpness, 0f, 1.5f) : 0f);
        }
    }
}
