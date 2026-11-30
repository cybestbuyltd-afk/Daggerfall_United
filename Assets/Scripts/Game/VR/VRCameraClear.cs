// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Daggerfall's main camera only clears depth: outdoors the sky camera paints the background first,
//                  and on a monitor the start screens cover the whole window. In a headset nothing clears the eye
//                  image on the start screens and main menu, so old frames pile up (smeared laser and stars, and an
//                  upside-down copy of the menu left behind by the desktop mirror). This clears to black while no
//                  other camera draws behind the main one, and hands control back as soon as one does.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRCameraClear : MonoBehaviour
    {
        Camera bound;
        CameraClearFlags savedFlags;
        Color savedBackground;
        bool overridden;
        Camera[] cameras = new Camera[8];

        void OnDisable()
        {
            Restore();
            bound = null;
        }

        void LateUpdate()
        {
            Camera cam = VRCameraRig.Instance ? VRCameraRig.Instance.Camera : null;
            if (cam != bound)
            {
                Restore();
                bound = cam;
            }
            if (!cam)
                return;

            if (overridden)
            {
                // Reason: the game took control again (CameraClearManager on entering or leaving a building)
                if (cam.clearFlags != CameraClearFlags.SolidColor)
                    overridden = false;
                else if (HasBackgroundCamera(cam))
                    Restore();
                return;
            }

            bool clearsColour = cam.clearFlags != CameraClearFlags.Depth && cam.clearFlags != CameraClearFlags.Nothing;
            if (!clearsColour && !HasBackgroundCamera(cam))
            {
                savedFlags = cam.clearFlags;
                savedBackground = cam.backgroundColor;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                overridden = true;
            }
        }

        void Restore()
        {
            if (overridden && bound)
            {
                bound.clearFlags = savedFlags;
                bound.backgroundColor = savedBackground;
            }
            overridden = false;
        }

        /// <summary>An active camera drawing to the screen before the main one and clearing it (the sky camera).</summary>
        bool HasBackgroundCamera(Camera main)
        {
            if (cameras.Length < Camera.allCamerasCount)
                cameras = new Camera[Camera.allCamerasCount * 2];
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
            {
                Camera c = cameras[i];
                if (c != main && c.targetTexture == null && c.depth < main.depth &&
                    c.clearFlags != CameraClearFlags.Depth && c.clearFlags != CameraClearFlags.Nothing)
                    return true;
            }
            return false;
        }
    }
}
