// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Comfort and compatibility: tunnelling vignette during artificial motion,
//                  and runtime overrides for settings that break or sicken in VR.
//                  Overrides are in memory only and restored when VR shuts down.
//

using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-110)]
    public class VRComfort : MonoBehaviour
    {
        const float vignetteDistance = 0.3f;
        const float vignetteSize = 1.4f;
        const float fullEffectSpeed = 6f;           // m/s of player movement for full vignette
        const float fullEffectTurnRate = 120f;      // deg/s of artificial turning for full vignette
        const float fadeSpeed = 6f;
        const float joystickCheckInterval = 0.5f;

        Transform vignette;
        Material vignetteMaterial;
        float vignetteAlpha;
        Transform damageFlash;
        Material damageMaterial;
        ShowPlayerDamage playerDamage;
        float nextJoystickCheck;

        // Saved user settings
        bool savedHeadBob;
        int savedRetroMode;
        int savedRetroAspect;
        bool savedLargeHudDocked;
        int savedVSync;
        int savedTargetFrameRate;
        bool savedAmbientOcclusion;
        bool settingsOverridden;
        bool controllerDisabledByVR;
        bool? deployedAmbientOcclusion;

        void Awake()
        {
            vignetteMaterial = VRMaterials.CreateOverlay(new Color(0, 0, 0, 0), VRMaterials.CreateRadialTexture(128, 0.45f, 1f, false), -5);
            vignette = VRMaterials.CreateQuad("VR Vignette", transform, vignetteMaterial).transform;
            vignette.gameObject.SetActive(false);

            // Daggerfall flashes the screen red when hurt, but draws it with OnGUI, which never reaches the headset
            damageMaterial = VRMaterials.CreateOverlay(new Color(1, 0, 0, 0), null, -4);
            damageFlash = VRMaterials.CreateQuad("VR Damage Flash", transform, damageMaterial).transform;
            damageFlash.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            OverrideSettings();
        }

        void OnDisable()
        {
            RestoreSettings();
            PlayerAmbientLight.AmbientScale = 1f;
        }

        void OnApplicationQuit()
        {
            // Reason: restore before Daggerfall persists settings on shutdown
            RestoreSettings();
        }

        void Update()
        {
            ApplyRetroOverrides();
            // Headset panels crush dark scenes far more than monitors; lifts dungeon and night ambient light
            PlayerAmbientLight.AmbientScale = Mathf.Max(1f, VRSession.Config.Brightness);
            DisableViewportChangers();
            UpdateControllerConflict();
            UpdateAmbientOcclusion();
        }

        /// <summary>
        /// Reason: post-processing ambient occlusion in forward rendering darkens the whole frame, sky and
        /// distance included; in the headset that reads as a dim grey fog. Off unless the VR config allows it.
        /// </summary>
        void UpdateAmbientOcclusion()
        {
            if (!settingsOverridden)
                return;
            bool enable = VRSession.Config.AmbientOcclusion && savedAmbientOcclusion;
            GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
            if (!gm || !gm.StartGameBehaviour || !gm.PostProcessVolume || !gm.MainCamera ||
                !gm.MainCamera.GetComponent<UnityEngine.Rendering.PostProcessing.PostProcessLayer>())
            {
                deployedAmbientOcclusion = null;
                return;
            }
            if (deployedAmbientOcclusion == enable && DaggerfallUnity.Settings.AmbientOcclusionEnable == enable)
                return;

            DaggerfallUnity.Settings.AmbientOcclusionEnable = enable;
            gm.StartGameBehaviour.DeployCoreGameEffectSettings(CoreGameEffectSettingsGroups.AmbientOcclusion);
            deployedAmbientOcclusion = enable;
        }

        void LateUpdate()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            UpdateDamageFlash(rig);
            if (!VRSession.Config.Vignette || !rig || !rig.Camera)
            {
                vignette.gameObject.SetActive(false);
                return;
            }

            float target = 0;
            if (GameManager.HasInstance && !GameManager.IsGamePaused && GameManager.Instance.PlayerController)
            {
                Vector3 velocity = GameManager.Instance.PlayerController.velocity;
                float moveFactor = new Vector2(velocity.x, velocity.z).magnitude / fullEffectSpeed;
                float turnFactor = rig.TurnRate / fullEffectTurnRate;
                target = Mathf.Clamp01(Mathf.Max(moveFactor, turnFactor)) * VRSession.Config.VignetteStrength;
            }

            vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, target, fadeSpeed * Time.unscaledDeltaTime);
            bool show = vignetteAlpha > 0.01f;
            if (vignette.gameObject.activeSelf != show)
                vignette.gameObject.SetActive(show);
            if (!show)
                return;

            Transform head = rig.Camera.transform;
            vignette.SetPositionAndRotation(head.position + head.forward * vignetteDistance, head.rotation);
            vignette.localScale = Vector3.one * vignetteSize;
            vignetteMaterial.color = new Color(0, 0, 0, vignetteAlpha);
        }

        void UpdateDamageFlash(VRCameraRig rig)
        {
            float alpha = 0;
            if (rig && rig.Camera && GameManager.HasInstance && GameManager.Instance.PlayerObject)
            {
                if (!playerDamage || playerDamage.gameObject != GameManager.Instance.PlayerObject)
                    playerDamage = GameManager.Instance.PlayerObject.GetComponent<ShowPlayerDamage>();
                if (playerDamage)
                    alpha = playerDamage.FlashAlpha;
            }

            bool show = alpha > 0.001f;
            if (damageFlash.gameObject.activeSelf != show)
                damageFlash.gameObject.SetActive(show);
            if (!show)
                return;

            // Reason: a quad this close and wide covers the whole headset field of view, like the full-screen flash
            Transform head = rig.Camera.transform;
            damageFlash.SetPositionAndRotation(head.position + head.forward * vignetteDistance, head.rotation);
            damageFlash.localScale = Vector3.one * 2f;
            damageMaterial.color = new Color(1, 0, 0, alpha);
        }

        void OverrideSettings()
        {
            if (settingsOverridden)
                return;

            SettingsManager settings = DaggerfallUnity.Settings;
            savedHeadBob = settings.HeadBobbing;
            savedRetroMode = settings.RetroRenderingMode;
            savedRetroAspect = settings.RetroModeAspectCorrection;
            savedLargeHudDocked = settings.LargeHUDDocked;
            savedVSync = QualitySettings.vSyncCount;
            savedTargetFrameRate = Application.targetFrameRate;
            savedAmbientOcclusion = settings.AmbientOcclusionEnable;
            settingsOverridden = true;

            if (VRSession.Config.DisableHeadBob)
                settings.HeadBobbing = false;
            settings.LargeHUDDocked = false;

            // Headset compositor paces frames; desktop vsync or frame caps would halve the frame rate
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            ApplyRetroOverrides();
        }

        void RestoreSettings()
        {
            if (!settingsOverridden)
                return;

            SettingsManager settings = DaggerfallUnity.Settings;
            settings.HeadBobbing = savedHeadBob;
            settings.RetroRenderingMode = savedRetroMode;
            settings.RetroModeAspectCorrection = savedRetroAspect;
            settings.LargeHUDDocked = savedLargeHudDocked;
            settings.AmbientOcclusionEnable = savedAmbientOcclusion;
            deployedAmbientOcclusion = null;
            QualitySettings.vSyncCount = savedVSync;
            Application.targetFrameRate = savedTargetFrameRate;
            settingsOverridden = false;

            if (InputManager.HasInstance)
            {
                if (controllerDisabledByVR)
                    InputManager.Instance.EnableController = true;
                InputManager.Instance.IgnoreJoystickButtons = false;
            }
            controllerDisabledByVR = false;
        }

        static void ApplyRetroOverrides()
        {
            // Retro mode renders the world into a 320x200 texture, which never reaches the headset
            SettingsManager settings = DaggerfallUnity.Settings;
            if (settings.RetroRenderingMode == 0 && settings.RetroModeAspectCorrection == 0)
                return;

            settings.RetroRenderingMode = 0;
            settings.RetroModeAspectCorrection = 0;
            if (GameManager.HasInstance && GameManager.Instance.RetroRenderer)
                GameManager.Instance.RetroRenderer.UpdateSettings();
        }

        static void DisableViewportChangers()
        {
            // Viewport shrinking and UI screen rect overrides break the floating panel's mouse mapping
            if (!GameManager.HasInstance || !GameManager.Instance.MainCamera)
                return;

            Camera camera = GameManager.Instance.MainCamera;
            ViewportChanger changer = camera.GetComponent<ViewportChanger>();
            if (changer && changer.enabled)
            {
                changer.enabled = false;
                camera.rect = new Rect(0, 0, 1, 1);
                if (DaggerfallUI.HasInstance)
                    DaggerfallUI.Instance.CustomScreenRect = null;
            }
        }

        void UpdateControllerConflict()
        {
            if (Time.unscaledTime < nextJoystickCheck || !InputManager.HasInstance)
                return;
            nextJoystickCheck = Time.unscaledTime + joystickCheckInterval;

            // Legacy OpenVR also exposes motion controllers as joysticks, which would fire Daggerfall's
            // gamepad bindings a second time. Gamepad input is only kept when no VR controller is in use.
            VRDevices devices = VRDevices.Instance;
            bool vrJoystick = devices != null && (devices.Left.Valid || devices.Right.Valid);
            foreach (string name in Input.GetJoystickNames())
            {
                string lower = name.ToLowerInvariant();
                if (lower.Contains("openvr") || lower.Contains("oculus") || lower.Contains("knuckles") || lower.Contains("vive") || lower.Contains("windowsmr"))
                {
                    vrJoystick = true;
                    break;
                }
            }

            InputManager input = InputManager.Instance;
            input.IgnoreJoystickButtons = vrJoystick;
            if (vrJoystick && input.EnableController)
            {
                input.EnableController = false;
                controllerDisabledByVR = true;
            }
            else if (!vrJoystick && controllerDisabledByVR)
            {
                input.EnableController = true;
                controllerDisabledByVR = false;
            }
        }
    }
}
