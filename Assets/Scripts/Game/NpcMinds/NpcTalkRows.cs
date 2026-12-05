// NPC Minds - the rows of the new talk screen: the replies under what was said, the Topics list, the
// "tell me about / where is" lists and the pack (give, sell or show an item). The screen only draws and sends them.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;

namespace NpcMinds
{
    public class TalkRow
    {
        public string Label, Say;
        public int Code;
        /// <summary>What the row stands for when words are not enough: a topic of the game, a list of them.</summary>
        public object Data;

        public TalkRow(string label, int code, string say)
        {
            Label = label;
            Code = code;
            Say = say ?? "";
        }
    }

    public static class NpcTalkRows
    {
        // Reason: a code of 0 or more is an entry of TalkChatPanel.Actions; the rest are steps inside the screen.
        public const int Send = -1, Back = -2, Tell = -3, Place = -4, Person = -5, OldWindow = -6, Topics = -7, Pack = -8, Item = -9, None = -10,
                         TopicGroup = -11, TopicAsk = -12, Tone = -13, Work = -14, Buy = -15, BuyYes = -16, Goods = -17, Sell = -18, RewardTake = -19;
        public const int MainRows = 4;
        const int LabelChars = 64;

        /// <summary>Under the answer: what the person's AI offered as next lines, then the plain questions.</summary>
        public static void Main(List<TalkRow> rows, NpcProfile p)
        {
            rows.Clear();
            List<string> offers = NpcTalkReplies.Offered;
            for (int i = 0; i < offers.Count && rows.Count < MainRows; i++)
                rows.Add(new TalkRow(NpcProfileStore.Clip(offers[i], LabelChars), Send, offers[i]));
            // Reason: a child has no adult questions; free speech (and the offers) are the whole talk.
            if (p != null && NpcLifeStage.IsChild(p))
                return;
            int[] order = offers.Count > 0 ? new[] { 1, 2, 4, 0 } : new[] { 0, 1, 2, 4 };
            foreach (int action in order)
                if (rows.Count < MainRows)
                    rows.Add(new TalkRow(Question(action), action, ""));
        }

        static string Question(int action)
        {
            switch (action)
            {
                case 0: return "Can you tell me about yourself?";
                case 1: return "Any work for me?";
                case 2: return "Heard any rumors?";
                default: return "What's the news?";
            }
        }

        /// <summary>
        /// Everything the classic window offers: its own topic lists (tell me about; where is a place, a person, a
        /// thing; work), the tone, and then the NPC Minds questions. The game's lists are read as they are now.
        /// </summary>
        public static void TopicList(List<TalkRow> rows, NpcProfile p)
        {
            rows.Clear();
            rows.Add(new TalkRow("< Back", Back, ""));
            if (p != null && NpcLifeStage.IsChild(p))
            {
                rows.Add(new TalkRow(TalkChatPanel.Actions[TalkChatPanel.SkillsAction], TalkChatPanel.SkillsAction, ""));
                rows.Add(new TalkRow(TalkChatPanel.Actions[TalkChatPanel.MindAction], TalkChatPanel.MindAction, ""));
            }
            else
            {
                TalkManager tm = TalkManager.Instance;
                rows.Add(Group("Tell me about...", "Tell me about", tm.ListTopicTellMeAbout));
                rows.Add(Group("Where is - Location...", "Where is - Location", tm.ListTopicLocation));
                rows.Add(Group("Where is - People...", "Where is - People", tm.ListTopicPerson));
                rows.Add(Group("Where is - Things...", "Where is - Things", tm.ListTopicThings));
                rows.Add(new TalkRow("Where is - Work", Work, ""));
                // Reason: the list of regional places stands with the other "where is" topics. It has no key of its own.
                if (NpcTalkKeys.HasPlaces)
                    rows.Add(new TalkRow(TalkChatPanel.Actions[TalkChatPanel.PlacesAction], TalkChatPanel.PlacesAction, ""));
                rows.Add(new TalkRow("Tone: " + NpcTalkClassic.Tone + "   (pick to change)", Tone, ""));
                for (int i = 0; i < TalkChatPanel.Actions.Length; i++)
                    if (i != TalkChatPanel.PlacesAction)
                        rows.Add(new TalkRow(TalkChatPanel.Actions[i], i == TalkChatPanel.ItemsAction ? Pack : i, ""));
            }
            rows.Add(new TalkRow("Classic talk window", OldWindow, ""));
        }

        static TalkRow Group(string label, string title, List<TalkManager.ListItem> list)
        {
            TalkRow row = new TalkRow(label, TopicGroup, title);
            row.Data = list;
            return row;
        }

