// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Ends the classic-mode OnGUI capture started by VRGuiCaptureBegin, after every other script drew.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRGuiCaptureEnd : MonoBehaviour
    {
        void OnGUI()
        {
            GUI.depth = -VRGuiCaptureBegin.Depth;
            if (Event.current.type == EventType.Repaint)
                VRGuiCaptureBegin.EndCapture();
        }
    }
}
