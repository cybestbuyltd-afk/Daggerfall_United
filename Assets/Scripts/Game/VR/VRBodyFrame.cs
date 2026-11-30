// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Points on the player's body (hips, shoulders) for holsters and the bag. Uses the drawn body's
//                  torso when it is shown, otherwise a torso estimated below the head, so reaching for a holster
//                  works with the body turned off too.
//                  Torso space: +X the player's left, +Y the chest (forward), +Z up the spine, origin at the pelvis.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRBodyFrame
    {
        const float headToPelvis = 0.72f;

        /// <summary>World position of a point given in torso space.</summary>
        public static bool TryGetPoint(Vector3 local, out Vector3 world)
        {
            world = Vector3.zero;
            VRBody body = VRBody.Instance;
            if (body && body.Visible && body.Torso)
            {
                world = body.Torso.TransformPoint(local);
                return true;
            }

            VRCameraRig rig = VRCameraRig.Instance;
            if (!rig || !rig.Camera)
                return false;
            Transform head = rig.Camera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            Vector3 left = Vector3.Cross(forward, Vector3.up);
            Vector3 pelvis = head.position - Vector3.up * headToPelvis;
            world = pelvis + left * local.x + forward * local.y + Vector3.up * local.z;
            return true;
        }

        /// <summary>+1 toward the off hand's side of the body, -1 toward the weapon hand's side.</summary>
        public static float OffSide
        {
            get { return VRSession.Config.LeftHanded ? -1f : 1f; }
        }
    }
}
