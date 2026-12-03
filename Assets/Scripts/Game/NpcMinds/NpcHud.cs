// Project:         NPC Minds for Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    /// <summary>
    /// Top-of-screen messages. The vanilla popup draws each message as one centred row and never wraps it,
    /// so long lines ran off both sides of the screen; here they are split into rows that fit.
    /// </summary>
    public static class NpcHud
    {
        // Reason: the HUD panel is 320 native pixels wide; a small margin keeps the text off the edges.
        const float MaxWidth = 300f;
        const float DefaultSeconds = 1f;

        public static void Say(string text)
        {
            Say(text, DefaultSeconds);
        }

        public static void Say(string text, float seconds)
        {
            // Reason: sandboxed test events never happened in the live town; the player must not be told of them.
            if (string.IsNullOrEmpty(text) || NpcChordSandbox.Active)
                return;
            // Reason: stored lines carry the clock day ("Day 364: ..."); the player is told "Yesterday: ...".
            // Reason: a screen with its own message panel wraps the text itself, so it gets the whole message as one.
            if (NpcPlanTrack.HudDraws != null && NpcPlanTrack.HudDraws())
            {
                DaggerfallUI.AddHUDText(NpcDays.Told(text).Replace('\n', ' '), seconds);
                return;
            }
            List<string> rows = Wrap(NpcDays.Told(text).Replace('\n', ' '));
            // #region agent log
            if (rows.Count > 1)
                NpcHandover.Dbg("H21", "hud split", "{\"chars\":" + text.Length + ",\"rows\":" + rows.Count + "}");
            // #endregion
            foreach (string row in rows)
                DaggerfallUI.AddHUDText(row, seconds);
        }

        public static List<string> Wrap(string text)
        {
            return Wrap(text, MaxWidth);
        }

        /// <summary>Splits text into rows no wider than maxWidth native pixels.</summary>
        public static List<string> Wrap(string text, float maxWidth)
        {
            List<string> rows = new List<string>();
            DaggerfallFont font = DaggerfallUI.DefaultFont;
            if (font == null || Width(font, text) <= maxWidth)
            {
                rows.Add(text);
                return rows;
            }
            string row = "";
            foreach (string word in text.Split(' '))
            {
                if (word.Length == 0)
                    continue;
                string next = row.Length == 0 ? word : row + " " + word;
                if (row.Length > 0 && Width(font, next) > maxWidth)
                {
                    rows.Add(row);
                    row = word;
                }
                else
                    row = next;
            }
            if (row.Length > 0)
                rows.Add(row);
            return rows;
        }

        static float Width(DaggerfallFont font, string text)
        {
            return font.CalculateTextWidth(text, Vector2.one);
        }
    }
}
