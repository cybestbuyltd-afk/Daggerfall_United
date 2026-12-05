// NPC Minds - draws the character dossier. The first page is the dashboard. The next three hold the person's life
// and ties, every skill, and the whole written record. Every number and sentence comes from NpcMindFacts. Lists that can grow (feelings, body,
// experience, notes, skills, record) scroll inside their own box.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    public class NpcMindDossier : BaseScreenComponent
    {
        public const int Pages = 4;
        public const int None = 0, Back = 1, PageUp = 2, PageDown = 3;

        static readonly string[] TraitName = {
            "Courage", "Caution", "Ambition", "Generosity", "Honesty", "Empathy",
            "Patience", "Curiosity", "Sociability", "Loyalty", "Trust", "Dependable" };

        /// <summary>A box whose lines scroll. Sizes are units of the 200-high panel.</summary>
        class Box
        {
            public float X, Y, W, H, Top, Pitch;
            public int First, Count, Visible;

            public Box(float x, float y, float w, float h, float top, float pitch, int visible)
            {
                X = x; Y = y; W = w; H = h; Top = top; Pitch = pitch; Visible = visible;
            }

            public bool Has(Vector2 p) { return p.x >= X && p.x <= X + W && p.y >= Y && p.y <= Y + H; }
            public bool Overflows { get { return Count > Visible; } }
            public void Scroll(int step) { First = Mathf.Clamp(First + step, 0, Mathf.Max(0, Count - Visible)); }
        }

        class Line
        {
            public string Text;
            public bool First, Head;
        }

        readonly NpcMindFacts facts;
        readonly Box feel = new Box(94, 80, 122, 46, 90.5f, 6.3f, 5);
        readonly Box body = new Box(218, 80, 114, 46, 90.5f, 6.3f, 5);
        readonly Box learn = new Box(94, 128, 150, 54, 139, 6.6f, 6);
        readonly Box notes = new Box(246, 128, 86, 54, 139.5f, 5.4f, 7);
        readonly Box skills = new Box(8, 16, 324, 166, 30, 9f, 16);
        readonly Box record = new Box(8, 16, 324, 166, 30, 6.4f, 23);
        readonly Box story = new Box(8, 16, 324, 166, 30, 6.4f, 23);
        readonly List<Line> noteLines = new List<Line>(), recordLines = new List<Line>(), lifeLines = new List<Line>();
        List<string> overviewLines = new List<string>(), goalLines = new List<string>();
        readonly List<MindRow> traits = new List<MindRow>();
        float s, px, ox, oy, wrappedAt;

        public int Page;

        public NpcMindDossier(NpcMindFacts facts)
        {
            this.facts = facts;
            for (int i = 0; i < 12; i++)
            {
                MindRow row = new MindRow(TraitName[i], facts.Trait[i], "ProgressFill");
                row.Mark = facts.Mark[i];
                traits.Add(row);
            }
            // Reason: three needs stand wider apart; a longer list closes up and scrolls.
            if (facts.Body.Count <= 3)
            {
                body.Pitch = 9.5f;
                body.Top = 92.5f;
                body.Visible = 3;
            }
        }

        public string Summary()
        {
            return "traits=12 feelings=" + facts.Feelings.Count + " body=" + facts.Body.Count + " experience=" + facts.Experience.Count +
                " skills=" + facts.SkillRows.Count + " notes=" + facts.Notes.Count + " record=" + facts.More.Count +
                " life=" + facts.Life.Count +
                " noteLines=" + noteLines.Count + " recordLines=" + recordLines.Count + " lifeLines=" + lifeLines.Count;
        }

        /// <summary>The wheel over a box that holds more than it shows moves that box. False lets the page turn.</summary>
        public bool Wheel(int step)
        {
            Vector2 at = ScaledMousePosition;
            foreach (Box box in Active())
            {
                if (!box.Has(at) || !box.Overflows)
                    continue;
                box.Scroll(step);
                return true;
            }
            return false;
        }

        /// <summary>What a click at this place of the panel asks for. A click on a box's own bar moves that box.</summary>
        public int Click(Vector2 at)
        {
            if (In(at, 284, 184.5f, 56, 11))
                return Back;
            if (In(at, 337, 16, 10, 82))
                return PageUp;
            if (In(at, 337, 98, 10, 84))
                return PageDown;
            foreach (Box box in Active())
            {
                if (!box.Overflows || !In(at, box.X + box.W - 7, box.Top, 7, box.Visible * box.Pitch))
                    continue;
                bool upper = at.y < box.Top + box.Visible * box.Pitch * 0.5f;
                box.Scroll(upper ? -(box.Visible - 1) : box.Visible - 1);
                return None;
            }
            return None;
        }

        /// <summary>Moves every box of the page by some lines (the picture test).</summary>
        public void ScrollAll(int step)
        {
            foreach (Box box in Active())
                box.Scroll(step);
        }

        Box[] Active()
        {
            if (Page <= 0)
                return new Box[] { feel, body, learn, notes };
            return new Box[] { Page == 1 ? story : Page == 2 ? skills : record };
        }

        public override void Draw()
        {
            base.Draw();
            if (facts == null)
                return;
            s = LocalScale.y;
            px = RetroUI.Pixel(s);
            // Reason: the panel stands in the middle of a wide screen, so everything is drawn from its own corner.
            ox = Rectangle.x;
            oy = Rectangle.y;
            Rewrap();
            RetroUI.Draw9(R(2, 2, RetroUI.NativeWidth - 4, 196), RetroUI.Tex("Window"), px, 8, true);
            float mid = RetroUI.NativeWidth * 0.5f;
            T(mid - 60, 3, 120, 11, "Character Dossier", 44, RetroUI.Brass, TextAnchor.MiddleCenter);
            RetroUI.Rule(R(mid - 96, 7.5f, 40, 2), px);
            RetroUI.Rule(R(mid + 56, 7.5f, 40, 2), px);
            MainBar();
            if (Page <= 0)
                Dashboard();
            else if (Page == 1)
                LifePage();
            else if (Page == 2)
                SkillsPage();
            else
                RecordPage();
            Icon(96, 186.5f, 6, "pager");
            string pager = (Page + 1) + " / " + Pages + (Page < Pages - 1 ? "   -   More below..." : "");
            RetroUI.Text(R(105, 185, 150, 9), pager, 20f * RetroUI.Unit * s, NpcTalkArt.Dim, TextAnchor.MiddleLeft, false);
            bool over = In(ScaledMousePosition, 284, 184.5f, 56, 11);
            RetroUI.Draw9(R(284, 184.5f, 56, 11), RetroUI.Tex(over ? "SlotHover" : "SlotNormal"), px);
            T(284, 184.5f, 56, 11, "Back", 27, NpcTalkArt.Cream, TextAnchor.MiddleCenter);
        }

        // Reason: wrapping measures every word; it is done again only when the window changes size.
        void Rewrap()
        {
            if (s == wrappedAt)
                return;
            wrappedAt = s;
            WrapAll(facts.Notes, noteLines, notes.W - 15, 17f);
            WrapAll(facts.More, recordLines, record.W - 20, 19f);
            WrapAll(facts.Life, lifeLines, story.W - 20, 19f);
            story.Count = lifeLines.Count;
            story.Scroll(0);
            overviewLines = NpcTalkArt.Wrap(facts.Overview, 74, 17f, s);
            goalLines = NpcTalkArt.Wrap("Goal: " + facts.Goal, 74, 17f, s);
            notes.Count = noteLines.Count;
            record.Count = recordLines.Count;
            notes.Scroll(0);
            record.Scroll(0);
        }

        void WrapAll(List<string> from, List<Line> into, float width, float size)
        {
            into.Clear();
            foreach (string entry in from)
            {
                // Reason: an entry that starts with '#' is a heading: brass letters, no diamond.
                bool head = entry.Length > 1 && entry[0] == '#';
                string text = head ? entry.Substring(1) : entry;
                List<string> lines = NpcTalkArt.Wrap(text, width, size, s);
                for (int i = 0; i < lines.Count; i++)
                {
                    Line line = new Line();
                    line.Text = lines[i];
                    line.First = i == 0 && !head;
                    line.Head = head;
                    into.Add(line);
                }
            }
        }

        void MainBar()
        {
            Vector2 at = ScaledMousePosition;
            RetroUI.Draw9(R(337, 16, 10, 10), RetroUI.Tex(In(at, 337, 16, 10, 10) ? "SlotHover" : "SlotNormal"), px);
            DaggerfallUI.DrawTexture(R(339.5f, 18.5f, 5, 5), RetroUI.Tex("ArrowUp"), ScaleMode.ScaleToFit, true);
            RetroUI.Draw9(R(337, 172, 10, 10), RetroUI.Tex(In(at, 337, 172, 10, 10) ? "SlotHover" : "SlotNormal"), px);
            DaggerfallUI.DrawTexture(R(339.5f, 174.5f, 5, 5), RetroUI.Tex("ArrowDown"), ScaleMode.ScaleToFit, true);
            RetroUI.Draw9(R(339.5f, 28, 5, 142), RetroUI.Tex("VerticalTrack"), Mathf.Max(1f, px - 1f), 4);
            float thumb = 140f / Pages;
            RetroUI.Fill(R(340.8f, 29 + Mathf.Clamp(Page, 0, Pages - 1) * thumb, 2.4f, thumb), RetroUI.Brass);
        }

        void Dashboard()
        {
            Portrait();
            Frame(8, 77, 82, 19);
            T(10, 78.5f, 78, 9, Fit(facts.Name, 76, 27f), 27, RetroUI.Brass, TextAnchor.MiddleCenter);
            T(10, 87.5f, 78, 6, facts.Line, 16, NpcTalkArt.Cream, TextAnchor.MiddleCenter);

            Panel(8, 98, 82, 48, "Overview", "overview", null);
            for (int i = 0; i < overviewLines.Count && i < 3; i++)
                T(12, 108.5f + i * 5f, 74, 5f, overviewLines[i], 17, NpcTalkArt.Cream, TextAnchor.MiddleLeft);
            Hair(12, 124.6f, 74);
            Fact(12, 125.6f, "mood", facts.Mood);
            Fact(12, 131.4f, "purse", facts.Purse);
            Fact(12, 137.2f, "opinion", facts.Opinion);

            Panel(8, 148, 82, 34, "Progress", "progress", null);
            for (int i = 0; i < goalLines.Count && i < 2; i++)
                T(12, 158f + i * 5f, 74, 5f, goalLines[i], 17, NpcTalkArt.Cream, TextAnchor.MiddleLeft);
            Fact(12, 168f, "days at work", "Days at work: " + facts.DaysWork);
            Fact(12, 173.6f, "days idle", "Days idle: " + facts.DaysIdle);

            Panel(94, 16, 238, 62, "Personality", "personality", "Character tendencies and disposition.");
            for (int i = 0; i < 6; i++)
            {
                Row(98, 28 + i * 6.6f, 110, 38, 12, 6.6f, traits[i], false);
                Row(218, 28 + i * 6.6f, 110, 38, 12, 6.6f, traits[i + 6], false);
            }
            RetroUI.Fill(new Rect(Mathf.Round(ox + 213 * s), oy + 29 * s, Mathf.Max(1f, px * 0.5f), 38 * s), NpcTalkArt.Bronze);
            if (!string.IsNullOrEmpty(facts.Change))
                RetroUI.Text(R(98, 69.5f, 230, 6), "Since the record began: " + facts.Change + ".", 16f * RetroUI.Unit * s, NpcTalkArt.Dim, TextAnchor.MiddleCenter, false);

            Panel(feel.X, feel.Y, feel.W, feel.H, "Feelings", "feelings", "Current emotions toward the world.");
            Rows(feel, facts.Feelings, 30, 12, false);
            Panel(body.X, body.Y, body.W, body.H, "Body", "body", "Physical needs and condition.");
            Rows(body, facts.Body, 28, 12, false);
            Panel(learn.X, learn.Y, learn.W, learn.H, "Experience", "experience", "Practiced skills, progress, and learning.");
            Rows(learn, facts.Experience, 54, 17, true);
            Panel(notes.X, notes.Y, notes.W, notes.H, "Notes & Memories", "notes", null);
            Written(notes, noteLines, 17f);
        }

        /// <summary>The whole face, never cut: the frame takes the shape of the picture and stands in the middle.</summary>
        void Portrait()
        {
            const float roomW = 82f, roomH = 60f, edge = 2.5f;
            if (facts.Face == null)
            {
                Frame(8, 16, roomW, roomH);
                T(8, 16, roomW, roomH, "No portrait", 17, NpcTalkArt.Dim, TextAnchor.MiddleCenter);
                return;
            }
            float shape = (float)facts.Face.width / Mathf.Max(1, facts.Face.height);
            float h = roomH - edge * 2f, w = h * shape;
            if (w > roomW - edge * 2f)
            {
                w = roomW - edge * 2f;
                h = w / shape;
            }
            float x = 8 + (roomW - w) * 0.5f, y = 16 + (roomH - h) * 0.5f;
            Frame(x - edge, y - edge, w + edge * 2f, h + edge * 2f);
            DaggerfallUI.DrawTexture(R(x, y, w, h), facts.Face, ScaleMode.StretchToFill, true);
        }

        void SkillsPage()
        {
            Panel(skills.X, skills.Y, skills.W, skills.H, "Practiced skills", "skills", "Every skill this person has practiced.");
            if (facts.SkillRows.Count == 0)
            {
                T(14, 32, 300, 8, "No skill has been practiced yet.", 20, NpcTalkArt.Dim, TextAnchor.MiddleLeft);
                return;
            }
            Rows(skills, facts.SkillRows, 96, 110, true);
        }

        void LifePage()
        {
            Panel(story.X, story.Y, story.W, story.H, "Life and ties", "personality", "Who they are, what they do, and whom they hold dear.");
            Written(story, lifeLines, 19f);
        }

        void RecordPage()
        {
            Panel(record.X, record.Y, record.W, record.H, "The rest of the record", "record", "Everything written for this person.");
            Written(record, recordLines, 19f);
        }

        /// <summary>Wrapped lines of a box from its first shown line; each entry starts with a diamond.</summary>
        void Written(Box box, List<Line> lines, float size)
        {
            box.Count = lines.Count;
            box.Scroll(0);
            for (int i = 0; i < box.Visible && box.First + i < lines.Count; i++)
            {
                Line line = lines[box.First + i];
                float y = box.Top + i * box.Pitch;
                if (line.First)
                    Icon(box.X + 4, y + (box.Pitch - 3.2f) * 0.5f, 3.2f, null);
                T(box.X + (line.Head ? 4 : 9), y, box.W - 15, box.Pitch, line.Text, line.Head ? size + 3f : size, line.Head ? RetroUI.Brass : NpcTalkArt.Cream, TextAnchor.MiddleLeft);
            }
            Thumb(box);
        }

        void Rows(Box box, List<MindRow> rows, float labelW, float valueW, bool fit)
        {
            box.Count = rows.Count;
            box.Scroll(0);
            float w = box.W - 8 - (box.Overflows ? 4 : 0);
            for (int i = 0; i < box.Visible && box.First + i < rows.Count; i++)
                Row(box.X + 4, box.Top + i * box.Pitch, w, labelW, valueW, box.Pitch, rows[box.First + i], fit);
            Thumb(box);
        }

        /// <summary>The thin bar at the right of a box that holds more than it shows.</summary>
        void Thumb(Box box)
        {
            if (!box.Overflows)
                return;
            float h = box.Visible * box.Pitch;
            RetroUI.Fill(R(box.X + box.W - 4.4f, box.Top, 1f, h), NpcTalkArt.Bronze);
            float thumb = Mathf.Max(4f, h * box.Visible / box.Count);
            float y = box.Top + (h - thumb) * box.First / (float)(box.Count - box.Visible);
            RetroUI.Fill(R(box.X + box.W - 4.9f, y, 2f, thumb), RetroUI.Brass);
        }

        void Row(float x, float y, float w, float labelW, float valueW, float h, MindRow row, bool fit)
        {
            Icon(x, y + (h - 5f) * 0.5f, 5, string.IsNullOrEmpty(row.Icon) ? row.Label : row.Icon);
            T(x + 7, y, labelW, h, fit ? Fit(row.Label, labelW - 1, 20f) : row.Label, 20, NpcTalkArt.Cream, TextAnchor.MiddleLeft);
            Rect bar = R(x + 7 + labelW, y + (h - 3.6f) * 0.5f, w - 8 - labelW - valueW, 3.6f);
            RetroMeter.Paint(bar, row.Fill, row.Value / 100f, false, px);
            if (row.Mark >= 0f)
                RetroUI.Fill(new Rect(Mathf.Round(bar.x + bar.width * Mathf.Clamp01(row.Mark)), bar.y - px, Mathf.Max(1f, px), bar.height + px * 2f), RetroUI.Brass);
            T(x + w - valueW, y, valueW, h, row.Tail != null ? row.Tail : row.Value.ToString(), 19, RetroUI.Brass, TextAnchor.MiddleRight);
        }

        void Fact(float x, float y, string icon, string text)
        {
            Icon(x, y + 0.4f, 5, icon);
            T(x + 8, y, 66, 5.8f, text, 17, NpcTalkArt.Cream, TextAnchor.MiddleLeft);
        }

        void Panel(float x, float y, float w, float h, string title, string icon, string note)
        {
            Frame(x, y, w, h);
            Icon(x + 5, y + 3.4f, 6, icon);
            T(x + 13, y + 2.4f, w - 15, 8, title, 27, RetroUI.Brass, TextAnchor.MiddleLeft);
            if (note != null)
                RetroUI.Text(R(x + 4, y + 3f, w - 10, 7), note, 16f * RetroUI.Unit * s, NpcTalkArt.Dim, TextAnchor.MiddleRight, false);
        }

        void Frame(float x, float y, float w, float h)
        {
            RetroUI.Draw9(R(x, y, w, h), RetroUI.Tex("Window"), px, 6, true);
        }

        void Hair(float x, float y, float w)
        {
            RetroUI.Fill(new Rect(ox + x * s, Mathf.Round(oy + y * s), w * s, Mathf.Max(1f, px * 0.5f)), NpcTalkArt.Bronze);
        }

        void Icon(float x, float y, float side, string key)
        {
            DaggerfallUI.DrawTexture(R(x, y, side, side), NpcMindIcons.For(key), ScaleMode.ScaleToFit, true);
        }

        void T(float x, float y, float w, float h, string text, float size, Color color, TextAnchor anchor)
        {
            RetroUI.Text(R(x, y, w, h), text, size * RetroUI.Unit * s, color, anchor);
        }

        /// <summary>The words, shortened with dots when they are wider than their place.</summary>
        string Fit(string text, float width, float size)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            float height = size * RetroUI.Unit * s, limit = width * s;
            if (RetroUI.TextWidth(text, height) <= limit)
                return text;
            string cut = text;
            while (cut.Length > 3 && RetroUI.TextWidth(cut + "...", height) > limit)
                cut = cut.Substring(0, cut.Length - 1);
            return cut.TrimEnd() + "...";
        }

        static bool In(Vector2 at, float x, float y, float w, float h)
        {
            return at.x >= x && at.x <= x + w && at.y >= y && at.y <= y + h;
        }

        Rect R(float x, float y, float w, float h)
        {
            return new Rect(ox + x * s, oy + y * s, w * s, h * s);
        }
    }
}
