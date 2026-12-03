// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The screen while playing in the New Classic look: vitals, compass and quest tracker.

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Painting of the New Classic parts of the HUD. The game's own HUD parts (vitals, compass, crosshair, mode
    /// icon, quick bar) call in here while the look is on, so their state, timing and events stay theirs.
    /// All sizes are in pixels of the design picture; <see cref="U"/> turns them into screen pixels.
    /// </summary>
    public static class RetroHud
    {
        // Design picture measures
        const float edge = 16f;             // space kept to the bottom and side edges of the screen
        const float tubeWidth = 30f, tubeHeight = 104f, tubeStep = 32f, tubeLeft = 29f;
        const float tubeFloor = 12f;        // space under the gauges
        const float capTop = 13.5f, capBottom = 14f, railLeft = 6f, railRight = 5.5f;   // brass around the glass
        static readonly Color emptyGlass = new Color32(0x0C, 0x0E, 0x16, 225);
        const float compassWidth = 176f, compassHeight = 52f;
        const float reticle = 22f;
        const float handSide = 58f;

        static readonly string[] headings = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <summary>Screen pixels per pixel of the design picture.</summary>
        public static float U { get { return Screen.height / RetroUI.RefHeight; } }

        public static float Pixel { get { return Mathf.Max(1f, Mathf.Round(U)); } }

        /// <summary>
        /// A game is being played: a character is in the world, nothing is loading and the player lives.
        /// Reason: the HUD window can be in front before a game starts (start-up, title, loading); the parts
        /// that belong to play - quick slots, tasks, messages - ask this before they show.
        /// </summary>
        public static bool InPlay
        {
            get
            {
                if (!GameManager.HasInstance || !GameManager.Instance.StateManager.GameInProgress)
                    return false;
                if (GameManager.Instance.StateManager.CurrentState == StateManager.StateTypes.Death)
                    return false;
                return Serialization.SaveLoadManager.Instance != null && !Serialization.SaveLoadManager.Instance.LoadInProgress;
            }
        }

        /// <summary>Three standing gauges in the bottom left: health red, fatigue green, magicka blue.</summary>
        public static void DrawVitals(float health, float fatigue, float magicka)
        {
            // Reason: as on the design, the middle gauge is the shorter one
            Tube(0, "TubeHealth", 103f, health);
            Tube(1, "TubeFatigue", 90f, fatigue);
            Tube(2, "TubeMagicka", 104f, magicka);
        }

        // One glass gauge in brass caps: the picture is the full gauge; what is used up is darkened from the top down.
        static void Tube(int index, string picture, float height, float amount)
        {
            Texture2D tube = RetroUI.Tex(picture);
            if (tube == null)
                return;
            // Reason: the picture is drawn at a size that is no whole multiple of its own, so it is smoothed
            tube.filterMode = FilterMode.Bilinear;
            float u = U;
            Rect rect = new Rect(Mathf.Round((tubeLeft + tubeStep * index) * u), Mathf.Round(Screen.height - (tubeFloor + height) * u),
                Mathf.Round(tubeWidth * u), Mathf.Round(height * u));
            DaggerfallUI.DrawTexture(rect, tube, ScaleMode.StretchToFill, true);
            float glass = (height - capTop - capBottom) * u;
            float gone = glass * (1f - Mathf.Clamp01(amount));
            if (gone >= 1f)
                RetroUI.Fill(new Rect(rect.x + Mathf.Round(railLeft * u), rect.y + Mathf.Round(capTop * u),
                    rect.width - Mathf.Round(railLeft * u) - Mathf.Round(railRight * u), Mathf.Round(gone)), emptyGlass);
        }

        /// <summary>Where the "what a click does" picture (hand, eye, mouth) sits: right of the gauges, on their floor.</summary>
        public static Rect ModeIconRect(Vector2 pictureSize)
        {
            float u = U;
            float side = handSide * u;
            float width = pictureSize.y > 0 ? side * pictureSize.x / pictureSize.y : side;
            return new Rect((tubeLeft + tubeStep * 3 + 6) * u, Screen.height - tubeFloor * u - side, width, side);
        }

        public static Vector2 ReticleSize { get { float side = Mathf.Round(reticle * U); return new Vector2(side, side); } }

        public static Vector2 CompassSize { get { return new Vector2(Mathf.Round(compassWidth * U), Mathf.Round(compassHeight * U)); } }

        /// <summary>Space the compass keeps to the right and bottom edges of the screen.</summary>
        public static Vector2 CompassMargin { get { return new Vector2(Mathf.Round(22 * U), Mathf.Round(edge * U)); } }

        /// <summary>
        /// The compass: a framed strip of bearings that slides with the way the player faces, a tick between
        /// each two, and a fixed pointer on the frame marking straight ahead.
        /// </summary>
        public static void DrawCompass(Rect rect, float yaw)
        {
            float u = U, pixel = Pixel;
            RetroUI.Draw9(rect, RetroUI.Tex("CompassHousing"), pixel);

            float inset = 7 * pixel;
            Rect inner = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2, rect.height - inset * 2);
            // Reason: half the strip shows 45 degrees, so two bearings are in view at a time as on the design
            float perDegree = inner.width * 0.5f / 45f;
            float size = 26 * u;
            GUI.BeginClip(inner);
            float centre = inner.width * 0.5f;
            for (int i = 0; i < headings.Length; i++)
            {
                float delta = Mathf.DeltaAngle(yaw, i * 45f);
                float x = centre + delta * perDegree;
                if (x > -inner.width && x < inner.width * 2)
                    RetroUI.Text(new Rect(x - inner.width * 0.5f, 0, inner.width, inner.height), headings[i], size, RetroUI.Ivory);
                float tick = centre + Mathf.DeltaAngle(yaw, i * 45f + 22.5f) * perDegree;
                if (tick > 0 && tick < inner.width)
                    RetroUI.Fill(new Rect(Mathf.Round(tick), inner.height * 0.25f, pixel, inner.height * 0.5f), new Color32(0x8A, 0x6A, 0x34, 255));
            }
            GUI.EndClip();

            // The pointer: a brass triangle fixed at the top centre, its tip down on the bearing the player faces.
            // Reason: the strip moves under it, so what stands under the tip is where the player looks.
            float stepSize = Mathf.Max(1f, Mathf.Round(1.5f * u));
            float middle = Mathf.Round(rect.center.x);
            float tipTop = Mathf.Round(rect.y - 2 * stepSize);
            const int rows = 7;
            for (int pass = 0; pass < 2; pass++)
            {
                // First a dark triangle one step larger (the outline), then the brass one on it
                int grow = pass == 0 ? 1 : 0;
                Color color = pass == 0 ? RetroUI.Ink : RetroUI.Brass;
                for (int row = -grow; row < rows + grow; row++)
                {
                    float half = (rows - row + grow) * stepSize - (pass == 0 ? 0 : stepSize * 0.5f);
                    if (half <= 0)
                        continue;
                    RetroUI.Fill(new Rect(middle - half, tipTop + row * stepSize, half * 2, stepSize), color);
                }
            }
        }

        /// <summary>The quiet line that says F12 frees the pointer, so the panel's own button can hide or show it.</summary>
        public static void PointerHint(Rect rect, float scale, TextAnchor anchor)
        {
            RetroUI.Text(rect, RetroUI.T("retroPointer"), 15f * scale, RetroUI.Dim, anchor, false, false);
        }
    }
}
