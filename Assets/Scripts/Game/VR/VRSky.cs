// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Keeps the sky fixed in the world while the player turns.
//                  1. Background cameras (Daggerfall's sky camera, sky/terrain cameras added by mods) render before
//                     the main camera. Unity would drive them from the raw headset pose, which ignores thumbstick
//                     turning, so skyboxes, stars, sun and moons slid around. They now copy the main camera pose.
//                  2. Classic Daggerfall skies are drawn as a flat screen-space image, scrolled for a monitor's
//                     field of view. In VR the sky is a ball at infinite distance instead (VRSky.shader),
//                     drawn live in the colours measured from those images (VRSkyImages): sky, clouds, haze,
//                     distant land on the horizon, stars. The images themselves are not shown: 512 pixels
//                     per half circle makes every painted tree a blob the size of a hill in a headset.
//                  3. On a monitor the same live sky replaces the painted images when "Live Sky" is on
//                     (Additionals tab, settings.ini LiveSky): next to HD textures the stretched 512-pixel
//                     picture shows its dither and blocky tree line. One extra VRSky object serves the monitor.
//

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-100)]
    public class VRSky : MonoBehaviour
    {
        const float scanInterval = 1f;
        const int segments = 32;                // Ball mesh detail; the sky itself is worked out per pixel
        const float skyFrom = 0.32f;            // Share of the images' height above which they show sky, not land

        // Distant land on the horizon for each of Daggerfall's four sky sets (sky index / 8): height of the far
        // ridge and of the near one (tangents: 0.1 is about six degrees), how jagged the far ridge is (0 rolling
        // hills, 1 mountain peaks), and the height of the trees on the ridges
        static readonly Vector4[] land =
        {
            new Vector4(0.2f, 0.06f, 1f, 0.016f),       // Mountains: peaks, firs on the foothills
            new Vector4(0.06f, 0.03f, 0f, 0f),          // Desert: bare dunes
            new Vector4(0.09f, 0.035f, 0.1f, 0.03f),    // Woodland: wooded hills, firs
            new Vector4(0.04f, 0.02f, 0f, 0.024f),      // Swamp and rainforest: low land, round crowns
        };

        readonly List<Camera> syncedCameras = new List<Camera>();
        float nextScan;
        DaggerfallSky sky;

        GameObject dome;
        Mesh domeMesh;
        Material material;
        Texture2D skyColours;
        Texture measuredTexture;
        VRSkyImages.Look look;
        int loggedSkyIndex = -1;
        int savedCullingMask = -1;
        int movedTerrainMask;
        float savedFarClip = -1f;
        bool pulledFarTerrain;
        bool loggedModSky;
        bool onMonitor;                         // This object draws the sky on a monitor, not in a headset
        bool loggedMonitor;
        static bool nextIsMonitor;
        static bool forcedOnMonitor;            // Started with -vrskytest: on whatever the setting says
        static VRSky instance;

        /// <summary>What the VR sky is showing right now, in words, for the state line in the log.</summary>
        public static string Describe()
        {
            if (!instance || !instance.dome)
                return "VR sky not set up";
            if (!instance.dome.activeSelf)
                return RenderSettings.skybox && !PlayerInside() ? "sky drawn by a sky mod" : "classic sky not showing (indoors or loading)";
            DaggerfallSky sky = instance.sky;
            return string.Format("sky {0} frame {1}{2} drawn around you, tint {3}", sky.SkyIndex, sky.SkyFrame, sky.IsNight ? " night" : "", sky.DrawColor);
        }

        void Awake()
        {
            onMonitor = nextIsMonitor;
            nextIsMonitor = false;
            if (!onMonitor)
                instance = this;
            Shader shader = Shader.Find("DaggerfallVR/Sky");
            if (!shader)
            {
                Debug.LogWarning("DaggerfallVR: shader 'DaggerfallVR/Sky' missing, classic sky stays in screen space");
                return;
            }

            material = new Material(shader);
            domeMesh = BuildBall();

            dome = new GameObject("VR Classic Sky");
            dome.transform.SetParent(transform, false);
            dome.AddComponent<MeshFilter>().sharedMesh = domeMesh;
            MeshRenderer renderer = dome.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            dome.SetActive(false);
        }

        void OnEnable()
        {
            // Reason: on a monitor the choice follows the Live Sky setting, frame by frame (UpdateOnMonitor)
            if (onMonitor)
                return;
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied += FollowHead;
            if (dome)
                DaggerfallSky.DrawInScreenSpace = false;
        }

        void OnDisable()
        {
            if (onMonitor)
                return;
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied -= FollowHead;
            DaggerfallSky.DrawInScreenSpace = true;

            foreach (Camera camera in syncedCameras)
            {
                if (camera)
                    XRDevice.DisableAutoXRCameraTracking(camera, false);
            }
            syncedCameras.Clear();
            if (dome)
                dome.SetActive(false);
        }

        /// <summary>
        /// The sky object for play on a monitor. It always exists and draws only while no headset session runs
        /// and Live Sky is on (or the game was started with -vrskytest, which shows it whatever the setting).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartOnMonitor()
        {
            forcedOnMonitor = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vrskytest") >= 0;
            GameObject go = new GameObject("Live Sky (monitor)");
            DontDestroyOnLoad(go);
            nextIsMonitor = true;
            go.AddComponent<VRSky>();
        }

        void LateUpdate()
        {
            if (onMonitor)
            {
                UpdateOnMonitor();
                return;
            }

            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return;

            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + scanInterval;
                ScanCameras(rig.Camera);
                if (!sky)
                    sky = FindObjectOfType<DaggerfallSky>();
            }

            UpdateDome();
            ShowModSkyOnMainCamera();
        }

        void UpdateOnMonitor()
        {
            if (!dome)
                return;
            // Reason: a headset session has its own VRSky and decides how the classic sky is drawn
            if (VRSession.IsActive || XRSettings.enabled)
            {
                if (dome.activeSelf)
                    dome.SetActive(false);
                return;
            }

            bool wanted = forcedOnMonitor || DaggerfallUnity.Settings.LiveSky;
            Camera view = wanted && GameManager.HasInstance ? GameManager.Instance.MainCamera : null;
            // Reason: the start screen has a sky picture behind its options but no game camera for the live sky
            // to follow; the picture is only switched off where the live sky can take its place
            DaggerfallSky.DrawInScreenSpace = !view;
            if (!view)
            {
                if (dome.activeSelf)
                    dome.SetActive(false);
                return;
            }

            if (!sky && Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + scanInterval;
                sky = FindObjectOfType<DaggerfallSky>();
            }
            UpdateDome();
            if (!dome.activeSelf)
                return;
            dome.transform.position = view.transform.position;
            if (!loggedMonitor)
            {
                loggedMonitor = true;
                Debug.Log("Live Sky: the sky is drawn live on the monitor" + (forcedOnMonitor ? " (-vrskytest)" : ""));
            }
        }

        /// <summary>
        /// Finds enabled cameras that draw to the headset before the main camera and takes over their pose.
        /// </summary>
        void ScanCameras(Camera main)
        {
            syncedCameras.RemoveAll(c => c == null);
            foreach (Camera camera in Camera.allCameras)
            {
                if (camera == main || camera.targetTexture != null || camera.stereoTargetEye == StereoTargetEyeMask.None)
                    continue;
                if (camera.depth >= main.depth || syncedCameras.Contains(camera))
                    continue;

                XRDevice.DisableAutoXRCameraTracking(camera, true);
                syncedCameras.Add(camera);
                Debug.LogFormat("DaggerfallVR: background camera '{0}' now follows the player view", camera.name);
            }
        }

        void FollowHead()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return;

            Transform head = rig.Camera.transform;
            for (int i = 0; i < syncedCameras.Count; i++)
            {
                Camera camera = syncedCameras[i];
                if (camera)
                    camera.transform.SetPositionAndRotation(head.position, head.rotation);
            }

            if (dome && dome.activeSelf)
                dome.transform.position = head.position;
        }

        void UpdateDome()
        {
            if (!dome)
                return;

            // Reason: a mod skybox is cleared onto the main camera below. The classic sky would cover it.
            bool modSky = RenderSettings.skybox != null && !PlayerInside();
            if (modSky)
                ShowModSkybox();
            bool show = !modSky && sky && sky.isActiveAndEnabled && sky.SkyCamera && sky.SkyCamera.enabled && sky.WestTexture && sky.EastTexture;
            if (dome.activeSelf != show)
                dome.SetActive(show);
            if (!show)
                return;

            // Reason: after noon DaggerfallSky plays the morning's images backwards with east and west swapped
            bool swapped = !sky.IsNight && sky.SkyFrame >= 32;
            ShowImages(sky.skyColors, sky.WestTexture, swapped, sky.IsNight, sky.SkyIndex, sky.DrawColor);
            // Reason: a rainy night must not keep a sun, and must not show a clear starfield through the storm.
            bool storm = sky.WeatherStyle != WeatherStyle.Normal;
            material.SetFloat("_Stars", sky.IsNight && !storm ? 1f : 0f);
            if (sky.IsNight && storm)
                material.SetFloat("_CloudCover", 0.92f);
            if (loggedSkyIndex != sky.SkyIndex)
            {
                // One line per kind of sky (climate, season, weather), so a play session's log shows what was drawn
                loggedSkyIndex = sky.SkyIndex;
                Debug.LogFormat("DaggerfallVR: sky {0} frame {1}{2} drawn live around you (open sky {3}, cloud {4}, cover {5:0.00}, land {6}, haze {7}, tint {8})",
                    sky.SkyIndex, sky.SkyFrame, sky.IsNight ? " night" : "", look.Open, look.Cloud, look.Cover, look.Land, look.Haze, sky.DrawColor);
            }
        }

        /// <summary>
        /// Sets the sky up from one pair of sky images; changeKey tells when they are new. Also the entry point
        /// of the offline preview, so the preview goes through exactly the code the game runs.
        /// </summary>
        void ShowImages(DaggerfallSky.SkyColors colors, Texture changeKey, bool swapped, bool night, int skyIndex, Color tint)
        {
            if (changeKey != measuredTexture)
            {
                measuredTexture = changeKey;
                look = VRSkyImages.Measure(colors, skyFrom);
                skyColours = VRSkyImages.Field(swapped ? colors.east : colors.west, swapped ? colors.west : colors.east,
                    colors.imageSize.x, colors.imageSize.y, skyFrom, skyColours);
                material.mainTexture = skyColours;
                material.SetColor("_TopColor", VRSkyImages.Top);
                material.SetColor("_GapColor", look.Open);
                material.SetColor("_CloudColor", look.Cloud);
                material.SetFloat("_CloudCover", look.Cover);
                material.SetColor("_LandColor", look.Land);
                material.SetColor("_HazeColor", look.Haze);
                material.SetFloat("_Stars", night ? 1f : 0f);
            }

            int set = Mathf.Clamp(skyIndex / 8, 0, land.Length - 1);
            material.SetVector("_Land", VRSession.Config == null || VRSession.Config.SkyDistantLand ? land[set] : Vector4.zero);
            material.SetFloat("_TreeRound", set == 3 ? 1f : 0f);

            // Reason: a plain vector, not a colour, so Unity does not gamma-convert the 0.5 "unchanged" tint
            material.SetVector("_Tint", tint);
        }
        static bool PlayerInside()
        {
            GameManager game = GameManager.Instance;
            return game && game.PlayerEnterExit && game.PlayerEnterExit.IsPlayerInside;
        }

        /// <summary>
        /// A headset draws a skybox on the main camera only. Dynamic Skies puts it on the distant-terrain
        /// camera instead, which is why the nice sky never appears in the headset. Draw it here, and let this
        /// same camera draw the far land so that land is not wiped by the skybox clear.
        /// </summary>
        void ShowModSkyOnMainCamera()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            Camera main = rig ? rig.Camera : null;
            bool outside = main && RenderSettings.skybox && !PlayerInside() && !VRUIPanel.IsMenuMode;
            if (!outside)
            {
                RestoreFarTerrain(main);
                return;
            }

            // Reason: CameraClearManager and Distant Terrain leave this camera on depth clear, so the skybox is skipped.
            if (main.clearFlags != CameraClearFlags.Skybox)
                main.clearFlags = CameraClearFlags.Skybox;

            Camera stacked = null;
            Camera[] all = Camera.allCameras;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] && all[i].name == "stackedCamera")
                {
                    stacked = all[i];
                    break;
                }
            }
            if (!stacked)
                return;

            if (!pulledFarTerrain)
            {
                savedCullingMask = main.cullingMask;
                savedFarClip = main.farClipPlane;
                pulledFarTerrain = true;
            }

            int extra = stacked.cullingMask & ~main.cullingMask;
            if (extra != 0)
            {
                movedTerrainMask |= extra;
                main.cullingMask |= extra;
                stacked.cullingMask &= ~extra;
            }
            if (stacked.farClipPlane > main.farClipPlane + 1f)
                main.farClipPlane = stacked.farClipPlane;

            if (!loggedModSky)
            {
                loggedModSky = true;
                Debug.Log("DaggerfallVR: mod skybox is drawn by the headset camera");
            }
        }

        void RestoreFarTerrain(Camera main)
        {
            if (!pulledFarTerrain)
                return;
            pulledFarTerrain = false;
            GameObject stackedObject = GameObject.Find("stackedCamera");
            Camera stacked = stackedObject ? stackedObject.GetComponent<Camera>() : null;
            if (stacked && movedTerrainMask != 0)
                stacked.cullingMask |= movedTerrainMask;
            movedTerrainMask = 0;
            if (!main)
                return;
            // Reason: interiors use a short far clip. Keep the distant-land mask only while the skybox is showing.
            main.cullingMask = savedCullingMask;
            main.farClipPlane = savedFarClip;
        }

        /// <summary>Let the installed sky mod draw its skybox into the headset instead of the classic images.</summary>
        void ShowModSkybox()
        {
            if (!sky)
                sky = FindObjectOfType<DaggerfallSky>();
            if (!sky || !sky.SkyCamera)
                return;
            Camera sc = sky.SkyCamera;
            if (!sc.enabled)
                sc.enabled = true;
            if (sc.stereoTargetEye == StereoTargetEyeMask.None)
                sc.stereoTargetEye = StereoTargetEyeMask.Both;
            if (sc.clearFlags != CameraClearFlags.Skybox)
                sc.clearFlags = CameraClearFlags.Skybox;
        }

        /// <summary>
        /// A ball of radius 1 around the eye. The shader treats each vertex as a direction, moves it out to the
        /// far plane and works the picture out per pixel, so the mesh only has to surround the viewer.
        /// </summary>
        static Mesh BuildBall()
        {
            int rings = segments / 2;
            Vector3[] vertices = new Vector3[(segments + 1) * (rings + 1)];
            int[] triangles = new int[segments * rings * 6];
            for (int r = 0; r <= rings; r++)
            {
                float elevation = Mathf.PI * ((float)r / rings - 0.5f);
                for (int s = 0; s <= segments; s++)
                {
                    float around = 2f * Mathf.PI * s / segments;
                    vertices[r * (segments + 1) + s] = new Vector3(Mathf.Sin(around) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(around) * Mathf.Cos(elevation));
                }
            }
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s, b = a + segments + 1;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                    triangles[t++] = a;
                    triangles[t++] = b + 1;
                    triangles[t++] = a + 1;
                }
            }

            Mesh mesh = new Mesh { name = "VR Classic Sky" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            // Reason: the shader moves vertices to the far plane, so never let the renderer be frustum-culled
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }

        void OnDestroy()
        {
            if (domeMesh)
                Destroy(domeMesh);
            if (material)
                Destroy(material);
            if (skyColours)
                Destroy(skyColours);
        }
    }
}
