// NPC Minds - the new talk screen, part: the words it shows (the cards, the name plate, what was said, its pages).
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public partial class NpcTalkScreen
    {
        // ---- what is shown ----

        void Refresh(bool force)
        {
            NpcSession s = NpcSession.Current;
            NpcProfile p = s != null ? s.Profile : null;
            if (p != null)
            {
                Set(nameLabel, NpcProfileStore.Clip(p.Name, 26));
                Set(moodLabel, "Mood: " + NpcTalkFacts.Mood(p));
                Set(bondLabel, "Relationship: " + NpcTalkFacts.Relationship(p));
                Set(plateLabel, NpcProfileStore.Clip(p.Name, 30));
                Set(roleLabel, NpcTalkFacts.Trade(p));
            }
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            Set(placeLabel, gps != null && gps.CurrentLocation.Loaded ? NpcProfileStore.Clip(gps.CurrentLocation.Name, 26) : "");
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            Set(timeLabel, now.MinTimeString() + ", " + now.DayOfMonthWithSuffix + " of " + now.MonthName);
            PlaceCards();

            // Reason: thinking used to lock the line, so speech still worked and typing did not.
            typing.ReadOnly = TalkChatPanel.Locked;
            typing.Hint = TalkChatPanel.Locked ? "(The conversation is over.)" : NpcListen.Status != null ? NpcListen.Status :
                          "Type and press Enter, or hold " + NpcListen.HoldName;

            string line = Speech(p);
            if (!force && line == shown)
                return;
            shown = line;
            speechLines = NpcTalkArt.Wrap(line, 252f, NpcTalkArt.Body, NativePanel.LocalScale.y);
            page = 0;
            ShowPage();
        }

        /// <summary>The cards and the plate are as wide as their words, so they stay small.</summary>
        void PlaceCards()
        {
            float lw = Mathf.Max(nameLabel.TextWidth + 13f, Mathf.Max(moodLabel.TextWidth, bondLabel.TextWidth) + 22f);
            float rw = Mathf.Max(placeLabel.TextWidth, timeLabel.TextWidth) + 27f;
            float pw = Mathf.Max(64f, Mathf.Max(plateLabel.TextWidth, roleLabel.TextWidth) + 26f);
            float sum = lw * 1000f + rw * 31f + pw;
            if (sum == cardsFor)
                return;
            cardsFor = sum;
            leftCard.Place(new Rect(4, 4, lw, 32));
            rightCard.Place(new Rect(316f - rw, 4, rw, 23));
            float px = 160f - pw / 2f;
            plate.Place(new Rect(px, 100, pw, 18));
            gemLeft.Position = new Vector2(px - 3.5f, gemLeft.Position.y);
            gemRight.Position = new Vector2(px + pw - 3.5f, gemRight.Position.y);
        }

        static void Set(TalkText label, string text)
        {
            if (label.Text != text)
                label.Text = text;
        }

        void ShowPage()
        {
            int pages = Mathf.Max(1, (speechLines.Count + SpeechRows - 1) / SpeechRows);
            page = page % pages;
            for (int i = 0; i < SpeechRows; i++)
            {
                int at = page * SpeechRows + i;
                speech[i].Text = at < speechLines.Count ? speechLines[at] : "";
            }
            moreLabel.Text = pages > 1 ? "more " + (page + 1) + "/" + pages + " >" : "";
        }

        void NextPage()
        {
            page++;
            ShowPage();
        }

        static string Speech(NpcProfile p)
        {
            if (p != null && NpcBrain.Busy)
                return p.Name + " is thinking...";
            DaggerfallTalkWindow tw = TalkWindowBridge.Window;
            FieldInfo f = tw != null ? typeof(DaggerfallTalkWindow).GetField("listboxConversation", Hidden) : null;
            ListBox log = f != null ? f.GetValue(tw) as ListBox : null;
            if (log != null && log.Count > 0 && log.GetItem(log.Count - 1).textLabel != null)
                return log.GetItem(log.Count - 1).textLabel.Text;
            return p != null ? p.Name + " looks at you." : "";
        }
    }
}
