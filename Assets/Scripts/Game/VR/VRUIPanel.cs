// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Shows Daggerfall's whole UI on a floating panel.
//                  DaggerfallUI already supports drawing into a custom render target; this feeds that
//                  texture to a world-space quad and turns laser hits into mouse positions.
//

using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-150)]
    public class VRUIPanel : MonoBehaviour
    {
        const float menuEyeDrop = 0.15f;
        const float menuGapGrace = 0.5f;            // A menu reopened this soon (one window replacing another) keeps its place
        const float cursorSize = 0.02f;
        const float defaultHudDistance = 1.8f;      // HudWidth is the VR-mode screen's width at this distance

        UserInterfaceRenderTarget renderTarget;
        DaggerfallUI boundUI;
        Transform panel;
        Material panelMaterial;
        GameObject backing;
        Material backingMaterial;
        Transform cursor;
        GameObject overlay;
        Material overlayMaterial;
        RenderTexture overlayTexture;
        bool overlayDirty;
        bool wasMenuMode;
        bool placed;
        bool pointerOnPanel;
        Vector3 pointerHit;
        Vector3 menuPosition;
        Quaternion menuRotation = Quaternion.identity;
        bool menuPlaced;
        float menuLastShown = -10f;

        public static VRUIPanel Instance { get; private set; }

        static GameObject player;
        static int playerSearchFrame = -1;

        // Reason: GameManager.PlayerObject throws (and logs a stack trace) when there is no player, as on the
        // startup screen; this check is made many times a frame, so it must stay silent and cheap
        static bool PlayerExists()
        {
            if (player)
                return true;
            if (playerSearchFrame != Time.frameCount)
            {
                playerSearchFrame = Time.frameCount;
                player = GameObject.FindWithTag("Player");
            }
            return player;
        }

        /// <summary>
        /// True when a menu or dialog is open (or no game world exists yet) and the laser drives the UI.
        /// </summary>
        public static bool IsMenuMode
        {
            get
            {
                if (!GameManager.HasInstance || !PlayerExists())
                    return true;
                if (GameManager.IsGamePaused)
                    return true;
                if (!DaggerfallUI.HasInstance)
                    return false;
                IUserInterfaceWindow top = DaggerfallUI.Instance.UserInterfaceManager.TopWindow;
                return top != null && top != DaggerfallUI.Instance.DaggerfallHUD;
            }
        }

        /// <summary>
        /// True while the top window lets the game keep running, like Travel Options' travel bar. The base game has
        /// no such window; mods use them as small bars over the moving world, so they are shown like the HUD.
        /// </summary>
        public static bool IsOverlayWindow
        {
            get
            {
                if (!GameManager.HasInstance || GameManager.IsGamePaused || !DaggerfallUI.HasInstance || !PlayerExists())
                    return false;
                IUserInterfaceWindow top = DaggerfallUI.Instance.UserInterfaceManager.TopWindow;
                return top != null && top != DaggerfallUI.Instance.DaggerfallHUD && !top.PauseWhileOpen;
            }
        }

        /// <summary>Whether the game screen moves rigidly with the head; classic and VR mode each have their own option.</summary>
        static bool HudHeadLocked
        {
            get { return VRClassicMode.Active ? VRSession.Config.ClassicHeadLocked : VRSession.Config.HudHeadLocked; }
        }

        public bool PointerOnPanel { get { return pointerOnPanel; } }
        /// <summary>The UI quad; local x and y run from -0.5 to 0.5 across the game screen.</summary>
        public Transform Panel { get { return panel; } }
        public Vector3 PointerHit { get { return pointerHit; } }
        void Awake()
        {
            Instance = this;

            panelMaterial = VRMaterials.CreateOverlay(Color.white, null, 0);
            panel = VRMaterials.CreateQuad("VR UI Panel", transform, panelMaterial).transform;

            backingMaterial = VRMaterials.CreateOverlay(new Color(0, 0, 0, 0.55f), null, -1);
            backing = VRMaterials.CreateQuad("VR UI Backing", panel, backingMaterial);
            backing.transform.localPosition = new Vector3(0, 0, 0.002f);
            backing.transform.localScale = new Vector3(1.04f, 1.04f, 1);

            // Weapon sprite, spell hands and horse drawn by the base game, just behind the HUD like on a monitor
            overlayMaterial = VRMaterials.CreateOverlay(Color.white, null, -1);
            overlay = VRMaterials.CreateQuad("VR Screen Overlay", panel, overlayMaterial);
            overlay.transform.localPosition = new Vector3(0, 0, 0.001f);

            Material cursorMaterial = VRMaterials.CreateOverlay(new Color(1f, 0.85f, 0.3f, 1f), VRMaterials.CreateRadialTexture(32, 0.5f, 1f, true), 2);
            cursor = VRMaterials.CreateQuad("VR UI Cursor", transform, cursorMaterial).transform;
            cursor.localScale = Vector3.one * cursorSize;

            renderTarget = gameObject.AddComponent<UserInterfaceRenderTarget>();
            renderTarget.CustomWidth = Screen.width;
            renderTarget.CustomHeight = Screen.height;
        }

        void OnEnable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied += FollowHead;
        }

        void OnDisable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied -= FollowHead;
            Unbind();
            if (InputManager.HasInstance)
                InputManager.Instance.ExternalMousePosition = null;
            ScreenOverlayTarget.Target = null;
            ScreenOverlayTarget.RedirectWeapons = false;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (overlayTexture)
                overlayTexture.Release();
        }

        void Update()
        {
            // Keep render target matched to screen: Unity GUI maps screen coordinates onto the whole target
            renderTarget.CustomWidth = Mathf.Max(Screen.width, 1);
            renderTarget.CustomHeight = Mathf.Max(Screen.height, 1);
            Bind();
            UpdateOverlayTexture();
        }

        void UpdateOverlayTexture()
        {
            int width = Mathf.Max(Screen.width, 1);
            int height = Mathf.Max(Screen.height, 1);
            if (!overlayTexture || overlayTexture.width != width || overlayTexture.height != height)
            {
                if (overlayTexture)
                    overlayTexture.Release();
                overlayTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "VR Screen Overlay" };
                overlayTexture.Create();
                overlayMaterial.mainTexture = overlayTexture;
                overlayDirty = true;
            }
            ScreenOverlayTarget.Target = overlayTexture;
            VRClassicMode.Apply();

            // Reason: overlays only clear the texture when they draw, so clear it once after they all stop
            if (ScreenOverlayTarget.LastDrawFrame >= Time.frameCount - 1)
            {
                overlayDirty = true;
            }
            else if (overlayDirty)
            {
                ScreenOverlayTarget.Clear();
                overlayDirty = false;
            }
        }

        void LateUpdate()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera || !boundUI)
            {
                SetVisible(false);
                return;
            }

            panelMaterial.mainTexture = renderTarget.TargetTexture;
            panelMaterial.SetFloat("_FlipY", VRSession.Config.FlipPanelY ? 1f : 0f);

            bool menuMode = IsMenuMode;
            // Reason: immersive play already has the wrist HUD. The full game screen stayed in front of the
            // eyes as a faded window. It comes back for menus and for popup lines (hits, "you cannot rest").
            bool immersiveHud = VRSession.Config.StatsHud && !VRClassicMode.Active && !menuMode;
            bool popup = immersiveHud && boundUI.DaggerfallHUD != null && boundUI.DaggerfallHUD.PopupText.HasText;
            SetVisible(!immersiveHud || popup);
            // Immersive mode aims with the laser, so a crosshair would mislead; classic mode follows the game's own
            // crosshair option, exactly like the flat game
            if (boundUI.DaggerfallHUD != null)
                boundUI.DaggerfallHUD.ShowCrosshair = VRClassicMode.Active && DaggerfallUnity.Settings.Crosshair;

            // Clicking either thumbstick brings a menu left behind back in front (bindings are paused in menus)
            VRDevices devices = VRDevices.Instance;
            if (menuMode && devices != null && (devices.MainHand.Down(VRButton.StickClick) || devices.OffHand.Down(VRButton.StickClick)))
                placed = false;
            // Reason: a non-pausing bar (Travel Options' travel controls) left fixed in the world was soon left behind by
            // the moving player and kept jumping back, and its dark backing dimmed the whole view for the entire trip;
            // it is placed like the HUD instead, while the laser still drives it below
            bool menuPanel = menuMode && !IsOverlayWindow;
            PlacePanel(rig.Camera.transform, menuPanel);
            backing.SetActive(menuPanel);
            overlayMaterial.SetFloat("_FlipY", VRSession.Config.FlipPanelY ? 1f : 0f);
            if (overlay.activeSelf == menuMode)
                overlay.SetActive(!menuMode);
            panelMaterial.color = new Color(1, 1, 1, menuMode ? 1f : VRSession.Config.HudOpacity);
            wasMenuMode = menuPanel;

            UpdatePointer(menuMode);
        }

        /// <summary>
        /// Re-attaches a head-locked HUD to the latest head pose, including the late pose applied just before rendering.
        /// </summary>
        void FollowHead()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (wasMenuMode || !placed || !HudHeadLocked || !rig || !rig.Camera)
                return;

            Transform head = rig.Camera.transform;
            panel.SetPositionAndRotation(head.position + head.forward * VRSession.Config.HudDistance, head.rotation);
        }

        void Bind()
        {
            if (!DaggerfallUI.HasInstance)
                return;

            DaggerfallUI ui = DaggerfallUI.Instance;
            if (ui != boundUI)
            {
                Unbind();
                boundUI = ui;
                placed = false;
            }

            if (ui.CustomRenderTarget != renderTarget)
                ui.CustomRenderTarget = renderTarget;
        }

        void Unbind()
        {
            if (boundUI && boundUI.CustomRenderTarget == renderTarget)
                boundUI.CustomRenderTarget = null;
            boundUI = null;
        }

        void SetVisible(bool visible)
        {
            if (panel.gameObject.activeSelf != visible)
                panel.gameObject.SetActive(visible);
            if (!visible && cursor.gameObject.activeSelf)
                cursor.gameObject.SetActive(false);
        }

        /// <summary>
        /// Width that makes the classic screen fill the given share of the headset's view, like the flat game
        /// fills a monitor: as large as fits both the eye's horizontal and vertical field of view.
        /// </summary>
        // Reason: a fixed 2 m screen covered only about a third of a modern headset's view, so the 2D weapon
        // and spell hands at its bottom edge looked small and distant
        static float ClassicScreenWidth(float distance, float heightPerWidth, float fill)
        {
            Camera eye = VRCameraRig.Instance ? VRCameraRig.Instance.Camera : null;
            float verticalFov = eye ? eye.fieldOfView : 90f;
            float eyeAspect = eye ? eye.aspect : 1f;
            // Guard against unset or odd values reported before the headset is fully running
            if (verticalFov < 40f || verticalFov > 150f)
                verticalFov = 90f;
            if (eyeAspect < 0.5f || eyeAspect > 2f)
                eyeAspect = 1f;

            float halfVertical = verticalFov * 0.5f * Mathf.Deg2Rad;
            float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * eyeAspect);
            fill = Mathf.Clamp(fill, 0.3f, 1f);
            float maxWidth = 2f * distance * Mathf.Tan(halfHorizontal * fill);
            float maxHeight = 2f * distance * Mathf.Tan(halfVertical * fill);
            return Mathf.Min(maxWidth, maxHeight / Mathf.Max(heightPerWidth, 0.01f));
        }

        void PlacePanel(Transform head, bool menuMode)
        {
            VRConfig config = VRSession.Config;
            float aspect = (float)Mathf.Max(Screen.height, 1) / Mathf.Max(Screen.width, 1);
            float width = menuMode ? config.MenuWidth : config.HudWidth;
            float distance = menuMode ? config.MenuDistance : config.HudDistance;
            if (!menuMode && VRClassicMode.Active && config.ClassicScreenFill > 0f)
                width = ClassicScreenWidth(distance, aspect, config.ClassicScreenFill);
            else if (!menuMode)
                // Reason: the distance is shared with the classic screen; scaling the width with it keeps the VR-mode
                // screen the same size in view, so its corner vitals and compass don't drift out of sight up close
                width *= distance / defaultHudDistance;
            panel.localScale = new Vector3(width, width * aspect, 1);

            Vector3 flatForward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f)
                flatForward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            flatForward.Normalize();

            if (menuMode)
            {
                // Reason: menus stay fixed in the world however the head turns, like a real window; they are
                // placed in front when opened, after Recenter, or if the player has walked far away from them.
                // Daggerfall often closes one window and opens the next a frame or two later; that gap is not a
                // new menu, or the panel would jump to wherever the head happened to look
                bool reopened = !wasMenuMode && Time.unscaledTime - menuLastShown > menuGapGrace;
                bool far = menuPlaced && (menuPosition - head.position).magnitude > distance * 3f;
                string reason = !menuPlaced || !placed ? "recentred" : reopened ? "opened" : far ? "walked away" : null;
                if (reason != null)
                {
                    menuPosition = head.position + flatForward * distance + Vector3.down * menuEyeDrop;
                    menuRotation = Quaternion.LookRotation(menuPosition - head.position);
                    menuPlaced = true;
                    placed = true;
                    LogPlacement(reason);
                }
                panel.SetPositionAndRotation(menuPosition, menuRotation);
                menuLastShown = Time.unscaledTime;
            }
            else
            {
                Vector3 target = head.position + head.forward * distance;
                if (HudHeadLocked)
                {
                    // Reason: a lagging HUD makes the compass and vitals swim across the view while turning
                    panel.SetPositionAndRotation(target, head.rotation);
                    placed = true;
                    return;
                }

                // Optional lazy follow
                Quaternion targetRotation = Quaternion.LookRotation(target - head.position, Vector3.up);
                if (!placed || wasMenuMode)
                {
                    panel.SetPositionAndRotation(target, targetRotation);
                    placed = true;
                }
                else
                {
                    float t = 1f - Mathf.Exp(-config.HudFollowSpeed * Time.unscaledDeltaTime);
                    panel.SetPositionAndRotation(Vector3.Lerp(panel.position, target, t), Quaternion.Slerp(panel.rotation, targetRotation, t));
                }
            }
        }

        static void LogPlacement(string reason)
        {
            IUserInterfaceWindow top = DaggerfallUI.HasInstance ? DaggerfallUI.Instance.UserInterfaceManager.TopWindow : null;
            Debug.LogFormat("DaggerfallVR: menu placed in front of you ({0}: {1})", reason, top != null ? top.GetType().Name : "no window");
        }

        void UpdatePointer(bool menuMode)
        {
            InputManager input = InputManager.HasInstance ? InputManager.Instance : null;
            pointerOnPanel = false;

            VRHands hands = VRHands.Instance;
            if (menuMode && hands && hands.MainValid)
            {
                Ray ray = hands.MainPointer;
                Plane plane = new Plane(-panel.forward, panel.position);
                float enter;
                if (plane.Raycast(ray, out enter) && enter > 0)
                {
                    Vector3 hit = ray.GetPoint(enter);
                    Vector3 local = panel.InverseTransformPoint(hit);
                    float u = local.x + 0.5f;
                    float v = local.y + 0.5f;
                    if (u >= 0 && u <= 1 && v >= 0 && v <= 1)
                    {
                        pointerOnPanel = true;
                        pointerHit = hit;
                        if (VRSession.Config.FlipPanelY)
                            v = 1 - v;
                        if (input)
                            input.ExternalMousePosition = new Vector3(u * Screen.width, v * Screen.height, 0);
                    }
                }
            }

            if (input)
            {
                if (!menuMode)
                    input.ExternalMousePosition = null;
                else if (!pointerOnPanel)
                    input.ExternalMousePosition = new Vector3(-10000, -10000, 0);
            }

            cursor.gameObject.SetActive(pointerOnPanel);
            if (pointerOnPanel)
                cursor.SetPositionAndRotation(pointerHit - panel.forward * 0.003f, panel.rotation);
        }

        /// <summary>
        /// Takes the laser off the menu for this frame, for 3D controls in front of it (the virtual keyboard).
        /// </summary>
        public void ReleasePointer()
        {
            pointerOnPanel = false;
            cursor.gameObject.SetActive(false);
            if (InputManager.HasInstance)
                InputManager.Instance.ExternalMousePosition = new Vector3(-10000, -10000, 0);
        }
    }
}
