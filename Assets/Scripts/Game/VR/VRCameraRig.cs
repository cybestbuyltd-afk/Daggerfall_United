// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Drives the main camera from the headset.
//                  Body yaw always follows head yaw so all of Daggerfall's facing-based logic
//                  (movement, spells, NPC talk facing) works with where the player looks.
//

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-250)]
    public class VRCameraRig : MonoBehaviour
    {
        const float maxCrouchOffset = 0.7f;
        const float maxRiseOffset = 0.25f;
        const float snapRearmThreshold = 0.35f;
        const float snapFireThreshold = 0.75f;

        Camera cam;
        Transform body;
        PlayerMouseLook mouseLook;

        float rigYaw;
        float lastBodyYawSet;
        bool yawInitialized;
        bool snapArmed = true;
        float turnRate;

        Vector3 baseLocalPosition;
        bool hasBase;
        Vector3 originHeadPosition;
        bool originSet;

        public static VRCameraRig Instance { get; private set; }

        /// <summary>Raised after camera pose is applied (LateUpdate and again before render).</summary>
        public event Action PoseApplied;

        public Camera Camera { get { return cam; } }
        public Quaternion YawRotation { get { return Quaternion.Euler(0, rigYaw, 0); } }
        public float Yaw { get { return rigYaw; } }

        /// <summary>World eye position Daggerfall wants (crouch, swim, ride) before real-world head offset.</summary>
        public Vector3 GameEyePosition { get; private set; }

        /// <summary>Smoothed artificial turn speed in degrees per second, used for comfort vignette.</summary>
        public float TurnRate { get { return turnRate; } }

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            Application.onBeforeRender += OnBeforeRender;
            StartCoroutine(RestoreAfterRender());
        }

        /// <summary>
        /// Puts Daggerfall's own camera position back once the frame has rendered.
        /// </summary>
        // Reason: scripts that start next frame (HeadBobber) save the camera's local position as their
        // standing rest height. Seeing the head-tracking offset there lifted the player until a crouch reset it.
        IEnumerator RestoreAfterRender()
        {
            WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                if (cam && hasBase)
                    cam.transform.localPosition = baseLocalPosition;
                hasBase = false;
            }
        }

        void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
            Detach();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Binds rig to a camera. Body and mouse look are optional (null in the startup scene).
        /// </summary>
        public void Attach(Camera camera, Transform playerBody, PlayerMouseLook look)
        {
            Detach();

            cam = camera;
            body = playerBody;
            mouseLook = look;
            yawInitialized = false;
            originSet = false;
            hasBase = false;

            if (cam)
            {
                // Reason: Unity would otherwise overwrite the camera's local pose with raw HMD pose,
                // losing Daggerfall's eye height, crouch and player yaw.
                XRDevice.DisableAutoXRCameraTracking(cam, true);
                cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);
            }
        }

        public void Detach()
        {
            if (cam)
            {
                if (hasBase)
                    cam.transform.localPosition = baseLocalPosition;
                XRDevice.DisableAutoXRCameraTracking(cam, false);
            }
            BillboardFacing.Disable();
            hasBase = false;
            cam = null;
        }

        /// <summary>
        /// Treats current real-world head position as the neutral standing/sitting position.
        /// </summary>
        public void Recenter()
        {
            originSet = false;
        }

        public Vector3 TrackingToWorldPoint(Vector3 trackingPosition)
        {
            VRDevices devices = VRDevices.Instance;
            if (!cam || devices == null)
                return trackingPosition;
            return cam.transform.position + YawRotation * (trackingPosition - devices.HeadPosition);
        }

        public Quaternion TrackingToWorldRotation(Quaternion trackingRotation)
        {
            return YawRotation * trackingRotation;
        }

        /// <summary>How far the real head has walked from the body's centre, in world space (horizontal only).</summary>
        public bool TryGetHeadWalk(out Vector3 worldOffset)
        {
            worldOffset = Vector3.zero;
            VRDevices devices = VRDevices.Instance;
            if (!cam || !originSet || devices == null || !devices.HeadValid)
                return false;
            Vector3 delta = devices.HeadPosition - originHeadPosition;
            worldOffset = YawRotation * new Vector3(delta.x, 0f, delta.z);
            return true;
        }

        /// <summary>The body has followed the head by worldMove (roomscale), so that much no longer counts as lean.</summary>
        public void BodyFollowedHead(Vector3 worldMove)
        {
            if (!originSet)
                return;
            Vector3 tracking = Quaternion.Inverse(YawRotation) * worldMove;
            originHeadPosition += new Vector3(tracking.x, 0f, tracking.z);
        }

        void Update()
        {
            // Restore Daggerfall's own camera position so head bob, crouch and death scripts see their values
            if (cam && hasBase)
                cam.transform.localPosition = baseLocalPosition;
            hasBase = false;
        }

        void LateUpdate()
        {
            VRDevices devices = VRDevices.Instance;
            if (!cam || devices == null || !devices.HeadValid)
                return;

            baseLocalPosition = cam.transform.localPosition;
            hasBase = true;

            float headYaw = HeadingOf(devices.HeadRotation);
            float yawBefore = rigYaw;

            if (!yawInitialized)
            {
                float startYaw = mouseLook ? mouseLook.Yaw : cam.transform.eulerAngles.y;
                rigYaw = startYaw - headYaw;
                lastBodyYawSet = startYaw;
                yawInitialized = true;
            }
            else if (mouseLook)
            {
                // Picks up mouse/gamepad turning and any game-initiated facing changes (teleports, doors)
                rigYaw += Mathf.DeltaAngle(lastBodyYawSet, mouseLook.Yaw);
            }

            ApplyControllerTurn(devices);

            float frameTurn = Mathf.Abs(Mathf.DeltaAngle(yawBefore, rigYaw));
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            turnRate = Mathf.Lerp(turnRate, frameTurn / dt, 0.25f);

            if (mouseLook)
            {
                float pitch = NormalizeAngle(devices.HeadRotation.eulerAngles.x);
                mouseLook.SetFacing(rigYaw + headYaw, pitch);
                lastBodyYawSet = mouseLook.Yaw;
            }

            if (body)
                body.rotation = Quaternion.Euler(0, rigYaw + headYaw, 0);

            ApplyCameraPose(devices);
        }

        void OnBeforeRender()
        {
            VRDevices devices = VRDevices.Instance;
            if (!cam || !hasBase || devices == null)
                return;

            devices.PollHead();
            if (devices.HeadValid)
                ApplyCameraPose(devices);
        }

        void ApplyControllerTurn(VRDevices devices)
        {
            VRHand hand = devices.MainHand;
            if (!hand.Valid || IsTurnBlocked())
            {
                snapArmed = true;
                return;
            }

            float x = hand.Stick.x;
            VRConfig config = VRSession.Config;
            bool snap = config.SnapTurn && !(VRClassicMode.Active && config.ClassicSmoothTurn);
            if (snap)
            {
                if (snapArmed && Mathf.Abs(x) > snapFireThreshold)
                {
                    rigYaw += Mathf.Sign(x) * config.SnapTurnAngle;
                    snapArmed = false;
                }
                else if (Mathf.Abs(x) < snapRearmThreshold)
                {
                    snapArmed = true;
                }
            }
            else if (Mathf.Abs(x) > config.StickDeadzone)
            {
                rigYaw += x * config.SmoothTurnSpeed * Time.unscaledDeltaTime;
            }
        }

        bool IsTurnBlocked()
        {
            return GameManager.HasInstance && (GameManager.IsGamePaused || GameManager.Instance.PlayerMouseLook == null);
        }

        void ApplyCameraPose(VRDevices devices)
        {
            Quaternion yaw = YawRotation;
            cam.transform.rotation = yaw * devices.HeadRotation;

            if (!originSet)
            {
                originHeadPosition = devices.HeadPosition;
                originSet = true;
            }

            // Real-world lean/crouch on top of Daggerfall's eye position, clamped so the head can't pass through walls
            Vector3 delta = devices.HeadPosition - originHeadPosition;
            Vector2 horizontal = Vector2.ClampMagnitude(new Vector2(delta.x, delta.z), VRSession.Config.MaxHeadOffset);
            delta = new Vector3(horizontal.x, Mathf.Clamp(delta.y, -maxCrouchOffset, maxRiseOffset), horizontal.y);

            Vector3 worldDelta = yaw * delta;
            Transform parent = cam.transform.parent;
            GameEyePosition = parent ? parent.TransformPoint(baseLocalPosition) : baseLocalPosition;
            Vector3 localDelta = parent ? parent.InverseTransformVector(worldDelta) : worldDelta;
            cam.transform.localPosition = baseLocalPosition + localDelta;

            // Reason: sprites matching camera facing spin whenever the head turns; in VR they face the head position
            BillboardFacing.SetCameraPosition(cam.transform.position);
            BillboardFacing.RecordCameraForward(cam.transform.forward);

            PoseApplied?.Invoke();
        }

        /// <summary>
        /// Compass heading of a rotation that stays stable when looking straight up or down.
        /// </summary>
        public static float HeadingOf(Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            // Reason: Euler yaw flips near +-90 pitch; the chin/crown vector points forward there instead
            if (Mathf.Abs(forward.y) > 0.9f)
                forward = rotation * (forward.y > 0 ? Vector3.down : Vector3.up);
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f)
                angle -= 360f;
            else if (angle < -180f)
                angle += 360f;
            return angle;
        }
    }
}