        /// <summary>One of the game's topic lists: groups open their own list, "previous list" goes back up, a topic is asked.</summary>
        public static void TopicRows(List<TalkRow> rows, List<TalkManager.ListItem> items)
        {
            rows.Clear();
            bool goesUp = items != null && items.Count > 0 && items[0] != null && items[0].type == TalkManager.ListItemType.NavigationBack;
            if (!goesUp)
                rows.Add(new TalkRow("< Back", Topics, ""));
            int n = 0;
            if (items != null)
                foreach (TalkManager.ListItem item in items)
                {
                    if (item == null)
                        continue;
                    string caption = string.IsNullOrEmpty(item.caption) || item.caption == "undefined" ? item.key : item.caption;
                    if (item.type == TalkManager.ListItemType.NavigationBack)
                    {
                        TalkRow up = new TalkRow("< " + (string.IsNullOrEmpty(caption) ? "Previous list" : caption), TopicGroup, "");
                        up.Data = item.listParentItems;
                        rows.Add(up);
                        continue;
                    }
                    if (string.IsNullOrEmpty(caption))
                        continue;
                    n++;
                    TalkRow row = item.type == TalkManager.ListItemType.ItemGroup
                        ? new TalkRow(NpcProfileStore.Clip(caption, 56) + "...", TopicGroup, caption)
                        : new TalkRow(NpcProfileStore.Clip(caption, 60), TopicAsk, caption);
                    row.Data = item.type == TalkManager.ListItemType.ItemGroup ? (object)item.listChildItems : item;
                    rows.Add(row);
                }
            if (n == 0)
                rows.Add(new TalkRow("(nothing listed)", None, ""));
        }

        /// <summary>Lines to read (the skill page, the bio): wrapped to the box, under a way back.</summary>
        public static void TextRows(List<TalkRow> rows, List<string> lines)
        {
            rows.Clear();
            rows.Add(new TalkRow("< Back", Back, ""));
            foreach (string line in lines)
            {
                if (string.IsNullOrEmpty(line))
                {
                    rows.Add(new TalkRow("", None, ""));
                    continue;
                }
                foreach (string part in NpcHud.Wrap(line, 262f))
                    rows.Add(new TalkRow(part, None, ""));
            }
        }

        /// <summary>What the person sells, with prices; a note (what was just bought, or why not) comes first.</summary>
        public static void GoodsRows(List<TalkRow> rows, NpcProfile p, string note)
        {
            rows.Clear();
            rows.Add(new TalkRow("< Back", Back, ""));
            if (!string.IsNullOrEmpty(note))
                rows.Add(new TalkRow(note, None, ""));
            var labels = new List<string>();
            bool shop = NpcGoods.OfferLabels(p, labels);
            for (int i = 0; i < labels.Count; i++)
            {
                TalkRow row = new TalkRow(labels[i], Buy, "");
                row.Data = i;
                rows.Add(row);
            }
            if (labels.Count == 0)
                rows.Add(new TalkRow("(" + p.Name + " has nothing to sell right now.)", None, ""));
            if (shop)
                rows.Add(new TalkRow("Sell something to the shop...", Sell, ""));
            rows.Add(new TalkRow("Offer something from your pack...", Pack, ""));
        }

        /// <summary>Buying always asks first.</summary>
        public static void BuyRows(List<TalkRow> rows, NpcProfile p, int index)
        {
            rows.Clear();
            rows.Add(new TalkRow("< Back to the goods", Goods, ""));
            TalkRow yes = new TalkRow("Yes - " + NpcGoods.BuyQuestion(p, index).TrimEnd('?'), BuyYes, "");
            yes.Data = index;
            rows.Add(yes);
            rows.Add(new TalkRow("No", Goods, ""));
        }
        /// <summary>What the player carries (not worn, not quest items); what the person asked for comes first.</summary>
        public static void PackList(List<TalkRow> rows, NpcProfile p)
        {
            rows.Clear();
            rows.Add(new TalkRow("< Back", Topics, ""));
            List<string> owed = p != null ? NpcPlanFetch.CarriedOwed(p) : new List<string>();
            if (owed.Count > 0)
                rows.Add(new TalkRow("> Give what " + p.Name.Split(' ')[0] + " asked for (" + owed.Count + ")", Send,
                                     "Here are the items you asked for: " + string.Join(", ", owed.ToArray()) + "."));
            ItemCollection items = GameManager.Instance.PlayerEntity.Items;
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem it = items.GetItem(i);
                if (it == null || it.IsEquipped || it.IsQuestItem)
                    continue;
                n++;
                rows.Add(new TalkRow((owed.Contains(it.LongName) ? "* " : "") + NpcProfileStore.Clip(it.LongName, 40) + (it.stackCount > 1 ? " x" + it.stackCount : ""), Item, it.LongName));
            }
            if (n == 0)
                rows.Add(new TalkRow("(you carry nothing to give)", None, ""));
        }

        // Reason: the line names the item exactly, so the game's handover and trade checks find it (as in the classic list).
        public static void ItemChoices(List<TalkRow> rows, string item, NpcProfile p)
        {
            bool owed = p != null && NpcPlanFetch.CarriedOwed(p).Contains(item);
            rows.Clear();
            rows.Add(new TalkRow("< Back", Pack, ""));
            rows.Add(new TalkRow("Give it as a gift", Send, owed ? "Here is the " + item + " you asked for." : "Here, take my " + item + " as a gift."));
            rows.Add(new TalkRow("Offer to sell it", Send, "Will you buy my " + item + "? Name your price."));
            rows.Add(new TalkRow("Show it", Send, "Look at my " + item + "."));
            rows.Add(new TalkRow("(" + NpcProfileStore.Clip(item, 40) + ")", None, ""));
        }
    }
}
