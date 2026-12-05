// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:
// The look of the loading bar: a brass-framed slate panel with a title plaque, the changing line in
// serif lettering, a ruled divider, and a gauge filled in chunky blocks like an old role-playing game.

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game
{
    public static class LoadProgressArt
    {
        /// <summary>Paints the panel and the gauge near the bottom of a screen of the given size.</summary>
        public static void Draw(float w, float h, string line, float fill)
        {
            // Reason: frame art is drawn in whole screen pixels so its lines stay even at every resolution.
            float p = Mathf.Max(2f, Mathf.Round(h / 400f));
            float q = Mathf.Max(1f, p - 1f);
            float size = Mathf.Max(15f, Mathf.Round(h / 40f));

            float panelW = Mathf.Min(w - 24f, Mathf.Max(360f, w * 0.46f));
            float plaqueH = 26f * q;
            float lineH = Mathf.Round(size * 1.6f);
            // Reason: the gauge is taller than its art (13 pixels) so the percent stands inside the fill with room above and below.
            float barH = Mathf.Max(20f * p, Mathf.Round(size * 1.9f));
            float pad = 14f * p;
            float panelH = plaqueH * 0.5f + 5f * p + lineH + 8f * p + barH + 11f * p;
            float x = Mathf.Round((w - panelW) * 0.5f);
            float y = Mathf.Round(h * 0.94f - panelH);

            // A soft shade under the panel so it reads on a bright picture.
            RetroUI.Fill(new Rect(x - 3f * p, y + 3f * p, panelW + 6f * p, panelH), new Color(0f, 0f, 0f, 0.45f));
            RetroUI.Draw9(new Rect(x, y, panelW, panelH), RetroUI.Tex("Window"), p);

            // The title plaque sits across the top edge of the frame.
            float plaqueW = Mathf.Min(panelW - 4f * pad, 150f * q);
            Rect plaque = new Rect(Mathf.Round(x + (panelW - plaqueW) * 0.5f), Mathf.Round(y - plaqueH * 0.5f), plaqueW, plaqueH);
            RetroUI.Draw9(plaque, RetroUI.Tex("TitlePlaque"), q, 10);
            RetroUI.Text(plaque, "LOADING", plaqueH * 0.46f, RetroUI.Brass);

            float top = y + plaqueH * 0.5f + 5f * p;
            RetroUI.Text(new Rect(x + pad, top, panelW - pad * 2f, lineH), line, size, RetroUI.Ivory);
            RetroUI.Rule(new Rect(x + pad * 2f, top + lineH, panelW - pad * 4f, 8f * p), q);

            Rect bar = new Rect(x + pad, top + lineH + 8f * p, panelW - pad * 2f, barH);
            RetroMeter.Paint(bar, "ProgressFill", fill, false, p);
            Blocks(bar, fill, p);

            int percent = Mathf.Min(100, (int)(fill * 100f));
            RetroUI.Text(bar, percent + "%", Mathf.Min(size, barH * 0.5f), RetroUI.Ivory);
        }

        // Reason: one smooth strip looks modern. Cuts across the fill turn it into the row of blocks of an old gauge.
        static void Blocks(Rect bar, float fill, float p)
        {
            float inset = 3f * p;
            float left = bar.x + inset;
            float width = Mathf.Round((bar.width - inset * 2f) * fill);
            if (width <= 0f)
                return;
            float top = bar.y + inset;
            float height = bar.height - inset * 2f;
            float step = 7f * p;
            Color cut = new Color(0.10f, 0.06f, 0.03f, 0.55f);
            for (float at = step; at < width; at += step)
                RetroUI.Fill(new Rect(left + at - p, top, p, height), cut);
            // A bright leading edge shows where the fill has reached.
            RetroUI.Fill(new Rect(left + Mathf.Max(0f, width - p), top, p, height), new Color(1f, 0.95f, 0.75f, 0.75f));
            RetroUI.Fill(new Rect(left, top, width, p), new Color(1f, 1f, 1f, 0.18f));
        }
    }
}
