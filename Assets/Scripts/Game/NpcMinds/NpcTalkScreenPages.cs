// NPC Minds - the new talk screen, part: its lists and what a picked row does. Everything opens inside the
// box of the screen: the classic window's topic lists and tone, the person's skills and bio, their goods with
// prices and the question before buying, and the player's pack.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public partial class NpcTalkScreen
    {
        static NpcProfile Person
        {
            get { return NpcSession.Current != null ? NpcSession.Current.Profile : null; }
        }

        void Fill(int code, string item)
        {
            NpcProfile p = Person;
            if (code == NpcTalkRows.Topics) NpcTalkRows.TopicList(rows, p);
            else if (code == NpcTalkRows.Pack) NpcTalkRows.PackList(rows, p);
            else NpcTalkRows.ItemChoices(rows, item, p);
            title.Text = code == NpcTalkRows.Topics ? "Conversation Topics" : code == NpcTalkRows.Pack ? "Your pack" : NpcProfileStore.Clip(item, 40);
            Show(true);
        }

        /// <summary>Lines to read inside the box (the skill page, the bio, the help).</summary>
        public void ShowText(string heading, List<string> lines)
        {
            NpcTalkRows.TextRows(rows, lines);
            title.Text = NpcProfileStore.Clip(heading, 44);
            Show(true);
            sel = 0;
            Mark();
        }

        /// <summary>Only the reward or gift, marked, for the player to take. Nothing else is listed.</summary>
        public void ShowReward(NpcProfile p)
        {
            if (p == null)
                return;
            NpcReward.Rows(rows, p);
            title.Text = "Your reward";
            Show(true);
        }

        /// <summary>The person's goods with prices, inside the box. A note says what was just bought, or why not.</summary>
        public void ShowGoods(NpcProfile p, string note)
        {
            if (p == null)
                return;
            NpcTalkRows.GoodsRows(rows, p, note);
            title.Text = NpcProfileStore.Clip(p.Name, 30) + " - goods (you have " + GameManager.Instance.PlayerEntity.GoldPieces + " gold)";
            Show(true);
        }

        void Pick(int index)
        {
            if (index < 0 || index >= rows.Count)
                return;
            TalkRow row = rows[index];
            int code = row.Code;
            if (code == NpcTalkRows.RewardTake)
            {
                string took = NpcReward.Take(Person);
                FillMain();
                TalkWindowBridge.Note(Person, took);
                return;
            }
            if (code == NpcTalkRows.None)
                return;
            if (code == NpcTalkRows.Back)
            {
                FillMain();
                return;
            }
            if (code == NpcTalkRows.OldWindow)
            {
                Yielded = true;
                CloseWindow();
                return;
            }
            if (code == NpcTalkRows.Send || (code >= 0 && code <= TalkChatPanel.ItemsAction))
            {
                if (TalkChatPanel.Locked)
                {
                    NpcHud.Say("The conversation is over.");
                    return;
                }
                if (NpcBrain.Busy)
                    return;
            }
            if (code == NpcTalkRows.Send)
            {
                FillMain();
                TalkWindowBridge.Say(row.Say);
                return;
            }
            if (code >= 0)
            {
                FillMain();
                TalkWindowBridge.RunAction(code);
                return;
            }
            if (PickClassic(row, code) || PickGoods(row, code))
                return;
            Fill(code, row.Say);
        }

        /// <summary>The classic window's own lists, its work question and its tone.</summary>
        bool PickClassic(TalkRow row, int code)
        {
            if (code == NpcTalkRows.TopicGroup)
            {
                NpcTalkRows.TopicRows(rows, row.Data as List<TalkManager.ListItem>);
                if (!string.IsNullOrEmpty(row.Say))
                    title.Text = NpcProfileStore.Clip(row.Say, 44);
                Show(true);
                return true;
            }
            if (code == NpcTalkRows.TopicAsk || code == NpcTalkRows.Work)
            {
                if (NpcBrain.Busy)
                    return true;
                FillMain();
                if (code == NpcTalkRows.Work)
                    NpcTalkClassic.AskWork();
                else
                    NpcTalkClassic.Ask(row.Data as TalkManager.ListItem);
                return true;
            }
            if (code == NpcTalkRows.Tone)
            {
                // Reason: the list stays where it is, only the tone row changes its word.
                int keepTop = top, keepSel = sel;
                NpcTalkClassic.NextTone();
                NpcTalkRows.TopicList(rows, Person);
                Show(true);
                top = keepTop;
                sel = keepSel;
                Render();
                return true;
            }
            return false;
        }

        bool PickGoods(TalkRow row, int code)
        {
            NpcProfile p = Person;
            if (code != NpcTalkRows.Goods && code != NpcTalkRows.Buy && code != NpcTalkRows.BuyYes && code != NpcTalkRows.Sell)
                return false;
            if (p == null)
                return true;
            if (code == NpcTalkRows.Goods)
                ShowGoods(p, "");
            else if (code == NpcTalkRows.Buy)
            {
                NpcTalkRows.BuyRows(rows, p, (int)row.Data);
                title.Text = NpcProfileStore.Clip(p.Name, 30) + " - goods";
                Show(true);
            }
            else if (code == NpcTalkRows.BuyYes)
            {
                string what = NpcGoods.BuyQuestion(p, (int)row.Data);
                bool bought = NpcGoods.BuyOffer(p, (int)row.Data);
                // Reason: the note names the real outcome - bought, or the reason it was not.
                ShowGoods(p, bought ? "(Bought: " + what.Replace("Buy ", "").TrimEnd('?') + ".)" : "(" + (NpcGoods.BuyError ?? "Nothing was bought.") + ")");
            }
            else
                NpcShop.OpenSell(uiManager, this);
            return true;
        }

        void Submit()
        {
            if (TalkChatPanel.Locked)
                return;
            string line = typing.Text.Trim();
            if (line.Length == 0)
                return;
            typing.Text = "";
            if (tall)
                FillMain();
            // Reason: a line typed while they are still thinking waits, the same way a spoken line does.
            if (NpcBrain.Busy)
                NpcListen.HoldForReply(line);
            else
                TalkWindowBridge.Say(line);
        }

        void Trade()
        {
            if (TalkChatPanel.Locked)
                NpcHud.Say("The conversation is over.");
            else
                TalkWindowBridge.RunAction(5);
        }

        void Journal()
        {
            // Reason: the button opens the town journal (the book), the same one the journal key opens.
            NpcTownJournal.Open();
        }

        void Mind()
        {
            NpcSession s = NpcSession.Current;
            NpcMindWindow.Open(s != null ? s.Profile : null);
        }

        void Leave()
        {
            // Reason: Goodbye used to pop only the top window. The covered stone window could stay, with nothing drawn,
            // the plan HUD gone, and J doing nothing until that window finally closed.
            for (int i = 0; i < 4; i++)
            {
                UserInterfaceWindow top = uiManager.TopWindow as UserInterfaceWindow;
                if (top is NpcTalkScreen || top is DaggerfallTalkWindow)
                    top.CloseWindow();
                else
                    break;
            }
        }

        /// <summary>Test help ("-talkshot"): shows a list on the screen that is open and says what it holds.</summary>
        public static string TestOpen(int code)
        {
            NpcTalkScreen screen = DaggerfallUI.UIManager.TopWindow as NpcTalkScreen;
            if (screen == null)
                return "the new talk screen is not on top";
            if (code == NpcTalkRows.Back)
                screen.FillMain();
            else
                screen.Fill(code, "");
            return screen.Describe();
        }

        /// <summary>Test help ("-talkshot"): picks the first row whose words start so, as a click on it would.</summary>
        public static string TestPick(string starts)
        {
            NpcTalkScreen screen = DaggerfallUI.UIManager.TopWindow as NpcTalkScreen;
            if (screen == null)
                return "the new talk screen is not on top";
            for (int i = 0; i < screen.rows.Count; i++)
                if (screen.rows[i].Label.StartsWith(starts, System.StringComparison.OrdinalIgnoreCase))
                {
                    screen.Pick(i);
                    return "picked '" + starts + "' - " + screen.Describe();
                }
            return "no row starts with '" + starts + "' - " + screen.Describe();
        }

        /// <summary>Test help ("-talkshot"): what the screen shows now, the words of its second row, and what was said last.</summary>
        public static string TestState()
        {
            NpcTalkScreen screen = DaggerfallUI.UIManager.TopWindow as NpcTalkScreen;
            return screen == null ? "the new talk screen is not on top" : screen.Describe();
        }

        public static string TestSecondRow()
        {
            NpcTalkScreen screen = DaggerfallUI.UIManager.TopWindow as NpcTalkScreen;
            return screen != null && screen.rows.Count > 1 ? screen.rows[1].Label : "(no second row)";
        }

        public static string TestSpeech()
        {
            NpcTalkScreen screen = DaggerfallUI.UIManager.TopWindow as NpcTalkScreen;
            return screen == null ? "the new talk screen is not on top" : "'" + Speech(Person) + "'";
        }

        string Describe()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(tall ? "list '" + title.Text + "'" : "main").Append(", ").Append(rows.Count).Append(" rows:");
            for (int i = 0; i < rows.Count && i < 9; i++)
                sb.Append(" [").Append(rows[i].Label).Append(']');
            return sb.ToString();
        }
    }
}
