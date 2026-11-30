// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           World-space anchors that follow the motion controllers.
//                  Laser pointer and weapon models are parented to these anchors.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-240)]
    public class VRHands : MonoBehaviour
    {
        public static VRHands Instance { get; private set; }

        public Transform MainAnchor { get; private set; }
        public Transform OffAnchor { get; private set; }

        /// <summary>Pointer ray from the main hand, tilted by the configured pitch offset.</summary>
        public Ray MainPointer
        {
            get { return Pointer(true); }
        }

        /// <summary>Pointer ray from the off hand, used to aim spells cast from that hand.</summary>
        public Ray OffPointer
        {
            get { return Pointer(false); }
        }

        public Ray Pointer(bool main)
        {
            Transform anchor = main ? MainAnchor : OffAnchor;
            Quaternion tilt = Quaternion.Euler(VRSession.Config.PointerPitchOffset, 0, 0);
            return new Ray(anchor.position, anchor.rotation * tilt * Vector3.forward);
        }

        public bool MainValid
        {
            get { return VRDevices.Instance != null && VRDevices.Instance.MainHand.Valid && VRCameraRig.Instance && VRCameraRig.Instance.Camera; }
        }

        public bool OffValid
        {
            get { return VRDevices.Instance != null && VRDevices.Instance.OffHand.Valid && VRCameraRig.Instance && VRCameraRig.Instance.Camera; }
        }

        void Awake()
        {
            Instance = this;
            MainAnchor = new GameObject("VR Main Hand").transform;
            OffAnchor = new GameObject("VR Off Hand").transform;
            MainAnchor.SetParent(transform, false);
            OffAnchor.SetParent(transform, false);
        }

        void OnEnable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied += UpdateAnchors;
        }

        void OnDisable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied -= UpdateAnchors;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void UpdateAnchors()
        {
            VRDevices devices = VRDevices.Instance;
            VRCameraRig rig = VRCameraRig.Instance;
            if (devices == null || !rig)
                return;

            Place(MainAnchor, devices.MainHand, rig);
            Place(OffAnchor, devices.OffHand, rig);
        }

        static void Place(Transform anchor, VRHand hand, VRCameraRig rig)
        {
            bool valid = hand.Valid;
            if (anchor.gameObject.activeSelf != valid)
                anchor.gameObject.SetActive(valid);
            if (!valid)
                return;

            anchor.SetPositionAndRotation(rig.TrackingToWorldPoint(hand.Position), rig.TrackingToWorldRotation(hand.Rotation));
        }
    }
}
