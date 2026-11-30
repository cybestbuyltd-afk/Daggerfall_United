// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Lets screen-space gameplay overlays (weapon sprite, spellcasting hands, horse) draw into a
//                  texture instead of the screen. VR shows that texture on a panel inside the headset,
//                  because anything drawn straight to the screen only appears on the desktop mirror.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    public static class ScreenOverlayTarget
    {
        /// <summary>One sprite drawn by an overlay: atlas texture, UV rect and screen-space rect (y down).</summary>
        public struct Frame
        {
            public readonly Texture Texture;
            public readonly Rect UV;
            public readonly Rect Position;
            public readonly Rect Screen;
            public readonly Color Tint;
            public readonly int DrawFrame;

            public Frame(Texture texture, Rect uv, Rect position, Rect screen, Color tint)
            {
                Texture = texture;
                UV = uv;
                Position = position;
                Screen = screen;
                Tint = tint;
                DrawFrame = Time.frameCount;
            }

            /// <summary>True when drawn by one of the last couple of repaints (OnGUI runs after LateUpdate).</summary>
            public bool IsRecent
            {
                get { return Texture && DrawFrame >= Time.frameCount - 2; }
            }
        }

        static int lastClearFrame = -1;

        /// <summary>Texture overlays draw into. Null draws to the screen as normal.</summary>
        public static RenderTexture Target { get; set; }

        /// <summary>When true, the weapon sprite and spellcasting hands also draw into Target.</summary>
        public static bool RedirectWeapons { get; set; }

        /// <summary>Last frame anything was drawn into Target, so the owner can clear stale content.</summary>
        public static int LastDrawFrame { get; private set; } = -1;

        /// <summary>
        /// Call inside OnGUI repaint before drawing. Returns the render target to restore with End().
        /// </summary>
        public static RenderTexture Begin(bool redirect)
        {
            RenderTexture previous = RenderTexture.active;
            if (!redirect || !Target)
                return previous;

            RenderTexture.active = Target;
            // Reason: several behaviours draw into the same texture each frame; only the first one clears it
            if (lastClearFrame != Time.frameCount)
            {
                GL.Clear(false, true, Color.clear);
                lastClearFrame = Time.frameCount;
            }
            LastDrawFrame = Time.frameCount;
            return previous;
        }

        public static void End(RenderTexture previous)
        {
            RenderTexture.active = previous;
        }

        /// <summary>Clears Target outside of OnGUI, used when nothing drew last frame.</summary>
        public static void Clear()
        {
            if (!Target)
                return;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = Target;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = previous;
        }
    }
}
