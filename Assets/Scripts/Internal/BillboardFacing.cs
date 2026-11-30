// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Shared facing rule for camera-facing billboards (flats, NPCs, enemies, batched trees).
//                  Default: billboards match the camera's facing, like classic Daggerfall.
//                  VR: billboards turn toward the camera position instead, so they stay still when the head turns.
//

using UnityEngine;

namespace DaggerfallWorkshop
{
    public static class BillboardFacing
    {
        static readonly int faceCameraID = Shader.PropertyToID("_DaggerfallBillboardFaceCamera");
        static readonly int cameraPositionID = Shader.PropertyToID("_DaggerfallBillboardCameraPos");
        static readonly int fixedFacingID = Shader.PropertyToID("_DaggerfallBillboardFixedFacing");

        // Within about 2.5 degrees of camera facing counts as "rotated the classic way"
        const float classicMatchCos = 0.999f;

        static bool faceCameraPosition;
        static bool staticScenery;
        static Vector3 cameraPosition;
        static readonly Vector3[] recentForwards = new Vector3[4];
        static int recentIndex;
        static int recentCount;

        /// <summary>True when billboards turn toward the camera position rather than matching camera facing.</summary>
        public static bool FaceCameraPosition { get { return faceCameraPosition; } }

        /// <summary>
        /// Makes billboards face the given world position (normally the centre of the head) until Disable is called.
        /// Also feeds the batched billboard shaders.
        /// </summary>
        public static void SetCameraPosition(Vector3 position)
        {
            cameraPosition = position;
            if (!faceCameraPosition)
            {
                faceCameraPosition = true;
                Shader.SetGlobalFloat(faceCameraID, 1f);
            }
            Shader.SetGlobalVector(cameraPositionID, position);
        }

        /// <summary>Restores classic facing.</summary>
        public static void Disable()
        {
            faceCameraPosition = false;
            recentCount = 0;
            Shader.SetGlobalFloat(faceCameraID, 0f);
            StaticScenery = false;
        }

        /// <summary>
        /// Trees, bushes and rocks (nature flats and billboard batches) keep a fixed direction instead of turning toward
        /// the viewer. Only while facing the camera position (VR); the crossed copies that give them depth are added by VR code.
        /// </summary>
        public static bool StaticScenery
        {
            get { return staticScenery; }
            set
            {
                bool on = value && faceCameraPosition;
                if (on == staticScenery)
                    return;
                staticScenery = on;
                Shader.SetGlobalFloat(fixedFacingID, on ? 1f : 0f);
            }
        }

        /// <summary>
        /// Fixed direction for a static scenery billboard (see StaticScenery), from its place under its parent so it
        /// survives the world origin shifting, flipped to the side the viewer is on. turn adds degrees (90 for the crossed copy).
        /// </summary>
        public static Vector3 FixedViewDirection(Transform billboard, float turn = 0f)
        {
            Vector3 place = billboard.localPosition;
            if (billboard.parent)
                place += billboard.parent.localPosition;
            int hash = Mathf.RoundToInt(place.x * 10f) * 73856093 ^ Mathf.RoundToInt(place.z * 10f) * 19349663;
            float angle = (hash & 1023) / 1024f * 360f + turn;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 toViewer = cameraPosition - billboard.position;
            return Vector3.Dot(direction, toViewer) < 0f ? -direction : direction;
        }

        /// <summary>
        /// Remembers camera facing for each pose applied this frame and last, so CorrectFacing can recognise
        /// billboards that mods rotated with classic facing using any of those poses.
        /// </summary>
        public static void RecordCameraForward(Vector3 forward)
        {
            recentForwards[recentIndex] = forward;
            recentIndex = (recentIndex + 1) % recentForwards.Length;
            recentCount = Mathf.Min(recentCount + 1, recentForwards.Length);
        }

        /// <summary>
        /// Re-faces a billboard that a mod rotated to match camera facing (LookAt along camera forward),
        /// which makes sprites spin with the head in VR. Leaves anything else, such as 3D models, untouched.
        /// </summary>
        public static void CorrectFacing(Transform billboard, bool faceY)
        {
            if (!faceCameraPosition || recentCount == 0)
                return;

            Vector3 position = billboard.position;
            Vector3 toCamera = cameraPosition - position;
            if (!faceY)
                toCamera.y = 0;
            if (toCamera.sqrMagnitude < 0.0001f)
                return;

            Vector3 current = billboard.forward;
            for (int i = 0; i < recentCount; i++)
            {
                Vector3 classic = -recentForwards[i];
                if (!faceY)
                    classic.y = 0;
                classic.Normalize();

                // Reason: mods use either sign convention for the quad's facing, so keep whichever they chose
                float alignment = Vector3.Dot(current, classic);
                if (alignment > classicMatchCos)
                {
                    billboard.LookAt(position + toCamera);
                    return;
                }
                if (alignment < -classicMatchCos)
                {
                    billboard.LookAt(position - toCamera);
                    return;
                }
            }
        }

        /// <summary>
        /// Direction a billboard at billboardPosition should look along (from the billboard toward the viewer).
        /// </summary>
        public static Vector3 GetViewDirection(Vector3 billboardPosition, Transform camera, bool faceY = false)
        {
            if (faceCameraPosition)
            {
                Vector3 toCamera = cameraPosition - billboardPosition;
                if (!faceY)
                    toCamera.y = 0;
                // Reason: directly above or below the camera there is no horizontal direction; fall back to classic facing
                if (toCamera.sqrMagnitude > 0.0001f)
                    return toCamera;
            }

            Vector3 forward = camera.forward;
            return -new Vector3(forward.x, faceY ? forward.y : 0, forward.z);
        }
    }
}
