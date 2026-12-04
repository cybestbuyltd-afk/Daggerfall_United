// NPC Minds - who you are talking to, in three words: their trade, their mood and how they stand with you.
// The new talk screen shows them in its corner card; the classic stone window shows them under the portrait.
// All three come from the person's record - nothing is made up for the display.
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcTalkFacts
    {
        // Reason: the stone under the portrait frame (y 133..162 of the 320x200 art) is empty in the classic window.
        static readonly Rect Under = new Rect(119, 135, 64, 26);

        static DaggerfallTalkWindow owner;
        static TextLabel trade, mood, bond;

        public static string Trade(NpcProfile p)
        {
            if (p == null)
                return "";
            if (NpcLifeStage.IsChild(p))
                return "Child";
            // Reason: a guild's quest giver shown as "Adventurer" told the player nothing about whom they were facing.
            if (!string.IsNullOrEmpty(p.Office))
                return Cap(NpcProfileStore.Clip(p.Office.IndexOf(" of ") > 0 ? p.Office.Substring(0, p.Office.IndexOf(" of ")) : p.Office, 20));
            return Cap(NpcProfileStore.Clip(string.IsNullOrEmpty(p.Occupation) ? p.Role : p.Occupation, 20));
        }

        public static string Mood(NpcProfile p)
        {
            return p == null || string.IsNullOrEmpty(p.Mood) ? "Calm" : Cap(p.Mood);
        }

        /// <summary>How they stand with the player: a bond on record, else their opinion, else how often they met.</summary>
        public static string Relationship(NpcProfile p)
        {
            if (p == null)
                return "";
            if (!string.IsNullOrEmpty(p.Bond))
                return Cap(p.Bond);
            string w = TalkWindowBridge.OpinionWord(p.Disposition);
            if (w != "neutral")
                return Cap(w);
            // Reason: Denizens remembered a first meeting apart from an old acquaintance. One hello is not years of knowing.
            if (p.TimesMet <= 0)
                return "Stranger";
            if (p.TimesMet <= 1)
                return "Met once";
            return p.TimesMet < 5 ? "Acquaintance" : "Known";
        }

        /// <summary>What the speaker is told about knowing the player. A first hello is not an old acquaintance.</summary>
        public static string Knowing(NpcProfile p)
        {
            if (p == null || !NpcClever.KnowsPlayer(p))
                return " You have not spoken before - they are a stranger until this talk.";
            if (p.TimesMet <= 1)
                return " You have met once. You know their face. Do not call them a stranger, and do not speak as if you have known them for years.";
            if (p.TimesMet < 5)
                return " You KNOW this person as an acquaintance. Never call them a stranger. You do not know their whole life.";
            return " You KNOW this person well. Never call them a stranger, and if they ask whether you know them, say yes and how you know them.";
        }

        /// <summary>Adds the three lines to the classic talk window, once.</summary>
        public static void Ensure(DaggerfallTalkWindow tw, Panel mainPanel)
        {
            if (owner == tw || mainPanel == null)
                return;
            owner = tw;
            Panel box = DaggerfallUI.AddPanel(Under, mainPanel);
            trade = Line(box, 0);
            mood = Line(box, 8);
            bond = Line(box, 16);
        }

        static TextLabel Line(Panel box, float y)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0, y), "", box);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            return label;
        }

        /// <summary>Called every frame while the classic window is open.</summary>
        public static void Refresh()
        {
            if (trade == null)
                return;
            NpcSession s = NpcSession.Current;
            NpcProfile p = s != null ? s.Profile : null;
            Set(trade, Trade(p));
            Set(mood, p == null ? "" : "Mood: " + Mood(p));
            Set(bond, Relationship(p));
        }

        static void Set(TextLabel label, string text)
        {
            if (label.Text != text)
                label.Text = text;
        }

        public static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s.Substring(1);
        }
    }
}
