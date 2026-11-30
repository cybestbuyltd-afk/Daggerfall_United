// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Classic mode: sends everything gameplay scripts draw straight to the screen with OnGUI into the
//                  overlay texture shown on the head-locked game screen, until VRGuiCaptureEnd restores it.
//                  This catches mods that draw their own 2D weapons or hands (Weapon Widget, Readied Spellcasting
//                  Hands), which otherwise only appear on the desktop mirror.
//                  Immersive mode: the same drawing goes into a hidden texture instead, so 2D sprites (Daggerfall's
//                  weapon, Shield Widget's shield...) never sit on top of the 3D view in the desktop mirror or recordings.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRGuiCaptureBegin : MonoBehaviour
    {
        // Reason: Unity runs OnGUI in descending GUI.depth order, so this goes before every other script's drawing
        public const int Depth = 10000;

        static RenderTexture previousTarget;
        static RenderTexture discardTarget;
        static int capturedFrame = -1;

        /// <summary>True while classic gameplay drawing should be captured (no menu open).</summary>
        public static bool ShouldCapture
        {
            get { return VRClassicMode.Active && !VRUIPanel.IsMenuMode && ScreenOverlayTarget.Target; }
        }

        /// <summary>
        /// True during immersive gameplay, where 2D screen sprites would duplicate the 3D weapons and hands.
        /// The headset never shows screen OnGUI drawing, so this only changes the desktop mirror.
        /// </summary>
        // Reason: menus stay untouched because their own windows (and mods drawing over them) must remain usable on the monitor
        static bool ShouldDiscard
        {
            get
            {
                return VRSession.IsActive && !VRClassicMode.Active && !VRUIPanel.IsMenuMode &&
                       GameManager.HasInstance && GameManager.Instance.PlayerObject;
            }
        }

        void OnGUI()
        {
            GUI.depth = Depth;
            if (Event.current.type != EventType.Repaint)
                return;

            if (ShouldCapture)
            {
                previousTarget = ScreenOverlayTarget.Begin(true);
                capturedFrame = Time.frameCount;
            }
            else if (ShouldDiscard)
            {
                if (!discardTarget)
                {
                    // Never displayed or cleared; it only has to exist so drawing lands somewhere off screen
                    discardTarget = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32) { name = "VR Discarded Screen GUI" };
                    discardTarget.Create();
                }
                previousTarget = RenderTexture.active;
                RenderTexture.active = discardTarget;
                capturedFrame = Time.frameCount;
            }
        }

        /// <summary>Called by VRGuiCaptureEnd: restores the screen as the drawing target if this frame captured.</summary>
        public static void EndCapture()
        {
            if (capturedFrame != Time.frameCount)
                return;
            capturedFrame = -1;
            ScreenOverlayTarget.End(previousTarget);
        }

        void OnDestroy()
        {
            if (discardTarget)
            {
                discardTarget.Release();
                Destroy(discardTarget);
                discardTarget = null;
            }
        }
    }
}
