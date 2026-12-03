// NPC Minds - the new talk screen, in the style of an old role-playing game. The person stays in view in the
// world. Framed cards sit in the top corners (who they are to you; where and when). A framed box low on the
// screen holds what they said, a rule, and the replies - the chosen one on a wine-red bar with an arrow. Their
// name plate sits on the box's top edge. A bar at the bottom holds Trade, Journal, Topics, the typing line and
// Goodbye. Topics turns the box into the list of every option of the classic window.
// The frames and small pictures are in NpcTalkArt, the rows in NpcTalkRows. What a picked row does is in
// NpcTalkScreenPages, the words shown in NpcTalkScreenShow.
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
    public partial class NpcTalkScreen : DaggerfallPopupWindow
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        const int TallRows = 14, SpeechRows = 3;
        const float ShortX = 30f, ShortW = 260f, ShortH = 8.5f, ShortY = 150f;
        const float TallX = 22f, TallW = 276f, TallH = 9f, TallY = 57f;
        static readonly Rect ShortBox = new Rect(14, 110, 292, 76), TallBox = new Rect(14, 38, 292, 148);

        /// <summary>This talk dropped back to the classic window, so the new screen is not opened again over it.</summary>
        public static bool Yielded;

        readonly List<TalkRow> rows = new List<TalkRow>();
        readonly Button[] rowButtons = new Button[TallRows];
        readonly TextLabel[] speech = new TextLabel[SpeechRows];
        List<string> speechLines = new List<string>();
        TalkFrame leftCard, rightCard, plate, box;
        Panel speechPanel, rule, ruleGem, marker, gemLeft, gemRight;
        TextLabel nameLabel, moodLabel, bondLabel, placeLabel, timeLabel, plateLabel, roleLabel, moreLabel, title;
        Button up, down;
        NpcChatBox typing;
        string shown = "";
        int top, sel, hovered = -1, page, offersSeen = -1, lastFrame;
        float cardsFor = -1f;
        bool tall, mainShown, escapeHere;

        public NpcTalkScreen(IUserInterfaceManager uiManager)
            : base(uiManager, null)
        {
            AllowCancel = false;
        }

        protected override void Setup()
        {
            base.Setup();
            // Reason: no veil over the world - only the top and bottom edges darken, so the person is seen clearly.
            ParentPanel.BackgroundColor = Color.clear;
            ParentPanel.BackgroundTexture = NpcTalkArt.Shade();

            leftCard = new TalkFrame(NativePanel, new Rect(4, 4, 90, 32), true);
            nameLabel = NpcTalkArt.Label(new Vector2(6, 4), NpcTalkArt.Gold, leftCard.Body);
            NpcTalkArt.Icon(leftCard.Body, NpcTalkArt.Mood, 6, 13.5f, 0.8f);
            moodLabel = NpcTalkArt.Label(new Vector2(15, 13), NpcTalkArt.Cream, leftCard.Body);
            NpcTalkArt.Icon(leftCard.Body, NpcTalkArt.Bond, 5.6f, 23f, 0.8f);
            bondLabel = NpcTalkArt.Label(new Vector2(15, 22), NpcTalkArt.Cream, leftCard.Body);

            rightCard = new TalkFrame(NativePanel, new Rect(226, 4, 90, 23), true);
            NpcTalkArt.Icon(rightCard.Body, NpcTalkArt.Tower, 5, 5.5f, 1.3f);
            placeLabel = NpcTalkArt.Label(new Vector2(20, 4), NpcTalkArt.Gold, rightCard.Body);
            timeLabel = NpcTalkArt.Label(new Vector2(20, 13), NpcTalkArt.Cream, rightCard.Body);

            box = new TalkFrame(NativePanel, ShortBox, true);
            title = NpcTalkArt.Centered(6, NpcTalkArt.Gold, box.Body);
            title.Text = "Conversation Topics";
            rule = DaggerfallUI.AddPanel(new Rect(96, 0, 128, 1f), NativePanel);
            rule.BackgroundColor = NpcTalkArt.Bronze;
            ruleGem = NpcTalkArt.Icon(NativePanel, NpcTalkArt.Diamond, 157.9f, 0, 0.6f);

            speechPanel = DaggerfallUI.AddPanel(new Rect(24, 121, 272, 25), NativePanel);
            speechPanel.OnMouseClick += (s, p) => NextPage();
            for (int i = 0; i < SpeechRows; i++)
                speech[i] = NpcTalkArt.Centered(i * 8, NpcTalkArt.Cream, speechPanel);
            moreLabel = NpcTalkArt.Label(new Vector2(232, 143.5f), NpcTalkArt.Dim, NativePanel);

            // Reason: made after the box, so the plate lies over the box's top edge.
            plate = new TalkFrame(NativePanel, new Rect(110, 100, 100, 18), true);
            plateLabel = NpcTalkArt.Centered(2.5f, NpcTalkArt.Gold, plate.Body);
            roleLabel = NpcTalkArt.Centered(10, NpcTalkArt.Dim, plate.Body);
            gemLeft = NpcTalkArt.Icon(NativePanel, NpcTalkArt.Diamond, 0, 105.5f, 1f);
            gemRight = NpcTalkArt.Icon(NativePanel, NpcTalkArt.Diamond, 0, 105.5f, 1f);

            for (int i = 0; i < TallRows; i++)
                rowButtons[i] = RowButton(i);
            marker = NpcTalkArt.Icon(NativePanel, NpcTalkArt.Arrow, 0, 0, 0.8f);
            up = BarButton(new Rect(270, 42, 14, 10), null, "^", () => Scroll(-4));
            down = BarButton(new Rect(286, 42, 14, 10), null, "v", () => Scroll(4));

            BarButton(new Rect(4, 189, 44, 10), NpcTalkArt.Bag, "Trade", Trade);
            BarButton(new Rect(50, 189, 50, 10), NpcTalkArt.Book, "Journal", Journal);
            BarButton(new Rect(102, 189, 47, 10), NpcTalkArt.Bubble, "Topics", () => { if (tall) FillMain(); else Fill(NpcTalkRows.Topics, ""); });
            BarButton(new Rect(266, 189, 50, 10), NpcTalkArt.Door, "Goodbye", Leave);
            TalkFrame line = new TalkFrame(NativePanel, new Rect(152, 189, 111, 10), false);
            typing = new NpcChatBox();
            typing.Position = new Vector2(3, 1.5f);
            typing.Size = new Vector2(105, 8);
            line.Body.Components.Add(typing);

            FillMain();
            Refresh(true);
        }

        public override void Update()
        {
            base.Update();
            if (NpcMindsConfig.Settings.ClassicTalk)
            {
                Yielded = true;
                CloseWindow();
                return;
            }
            DaggerfallTalkWindow tw = TalkWindowBridge.Window;
            if (tw == null || !uiManager.ContainsWindow(tw))
            {
                CloseWindow();
                return;
            }
            // Reason: only an Escape pressed on this screen counts - the one that closed a goods list or a message
            // on top must not end the talk as well.
            if (Time.frameCount - lastFrame > 1)
                escapeHere = false;
            lastFrame = Time.frameCount;
            if (Input.GetKeyDown(KeyCode.Escape))
                escapeHere = true;
            else if (Input.GetKeyUp(KeyCode.Escape) && escapeHere)
            {
                escapeHere = false;
                if (tall)
                    FillMain();
                else
                    Leave();
                return;
            }
            NpcTalkView.Hold(NpcSession.Current);
            if (!typing.HasFocus())
                typing.SetFocus();
            if (mainShown && offersSeen != NpcTalkReplies.Version)
                FillMain();
            Refresh(false);
            Choose();
        }

        public override void OnPop()
        {
            base.OnPop();
            NpcTalkView.Release();
        }

        /// <summary>Moves the chosen row (pointer, arrow keys, wheel) and sends it or the typed line on Enter.</summary>
        void Choose()
        {
            int visible = Visible();
            int over = -1;
            for (int i = 0; i < visible; i++)
                if (rowButtons[i].MouseOverComponent)
                    over = i;
            // Reason: the pointer takes the choice only when it moves onto a row, so the arrow keys still work
            // while the pointer rests on the list.
            if (over != hovered)
            {
                hovered = over;
                if (over >= 0)
                    sel = over;
            }
            int step = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (wheel > 0.01f)
                Scroll(-1);
            else if (wheel < -0.01f)
                Scroll(1);
            if (step != 0)
            {
                sel += step;
                if (sel < 0 || sel >= visible)
                    Scroll(step);
            }
            sel = Mathf.Clamp(sel, 0, Mathf.Max(0, visible - 1));
            Mark();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || typing.VirtualReturn)
            {
                if (typing.Text.Trim().Length > 0)
                    Submit();
                else
                    Pick(top + sel);
            }
        }

        int Visible()
        {
            return Mathf.Min(tall ? TallRows : NpcTalkRows.MainRows, rows.Count - top);
        }

        /// <summary>The chosen row: a wine-red bar, gold words and the arrow in front of it.</summary>
        void Mark()
        {
            int visible = Visible();
            for (int i = 0; i < TallRows; i++)
            {
                bool on = i == sel && i < visible;
                // Reason: the prize row is drawn larger and gold so it reads as the marked reward, not a thing for sale.
                bool prize = i < visible && top + i < rows.Count && rows[top + i].Code == NpcTalkRows.RewardTake;
                rowButtons[i].BackgroundColor = on ? NpcTalkArt.Wine : Color.clear;
                rowButtons[i].Label.TextColor = prize || on ? NpcTalkArt.Gold : NpcTalkArt.Cream;
                rowButtons[i].Label.TextScale = prize ? 1.2f : 1f;
            }
            marker.Enabled = visible > 0;
            if (visible > 0)
                marker.Position = new Vector2(rowButtons[sel].Position.x - 7.5f, rowButtons[sel].Position.y + (tall ? 1.7f : 1.4f));
        }

        // ---- building blocks ----

        Button BarButton(Rect rect, string[] picture, string text, System.Action click)
        {
            TalkFrame frame = new TalkFrame(NativePanel, rect, false);
            if (picture != null)
                NpcTalkArt.Icon(frame.Body, picture, 3.5f, (rect.height - picture.Length * 0.75f) / 2f, 0.75f);
            Button b = DaggerfallUI.AddButton(new Rect(0, 0, rect.width, rect.height), frame.Body);
            b.Label.Text = text;
            b.Label.TextColor = NpcTalkArt.Gold;
            b.Label.ShadowColor = Color.black;
            b.Label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            if (picture != null)
            {
                // Reason: the words start after the picture instead of running under it.
                b.Label.HorizontalAlignment = HorizontalAlignment.None;
                b.Label.Position = new Vector2(13, b.Label.Position.y);
            }
            b.OnMouseClick += (s, p) => click();
            // Reason: the button of a list is shown and hidden by its frame.
            b.Tag = frame;
            return b;
        }

        static void ShowButton(Button b, bool on)
        {
            ((TalkFrame)b.Tag).Body.Enabled = on;
        }

        Button RowButton(int slot)
        {
            Button b = DaggerfallUI.AddButton(new Rect(ShortX, ShortY + slot * ShortH, ShortW, ShortH), NativePanel);
            b.Label.TextColor = NpcTalkArt.Cream;
            b.Label.ShadowColor = Color.black;
            b.Label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            b.Label.HorizontalAlignment = HorizontalAlignment.None;
            b.Label.Position = new Vector2(4, b.Label.Position.y);
            b.OnMouseClick += (s, p) => Pick(top + slot);
            return b;
        }

        // ---- the rows ----

        void FillMain()
        {
            NpcSession s = NpcSession.Current;
            NpcTalkRows.Main(rows, s != null ? s.Profile : null);
            offersSeen = NpcTalkReplies.Version;
            Show(false);
        }

        /// <summary>Short: what they said and the replies. Tall: the box grows into a list with a title.</summary>
        void Show(bool asList)
        {
            tall = asList;
            mainShown = !asList;
            top = 0;
            sel = asList && rows.Count > 1 ? 1 : 0;
            hovered = -1;
            box.Place(tall ? TallBox : ShortBox);
            title.Enabled = tall;
            plate.Body.Enabled = gemLeft.Enabled = gemRight.Enabled = speechPanel.Enabled = moreLabel.Enabled = !tall;
            float ruleY = tall ? 53f : 146.5f;
            rule.Position = new Vector2(rule.Position.x, ruleY);
            ruleGem.Position = new Vector2(ruleGem.Position.x, ruleY - 1.6f);
            Render();
        }

        void Render()
        {
            int limit = tall ? TallRows : NpcTalkRows.MainRows;
            top = Mathf.Clamp(top, 0, Mathf.Max(0, rows.Count - limit));
            for (int i = 0; i < TallRows; i++)
            {
                Button b = rowButtons[i];
                bool on = i < limit && top + i < rows.Count;
                b.Enabled = on;
                if (!on)
                    continue;
                b.Position = tall ? new Vector2(TallX, TallY + i * TallH) : new Vector2(ShortX, ShortY + i * ShortH);
                b.Size = tall ? new Vector2(TallW, TallH) : new Vector2(ShortW, ShortH);
                b.Label.Text = rows[top + i].Label;
            }
            ShowButton(up, tall && top > 0);
            ShowButton(down, tall && top + limit < rows.Count);
            Mark();
        }

        void Scroll(int by)
        {
            if (!tall)
                return;
            top += by;
            Render();
        }
    }
}
