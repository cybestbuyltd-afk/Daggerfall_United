// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Entry point of the VR mod. Starts automatically with the game:
//                  loads the SteamVR (OpenVR) device, waits for a headset, then adds the VR components.
//                  If VR is disabled in DaggerfallVR.json, or no headset is found, the game runs normally.
//

using System;
using System.Collections;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-400)]
    public class VRSession : MonoBehaviour
    {
        const float headsetTimeout = 15f;

        static VRConfig config = new VRConfig();

        VRCameraRig rig;
        Camera boundCamera;
        Transform boundBody;
        bool ready;
        bool gameStartPending;

        public static VRConfig Config { get { return config; } }

        /// <summary>True once a headset is rendering and VR components are running.</summary>
        public static bool IsActive { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            config = VRConfig.Load();
            if (!config.Enabled)
            {
                if (XRSettings.enabled)
                    XRSettings.enabled = false;
                Debug.Log("DaggerfallVR: disabled in config or by -novr, running on monitor");
                return;
            }

            GameObject go = new GameObject("DaggerfallVR");
            DontDestroyOnLoad(go);
            go.AddComponent<VRSession>();
        }

        IEnumerator Start()
        {
            if (!string.Equals(XRSettings.loadedDeviceName, config.Device, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogFormat("DaggerfallVR: loading XR device '{0}'", config.Device);
                XRSettings.LoadDeviceByName(config.Device);
                // Device switches at end of frame
                yield return null;
            }

            XRSettings.enabled = true;
            float timeout = Time.realtimeSinceStartup + headsetTimeout;
            while (!XRSettings.isDeviceActive && Time.realtimeSinceStartup < timeout)
                yield return null;

            if (!XRSettings.isDeviceActive)
            {
                Debug.LogWarningFormat("DaggerfallVR: no headset found via '{0}' (is SteamVR running?), running on monitor", config.Device);
                XRSettings.enabled = false;
                Destroy(gameObject);
                yield break;
            }

            Debug.LogFormat("DaggerfallVR: headset active ({0}, {1})", XRSettings.loadedDeviceName, InputDevices.GetDeviceAtXRNode(XRNode.Head).name);
            if (config.RenderScale > 0)
                XRSettings.eyeTextureResolutionScale = config.RenderScale;

            gameObject.AddComponent<VRDevices>();
            rig = gameObject.AddComponent<VRCameraRig>();
            gameObject.AddComponent<VRHands>();
            gameObject.AddComponent<VRComfort>();
            gameObject.AddComponent<VRInputBridge>();
            gameObject.AddComponent<VRLaserPointer>();
            gameObject.AddComponent<VRKeyboard>();
            gameObject.AddComponent<VRMenuClose>();
            gameObject.AddComponent<VRMeleeSwing>();
            gameObject.AddComponent<VRWeaponModels>();
            gameObject.AddComponent<VRFlailHead>();
            gameObject.AddComponent<VRBowString>();
            gameObject.AddComponent<VRSwingTrail>();
            gameObject.AddComponent<VRSpellHand>();
            gameObject.AddComponent<VRCombatFeedback>();
            gameObject.AddComponent<VRShieldBlock>();
            gameObject.AddComponent<VRBladeHits>();
            gameObject.AddComponent<VRBowPull>();
            gameObject.AddComponent<VRHandSpells>();
            gameObject.AddComponent<VRSpellContact>();
            gameObject.AddComponent<VRSpellGestures>();
            gameObject.AddComponent<VRHandGrab>();
            gameObject.AddComponent<VRGripActions>();
            gameObject.AddComponent<VRTeleport>();
            gameObject.AddComponent<VRRoomscale>();
            gameObject.AddComponent<VRDynamicResolution>();
            gameObject.AddComponent<VRPerformanceLog>();
            gameObject.AddComponent<VRStateLog>();
            gameObject.AddComponent<VRPictureQuality>();
            gameObject.AddComponent<VRWristMenu>();
            gameObject.AddComponent<VRInventoryBag>();
            gameObject.AddComponent<VRHolsters>();
            gameObject.AddComponent<VREnemyHealthBars>();
            gameObject.AddComponent<VRHeldMap>();
            gameObject.AddComponent<VRHorse>();
            gameObject.AddComponent<VRBody>();
            gameObject.AddComponent<VRBodyObstacles>();
            gameObject.AddComponent<VRSheathedWeapon>();
            gameObject.AddComponent<VRSky>();
            gameObject.AddComponent<VRCameraClear>();
            gameObject.AddComponent<VRBillboardFixer>();
            gameObject.AddComponent<VRSpriteThickness>();
            gameObject.AddComponent<VRStaticScenery>();
            gameObject.AddComponent<VRHud>();
            gameObject.AddComponent<VRClassicSprites>();
            gameObject.AddComponent<VRGuiCaptureBegin>();
            gameObject.AddComponent<VRGuiCaptureEnd>();

            DaggerfallPauseOptionsWindow.ExtraButtonText = "VR Settings";
            DaggerfallPauseOptionsWindow.ExtraButtonAction = VRSettingsWindow.Open;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
            StartGameBehaviour.OnNewGame += StartGameBehaviour_OnNewGame;

            IsActive = true;
            ready = true;
        }

        void Update()
        {
            if (!ready)
                return;

            // Floating UI needs DaggerfallUI, which exists in both startup and game scenes
            if (!VRUIPanel.Instance && DaggerfallUI.HasInstance)
                gameObject.AddComponent<VRUIPanel>();

            // Reason: set every frame, as InputManager may not exist yet when the session starts
            if (InputManager.HasInstance)
                InputManager.Instance.BlockJoystickBindings = true;

            BindCamera();
            UpdateGameStart();
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            gameStartPending = true;
        }

        void StartGameBehaviour_OnNewGame()
        {
            gameStartPending = true;
        }

        /// <summary>
        /// Once a loaded or new game is playable: the player is wearing the headset, so their current head height
        /// becomes standing height, and classic mode draws the weapon so Daggerfall's 2D hands show.
        /// </summary>
        void UpdateGameStart()
        {
            if (!gameStartPending || !GameManager.HasInstance || !GameManager.Instance.PlayerObject)
                return;
            // Reason: the save restores weapon and crouch state during loading; acting earlier would be overwritten
            if (SaveLoadManager.Instance.LoadInProgress || GameManager.IsGamePaused)
                return;
            gameStartPending = false;
            rig.Recenter();
            VRClassicMode.ReadyWeapon();
            // Reason: the style is remembered between sessions; say which one this session starts in, in the log
            // and (for classic, which fixes the game screen to the head) to the player
            Debug.LogFormat("DaggerfallVR: play style at game start: {0}", VRClassicMode.Describe());
            if (VRClassicMode.Active && DaggerfallUI.HasInstance)
                DaggerfallUI.AddHUDText("Classic Daggerfall style is on: the game screen stays in front of your face. Hold both thumbsticks down for VR style.", 8f);

            GameManager gm = GameManager.Instance;
            HeadBobber bobber = gm.PlayerObject.GetComponent<HeadBobber>();
            ResetEyeHeight(gm, bobber);
            Debug.LogFormat("DaggerfallVR: standing height set (game eye {0:0.00} m above player centre, head bob rest {1:0.00}, crouching {2})",
                gm.MainCamera.transform.localPosition.y, bobber ? bobber.RestPos.y : -1f, gm.PlayerMotor.IsCrouching);
        }

        /// <summary>
        /// Puts the camera back at Daggerfall's own eye height (top of the standing or crouching capsule).
        /// </summary>
        // Reason: before the rig takes over the camera, Unity's built-in XR tracking lifts it by the headset's height
        // (about 1.1 m) and HeadBobber saves that as its rest height, so the player stood far too tall until a
        // crouch and stand recalculated it.
        static void ResetEyeHeight(GameManager gm, HeadBobber bobber)
        {
            if (!bobber || gm.PlayerMotor.IsRiding || gm.PlayerMotor.IsSwimming || !gm.PlayerController)
                return;
            float y = gm.PlayerController.height / 2f;
            if (gm.PlayerMotor.IsCrouching)
                y -= PlayerHeightChanger.eyeHeight;
            bobber.RestPos = new Vector3(bobber.RestPos.x, y, bobber.RestPos.z);
            Transform cam = gm.MainCamera.transform;
            cam.localPosition = new Vector3(cam.localPosition.x, y, cam.localPosition.z);
        }

        void BindCamera()
        {
            Camera camera = null;
            Transform body = null;
            PlayerMouseLook look = null;

            if (GameManager.HasInstance && GameManager.Instance.MainCamera)
            {
                camera = GameManager.Instance.MainCamera;
                look = GameManager.Instance.PlayerMouseLook;
                if (look)
                    body = look.characterBody ? look.characterBody.transform : GameManager.Instance.PlayerObject.transform;
            }
            else
            {
                camera = Camera.main;
            }

            if (camera != boundCamera || body != boundBody)
            {
                rig.Attach(camera, body, look);
                boundCamera = camera;
                boundBody = body;
            }
        }

        void OnDestroy()
        {
            IsActive = false;
            if (InputManager.HasInstance)
                InputManager.Instance.BlockJoystickBindings = false;
            DaggerfallPauseOptionsWindow.ExtraButtonAction = null;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
            StartGameBehaviour.OnNewGame -= StartGameBehaviour_OnNewGame;
        }
    }
}
