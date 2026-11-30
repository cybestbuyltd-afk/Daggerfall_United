// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           VR HUD replacing Daggerfall's tiny corner widgets: a strip compass fixed at the top centre of
//                  the view and health / magicka / fatigue (and breath) bars at the bottom centre, or set into
//                  plates on the forearms: bars on the left, compass on the right. Classic mode keeps the original
//                  widgets. Fades back when everything is full and steady; flashes when health runs low.
//

using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-90)]
    public class VRHud : MonoBehaviour
    {
        const float designDistance = 1.5f;      // Element sizes are in metres at this distance
        const float idleFadeDelay = 4f;
        const float idleAlpha = 0.4f;
        const float lowHealth = 0.25f;
        static readonly Color healthColor = new Color(0.8f, 0.13f, 0.1f, 1f);
        static readonly Color magickaColor = new Color(0.22f, 0.4f, 0.9f, 1f);
        static readonly Color fatigueColor = new Color(0.28f, 0.68f, 0.24f, 1f);
        static readonly Color breathColor = new Color(0.4f, 0.8f, 0.95f, 1f);

        const float wristScale = 0.3f;          // Wrist HUD is read from about 0.45 m
        static readonly Vector3 wristOffset = new Vector3(0f, 0.06f, -0.12f);   // Above the wrist, behind the controller

        // Bars on the left forearm, compass on the right: distance from the wrist toward the elbow, and above the
        // arm's axis (metres)
        const float bracerAboveAxis = 0.05f;
        const float compassBracerScale = 0.6f;  // The compass strip is wide; this keeps it within the forearm

        // Bar slots: side by side when fixed in view, stacked on the wrist or on the bracer plate
        static readonly Vector2[] viewSlots = { new Vector2(0, 0), new Vector2(-0.27f, 0), new Vector2(0.27f, 0), new Vector2(0, 0.062f) };
        static readonly Vector2[] wristSlots = { new Vector2(0, 0.1f), new Vector2(0, 0.05f), new Vector2(0, 0f), new Vector2(0, 0.15f) };
        static readonly Vector2[] bracerSlots = { new Vector2(0, 0.045f), new Vector2(0, 0f), new Vector2(0, -0.045f), new Vector2(0, 0.09f) };
        static readonly Vector2 plateSize = new Vector2(0.32f, 0.14f);

        Transform root;
        Transform compassRoot;
        Transform barsRoot;
        readonly Transform[] slots = new Transform[4];
        VRHudCompass compass;
        VRHudBar health;
        VRHudBar magicka;
        VRHudBar fatigue;
        VRHudBar breath;
        VRHudPlate barsPlate;
        VRHudPlate compassPlate;
        bool barsMounted;
        bool compassMounted;

        int lastHealth = -1, lastMagicka = -1, lastFatigue = -1;
        float lastChangeTime;
        float alpha;
        bool largeHudOverridden;
        bool savedLargeHud;
        Quaternion followRotation;
        bool following;
        int followFrame = -1;

        void Awake()
        {
            root = new GameObject("VR HUD").transform;
            root.SetParent(transform, false);
            compassRoot = new GameObject("VR HUD Compass").transform;
            compassRoot.SetParent(root, false);
            barsRoot = new GameObject("VR HUD Stats").transform;
            barsRoot.SetParent(root, false);

            compass = new VRHudCompass(compassRoot);
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new GameObject("VR HUD Slot").transform;
                slots[i].SetParent(barsRoot, false);
            }
            health = new VRHudBar("Health", slots[0], Vector2.zero, new Vector2(0.26f, 0.02f), healthColor);
            magicka = new VRHudBar("Magicka", slots[1], Vector2.zero, new Vector2(0.2f, 0.016f), magickaColor);
            fatigue = new VRHudBar("Fatigue", slots[2], Vector2.zero, new Vector2(0.2f, 0.016f), fatigueColor);
            breath = new VRHudBar("Breath", slots[3], Vector2.zero, new Vector2(0.18f, 0.012f), breathColor);

            // Plates the bars and compass are set into when worn on the forearms
            barsPlate = new VRHudPlate("Bars Plate", barsRoot, Vector2.zero, plateSize);
            compassPlate = new VRHudPlate("Compass Plate", compassRoot, VRHudCompass.Centre, VRHudCompass.Size);
            root.gameObject.SetActive(false);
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
            ShowDaggerfallWidgets(true);
            root.gameObject.SetActive(false);
        }

        void OnApplicationQuit()
        {
            // Reason: restore before Daggerfall persists settings on shutdown
            ShowDaggerfallWidgets(true);
        }

        void LateUpdate()
        {
            VRConfig config = VRSession.Config;
            GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
            bool inGame = gm && gm.PlayerObject && gm.PlayerEntity != null && DaggerfallUI.HasInstance;
            // Classic mode keeps Daggerfall's own vitals and compass in the screen corners, like the flat game
            bool vrHud = config.StatsHud && !VRClassicMode.Active;
            ShowDaggerfallWidgets(!(vrHud && inGame));

            bool show = vrHud && inGame && !VRUIPanel.IsMenuMode && VRCameraRig.Instance && VRCameraRig.Instance.Camera;
            if (root.gameObject.activeSelf != show)
                root.gameObject.SetActive(show);
            if (!show)
            {
                alpha = 0f;
                following = false;
                return;
            }

            PlayerEntity player = gm.PlayerEntity;
            float dt = Time.unscaledDeltaTime;
            int fatigueNow = player.CurrentFatigue / DaggerfallEntity.FatigueMultiplier;
            int fatigueMax = player.MaxFatigue / DaggerfallEntity.FatigueMultiplier;
            if (player.CurrentHealth != lastHealth || player.CurrentMagicka != lastMagicka || fatigueNow != lastFatigue)
            {
                lastHealth = player.CurrentHealth;
                lastMagicka = player.CurrentMagicka;
                lastFatigue = fatigueNow;
                lastChangeTime = Time.unscaledTime;
            }

            float healthFraction = player.MaxHealth > 0 ? player.CurrentHealth / (float)player.MaxHealth : 1f;
            bool low = healthFraction < lowHealth;
            bool full = player.CurrentHealth >= player.MaxHealth && player.CurrentMagicka >= player.MaxMagicka && fatigueNow >= fatigueMax;
            bool idle = config.HudAutoFade && full && Time.unscaledTime - lastChangeTime > idleFadeDelay;
            float targetAlpha = Mathf.Clamp01(config.HudOpacity) * (idle ? idleAlpha : 1f);
            alpha = Mathf.MoveTowards(alpha, targetAlpha, dt * 2.5f);
            float pulse = low ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f) : 0f;

            health.Update(player.CurrentHealth, player.MaxHealth, alpha, pulse, dt);
            magicka.Update(player.CurrentMagicka, player.MaxMagicka, alpha, 0f, dt);
            fatigue.Update(fatigueNow, fatigueMax, alpha, 0f, dt);

            bool underwater = player.CurrentBreath < player.MaxBreath || (gm.PlayerEnterExit && gm.PlayerEnterExit.IsPlayerSubmerged);
            breath.SetActive(underwater);
            if (underwater)
                breath.Update(player.CurrentBreath, player.MaxBreath, alpha, 0f, dt);

            Transform head = VRCameraRig.Instance.Camera.transform;
            DaggerfallHUD hud = DaggerfallUI.Instance.DaggerfallHUD;
            compass.Update(head.eulerAngles.y, gm.PlayerObject.transform.position, hud != null ? hud.HUDCompass.RegisteredDetectors : null, Mathf.Max(alpha, Mathf.Clamp01(config.HudOpacity) * 0.75f));
        }

        /// <summary>
        /// Places the HUD after every head and hand pose (including the late pose just before rendering):
        /// fixed in view, or the bars on the left wrist and the compass on the right wrist.
        /// </summary>
        void FollowHead()
        {
            VRCameraRig rig = VRCameraRig.Instance;
            if (!root.gameObject.activeSelf || !rig || !rig.Camera)
                return;
            VRConfig config = VRSession.Config;
            Transform head = rig.Camera.transform;
            root.SetPositionAndRotation(head.position, config.HudHeadLocked ? head.rotation : LazyRotation(head, config));
            if (config.HudPlacement == VRConfig.HudOnWrists && PlaceOnWrists(config, head))
                return;

            SetBarsMounted(false);
            SetCompassMounted(false);
            SetSlots(viewSlots);
            float distance = Mathf.Max(0.5f, config.StatsHudDistance);
            float scale = distance / designDistance * Mathf.Clamp(config.StatsHudScale, 0.5f, 2f);
            compassRoot.localPosition = new Vector3(0, Mathf.Tan(config.CompassElevation * Mathf.Deg2Rad) * distance, distance);
            compassRoot.localRotation = Quaternion.identity;
            compassRoot.localScale = Vector3.one * scale;
            barsRoot.localPosition = new Vector3(0, Mathf.Tan(config.StatsElevation * Mathf.Deg2Rad) * distance, distance);
            barsRoot.localRotation = Quaternion.identity;
            barsRoot.localScale = Vector3.one * scale;
        }

        /// <summary>Head direction without roll, eased so the HUD trails behind head turns instead of being fixed in view.</summary>
        Quaternion LazyRotation(Transform head, VRConfig config)
        {
            Vector3 forward = head.forward;
            Quaternion target = Mathf.Abs(forward.y) < 0.99f ? Quaternion.LookRotation(forward, Vector3.up) : head.rotation;
            if (!following)
            {
                followRotation = target;
                following = true;
            }
            // Reason: FollowHead runs for every pose applied in a frame, but the easing must step once per frame
            else if (followFrame != Time.frameCount)
            {
                followFrame = Time.frameCount;
                float t = 1f - Mathf.Exp(-config.HudFollowSpeed * Time.unscaledDeltaTime);
                followRotation = Quaternion.Slerp(followRotation, target, t);
            }
            return followRotation;
        }

        bool PlaceOnWrists(VRConfig config, Transform head)
        {
            VRHands hands = VRHands.Instance;
            if (!hands)
                return false;
            Transform left = config.LeftHanded ? hands.MainAnchor : hands.OffAnchor;
            if (!left.gameObject.activeInHierarchy)
                return false;

            float scale = wristScale * Mathf.Clamp(config.StatsHudScale, 0.5f, 2f);
            // Left wrist is the main hand for left-handed players
            // Reason: bars fill from the elbow toward the hand; the compass reads left to right as the raised right
            // forearm lies across the view (hand on the left), so its strip runs from the hand toward the elbow
            // Reason: the bars live on the left wrist, so the compass is worn on that same forearm
            bool barsOnArm = MountOnBracer(true, config.LeftHanded, barsRoot, head, scale, true, 0.07f);
            SetBarsMounted(barsOnArm);
            if (!barsOnArm)
            {
                // No hand model to wear it (hands hidden): float above the controller instead
                SetSlots(wristSlots);
                PlaceOnWrist(barsRoot, left, head, scale, wristOffset);
            }
            else
            {
                SetSlots(bracerSlots);
            }

            bool compassOnArm = MountOnBracer(true, config.LeftHanded, compassRoot, head, scale * compassBracerScale, true, 0.2f);
            SetCompassMounted(compassOnArm);
            if (!compassOnArm)
                PlaceOnWrist(compassRoot, left, head, scale * 0.8f, wristOffset + new Vector3(0f, 0.08f, 0f));
            return true;
        }

        /// <summary>
        /// Lays a HUD element on a forearm, just behind the gauntlet cuff, like a display built into the armour.
        /// It runs along the visible forearm, toward the hand or toward the elbow.
        /// </summary>
        static bool MountOnBracer(bool left, bool isMainHand, Transform element, Transform head, float scale, bool towardHand, float alongArm)
        {
            // Follow the body's forearm, so the plate lines up with the arm that is drawn; the hand's cuff is only
            // used when the body is hidden
            Vector3 elbow, wrist, toElbow;
            float bodyScale;
            VRBody body = VRBody.Instance;
            if (body && body.TryGetForearm(left, out elbow, out wrist, out bodyScale))
            {
                toElbow = elbow - wrist;
                if (toElbow.sqrMagnitude < 1e-6f)
                    return false;
                toElbow.Normalize();
            }
            else
            {
                Vector3 backOfHand;
                VRWeaponModels models = VRWeaponModels.Instance;
                if (!models || !models.TryGetWrist(isMainHand, out wrist, out toElbow, out backOfHand))
                    return false;
                bodyScale = 1f;
            }

            // Reason: a plate fixed to one side went edge-on and hid behind the arm whenever the wrist turned, so it
            // slides round the forearm to the side facing the eyes, staying readable while it stays on the arm
            Vector3 centre = wrist + toElbow * alongArm * bodyScale;
            Vector3 facing = Vector3.ProjectOnPlane(head.position - centre, toElbow);
            if (facing.sqrMagnitude < 1e-6f)
                return false;
            facing.Normalize();

            // The quads face -Z toward the viewer; "up" lies across the arm, chosen so +X runs the requested way
            Vector3 up = towardHand ? Vector3.Cross(facing, toElbow) : Vector3.Cross(toElbow, facing);
            element.SetPositionAndRotation(centre + facing * bracerAboveAxis * bodyScale, Quaternion.LookRotation(-facing, up));
            element.localScale = Vector3.one * scale;
            return true;
        }

        void SetBarsMounted(bool value)
        {
            if (barsMounted == value)
                return;
            barsMounted = value;
            barsPlate.SetActive(value);
            foreach (VRHudBar bar in new[] { health, magicka, fatigue, breath })
                bar.SetMounted(value);
        }

        void SetCompassMounted(bool value)
        {
            if (compassMounted == value)
                return;
            compassMounted = value;
            compassPlate.SetActive(value);
            compass.SetMounted(value);
        }

        static void PlaceOnWrist(Transform element, Transform hand, Transform head, float scale, Vector3 offset)
        {
            Vector3 position = hand.position + hand.rotation * offset;
            // Reason: turned toward the eyes so it stays readable however the wrist is rotated
            element.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position, head.up));
            element.localScale = Vector3.one * scale;
        }

        void SetSlots(Vector2[] positions)
        {
            for (int i = 0; i < slots.Length; i++)
                slots[i].localPosition = positions[i];
        }

        /// <summary>Hides Daggerfall's own vitals, compass and breath bar while this HUD replaces them.</summary>
        void ShowDaggerfallWidgets(bool visible)
        {
            // Reason: set every frame because the game recreates its HUD when loading
            DaggerfallHUD hud = DaggerfallUI.HasInstance ? DaggerfallUI.Instance.DaggerfallHUD : null;
            if (hud != null)
            {
                hud.ShowVitals = visible;
                hud.ShowCompass = visible;
                hud.ShowBreathBar = visible;
                // Reason: a headset's screen corners sit at the edge of sight, so the compass moves to the bottom centre
                hud.CenterCompass = VRSession.IsActive;
            }

            // Reason: the large HUD forces its own vitals and compass along the bottom edge, outside comfortable view
            SettingsManager settings = DaggerfallUnity.Settings;
            if (!visible && settings.LargeHUD)
            {
                savedLargeHud = true;
                largeHudOverridden = true;
                settings.LargeHUD = false;
            }
            else if (visible && largeHudOverridden)
            {
                settings.LargeHUD = savedLargeHud;
                largeHudOverridden = false;
            }
        }
    }
}
