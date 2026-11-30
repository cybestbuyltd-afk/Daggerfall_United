// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Polls headset and motion controllers through UnityEngine.XR.InputDevices.
//                  Works with the legacy built-in OpenVR (SteamVR) backend of Unity 2019.4.
//

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace DaggerfallWorkshop.Game.VR
{
    public enum VRButton
    {
        Trigger,
        Grip,
        Primary,        // A / X
        Secondary,      // B / Y
        Menu,
        StickClick,
    }

    /// <summary>
    /// Tracking-space state of one motion controller with per-frame button edges.
    /// </summary>
    public class VRHand
    {
        const int buttonCount = 6;
        const float pressThreshold = 0.55f;
        const float releaseThreshold = 0.35f;

        readonly XRNode node;
        readonly bool[] held = new bool[buttonCount];
        readonly bool[] previous = new bool[buttonCount];
        readonly float[] heldSince = new float[buttonCount];
        Vector3 lastPosition;
        bool hadPosition;
        string loggedName;

        public InputDevice Device { get; private set; }
        public bool Valid { get; private set; }
        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public Vector3 Velocity { get; private set; }
        public Vector2 Stick { get; private set; }
        public float TriggerValue { get; private set; }
        public float GripValue { get; private set; }

        public VRHand(XRNode node)
        {
            this.node = node;
        }

        public bool Held(VRButton b) { return held[(int)b]; }
        public bool Down(VRButton b) { return held[(int)b] && !previous[(int)b]; }
        public bool Up(VRButton b) { return !held[(int)b] && previous[(int)b]; }
        public float HeldTime(VRButton b) { return held[(int)b] ? Time.unscaledTime - heldSince[(int)b] : 0f; }

        public void Poll()
        {
            for (int i = 0; i < buttonCount; i++)
                previous[i] = held[i];

            Device = InputDevices.GetDeviceAtXRNode(node);
            Valid = Device.isValid;
            if (!Valid)
            {
                for (int i = 0; i < buttonCount; i++)
                    held[i] = false;
                Stick = Vector2.zero;
                hadPosition = false;
                Velocity = Vector3.zero;
                return;
            }

            Vector3 pos;
            Quaternion rot;
            if (Device.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
                Position = pos;
            if (Device.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
                Rotation = rot;

            // Reason: legacy OpenVR does not always report deviceVelocity, so derive it from position
            float dt = Time.unscaledDeltaTime;
            if (hadPosition && dt > 0.0001f)
                Velocity = Vector3.Lerp(Velocity, (Position - lastPosition) / dt, 0.6f);
            lastPosition = Position;
            hadPosition = true;

            if (loggedName != Device.name)
            {
                loggedName = Device.name;
                Debug.LogFormat("DaggerfallVR: {0} controller '{1}' ({2}), face buttons {3}", node, Device.name, Device.manufacturer, SwapFaceButtons() ? "swapped" : "as reported");
            }

            Vector2 stick;
            Stick = Device.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick) ? stick : Vector2.zero;

            // Reason: on Oculus Touch via OpenVR, triggerButton reports a finger merely touching the trigger,
            // so the analog values decide whenever the controller reports them
            float trigger, grip;
            bool hasTrigger = Device.TryGetFeatureValue(CommonUsages.trigger, out trigger);
            bool hasGrip = Device.TryGetFeatureValue(CommonUsages.grip, out grip);
            TriggerValue = hasTrigger ? trigger : 0f;
            GripValue = hasGrip ? grip : 0f;
            SetHeld(VRButton.Trigger, hasTrigger ? AnalogHeld(VRButton.Trigger, TriggerValue) : ReadBool(CommonUsages.triggerButton));
            SetHeld(VRButton.Grip, hasGrip ? AnalogHeld(VRButton.Grip, GripValue) : ReadBool(CommonUsages.gripButton));

            // Reason: OpenVR reports B/Y (its "application menu" button) as primaryButton and A/X as
            // secondaryButton, the reverse of Unity's naming; Primary here always means the lower A/X button
            bool swap = SwapFaceButtons();
            SetHeld(VRButton.Primary, ReadBool(swap ? CommonUsages.secondaryButton : CommonUsages.primaryButton));
            SetHeld(VRButton.Secondary, ReadBool(swap ? CommonUsages.primaryButton : CommonUsages.secondaryButton));
            SetHeld(VRButton.Menu, ReadBool(CommonUsages.menuButton));
            SetHeld(VRButton.StickClick, ReadBool(CommonUsages.primary2DAxisClick));
        }

        static bool SwapFaceButtons()
        {
            switch (VRSession.Config.FaceButtonLayout)
            {
                case VRConfig.FaceButtonsAsReported: return false;
                case VRConfig.FaceButtonsSwapped: return true;
                default: return string.Equals(XRSettings.loadedDeviceName, "OpenVR", System.StringComparison.OrdinalIgnoreCase);
            }
        }

        public void Haptic(float amplitude, float seconds)
        {
            if (!Valid)
                return;

            HapticCapabilities caps;
            if (Device.TryGetHapticCapabilities(out caps) && caps.supportsImpulse)
                Device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
        }

        bool AnalogHeld(VRButton b, float value)
        {
            // Hysteresis prevents flicker when the trigger rests near the threshold
            return held[(int)b] ? value > releaseThreshold : value > pressThreshold;
        }

        bool ReadBool(InputFeatureUsage<bool> usage)
        {
            bool value;
            return Device.TryGetFeatureValue(usage, out value) && value;
        }

        void SetHeld(VRButton b, bool value)
        {
            if (value && !held[(int)b])
                heldSince[(int)b] = Time.unscaledTime;
            held[(int)b] = value;
        }
    }

    /// <summary>
    /// Polls all XR devices once per frame before any other VR or game script.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public class VRDevices : MonoBehaviour
    {
        static readonly List<XRNodeState> nodeStates = new List<XRNodeState>();

        public static VRDevices Instance { get; private set; }

        public VRHand Left { get; private set; }
        public VRHand Right { get; private set; }
        public bool HeadValid { get; private set; }
        public Vector3 HeadPosition { get; private set; }
        public Quaternion HeadRotation { get; private set; } = Quaternion.identity;

        /// <summary>Hand holding the weapon and laser.</summary>
        public VRHand MainHand { get { return VRSession.Config.LeftHanded ? Left : Right; } }

        /// <summary>Hand used for movement and secondary actions.</summary>
        public VRHand OffHand { get { return VRSession.Config.LeftHanded ? Right : Left; } }

        void Awake()
        {
            Instance = this;
            Left = new VRHand(XRNode.LeftHand);
            Right = new VRHand(XRNode.RightHand);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            PollHead();
            Left.Poll();
            Right.Poll();
        }

        /// <summary>
        /// Refreshes head pose only. Called again just before rendering for lowest latency.
        /// </summary>
        public void PollHead()
        {
            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            Vector3 pos;
            Quaternion rot;
            if (head.isValid &&
                (head.TryGetFeatureValue(CommonUsages.centerEyePosition, out pos) || head.TryGetFeatureValue(CommonUsages.devicePosition, out pos)) &&
                (head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rot) || head.TryGetFeatureValue(CommonUsages.deviceRotation, out rot)))
            {
                HeadPosition = pos;
                HeadRotation = rot;
                HeadValid = true;
                return;
            }

            // Fallback for runtimes that only expose node states
            InputTracking.GetNodeStates(nodeStates);
            foreach (XRNodeState state in nodeStates)
            {
                if (state.nodeType != XRNode.CenterEye && state.nodeType != XRNode.Head)
                    continue;
                if (state.TryGetPosition(out pos) && state.TryGetRotation(out rot))
                {
                    HeadPosition = pos;
                    HeadRotation = rot;
                    HeadValid = true;
                    return;
                }
            }

            HeadValid = false;
        }
    }
}
