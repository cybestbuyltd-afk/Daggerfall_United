// NPC Minds - a reward is real only after the task is. Saying "I delivered it" does not finish the task
// and does not pay. When the game has seen the deed, the prize sits on a trade list by itself, marked
// so it can be told from a sale, and the player takes it with a click. Nothing else on that list can be taken.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    [System.Serializable]
    public class NpcPrize
    {
        public string Task = "";
        public string Kind = "";   // "gold:40" or a goods kind
        public string Label = "";
        public bool Earned;
        public bool Taken;
    }

    public static class NpcReward
    {
        static readonly Regex Hands = new Regex(
            @"\b(here(?:'| i)?s|here is|here are|take (?:this|the|your)|your reward|\breward\b|for your trouble|as promised|as agreed)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Asks = new Regex(
            @"\b(my reward|the reward|my payment|pay me|what you (?:promised|owe)|you owe me|where(?:'| i)?s my)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex PayWords = new Regex(@"\b(give|pay|reward|gold|coin|prize)\b", RegexOptions.IgnoreCase);
        static readonly Regex GoldNum = new Regex(@"\b(\d{1,5})\s*(?:gold|coins?|septims?)\b", RegexOptions.IgnoreCase);
        static readonly Regex DoneClaim = new Regex(
            @"\b(delivered|finished the|kept (?:your|their|the) word|your reward|paid you|brought me the)\b",
            RegexOptions.IgnoreCase);

        static NpcProfile openFor;
        static string noteFor;
        static bool checkedOnce;
        static bool dry;

        public static void Reset()
        {
            openFor = null;
            noteFor = null;
        }

        /// <summary>True once, when this reply should open the reward list. Clears the flag.</summary>
        public static bool ReadyToOpen(NpcProfile p)
        {
            bool yes = openFor != null && openFor == p;
            if (yes)
                openFor = null;
            return yes;
        }

        /// <summary>The prize waiting to be taken, or null.</summary>
        public static NpcPrize Due(NpcProfile p)
        {
            if (p == null || p.Prizes == null)
                return null;
            foreach (NpcPrize z in p.Prizes)
                if (z != null && z.Earned && !z.Taken && !string.IsNullOrEmpty(z.Kind))
                    return z;
            return null;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            NpcPrize due = Due(p);
            if (due != null)
                sb.Append("The task is DONE. The reward (").Append(due.Label)
                  .Append(") is real and waiting on a list that holds nothing else. When they ask, or when you mention it, the game opens that list. ")
                  .Append("They take it themselves. Say that. Never say you already put it in their hands.\n");
            else if (OpenPlayer(p) != null)
                sb.Append("Their task is NOT done. A claim is not the deed. Do not thank them for finishing it, do not say the task is broken, and do not offer the reward.\n");
        }

        /// <summary>A spoken promise to pay or give something later, remembered until the task is really done.</summary>
        public static void FromPromise(NpcProfile p, string text)
        {
            if (p == null || string.IsNullOrEmpty(text) || !PayWords.IsMatch(text))
                return;
            NpcPromise task = OpenPlayer(p);
            string linked = task != null ? task.Text : "";
            foreach (NpcPrize z in List(p))
                if (!z.Taken && z.Task == linked)
                    return;
            var prize = new NpcPrize { Task = linked };
            Fill(p, prize, text);
            if (string.IsNullOrEmpty(prize.Label))
                prize.Label = NpcProfileStore.Clip(text, 40);
            List(p).Add(prize);
        }

        /// <summary>The player said the task was done or not. That does not close it and does not break it.</summary>
        public static void Heard(NpcProfile p, NpcReply r)
        {
            if (p == null || r == null || string.IsNullOrEmpty(r.PromiseDone))
                return;
            if (Due(p) != null)
                return;
            // Reason: "I delivered the message" was closing the promise, and a denial was breaking it, with no deed either way.
            r.PromiseKept = false;
            bool told = false;
            if (p.Memories != null)
                foreach (string m in p.Memories)
                    if (m != null && m.IndexOf("have not seen that task done", System.StringComparison.Ordinal) >= 0)
                        told = true;
            if (!told)
                NpcProfileStore.AddMemory(p, "The stranger speaks of \"" + NpcProfileStore.Clip(r.PromiseDone, 80) + "\", but I have not seen that task done.");
        }

        /// <summary>A plan step the player really finished. The reward waits until they talk to the one who owes it.</summary>
        public static void OnStep(ActivePlan plan, string hud)
        {
            if (plan == null || string.IsNullOrEmpty(hud) || !hud.StartsWith("You "))
                return;
            PlanStep next = NpcPlan.Next(plan);
            if (next != null && next.Do != "report")
                return;
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner != null)
                Earn(owner, string.IsNullOrEmpty(plan.Goal) ? hud : plan.Goal);
        }

        /// <summary>The game saw the deed. The matching prize can be taken.</summary>
        public static void Earn(NpcProfile p, string task)
        {
            if (p == null)
                return;
            NpcPrize prize = null;
            foreach (NpcPrize z in List(p))
            {
                if (z.Taken)
                    continue;
                if (prize == null || Shares(z.Task, task) || string.IsNullOrEmpty(z.Task))
                    prize = z;
                if (Shares(z.Task, task))
                    break;
            }
            if (prize == null)
            {
                prize = new NpcPrize();
                List(p).Add(prize);
            }
            prize.Earned = true;
            if (string.IsNullOrEmpty(prize.Task))
                prize.Task = task ?? "";
            if (string.IsNullOrEmpty(prize.Kind))
                Fill(p, prize, (task ?? "") + " " + NpcPromisesText(p));
            if (NpcSession.Current != null && NpcSession.Current.Profile == p)
                openFor = p;
            if (!dry)
                NpcProfileStore.MarkDirty();
        }

        /// <summary>
        /// Before the reply is stored: a reward is not given by the sentence. An unfinished task stays unfinished.
        /// Returns nothing; the talk note is picked up by Hold.
        /// </summary>
        public static void BeforeChat(NpcProfile p, NpcReply r, string playerLine)
        {
            if (p == null || r == null)
            {
                if (p != null)
                    NpcProfileStore.AddChat(p, p.Name, r != null ? r.Say : "");
                return;
            }
            noteFor = null;
            bool earned = Due(p) != null;
            bool ask = Asks.IsMatch(playerLine ?? "");
            bool offering = Hands.IsMatch(r.Say ?? "") || !string.IsNullOrEmpty(r.PromiseDone);
            int ready = NpcOwnWordDeed.ReadyAt(p, r.Say);
            string readyName = ready >= 0 ? NpcGoods.NameOf(p.Goods[ready]) : "";
            bool giftReady = ready >= 0 && NpcGoods.Shared(r.Say, readyName) > 0;
            // Reason: "here is the tuning" must not hand over some other thing they had set aside.
            if (!giftReady && r.Action == "give_item" && !offering)
            {
                ready = NpcOwnWordDeed.ReadyAt(p, "");
                if (ready >= 0)
                {
                    readyName = NpcGoods.NameOf(p.Goods[ready]);
                    giftReady = true;
                }
            }
            // Reason: a thing they already set aside is a gift, and it is not the prize of a task the player only claims.
            if (!earned && giftReady && string.IsNullOrEmpty(r.PromiseDone))
            {
                var gift = new NpcPrize { Earned = true, Kind = p.Goods[ready], Label = readyName, Task = "" };
                List(p).Add(gift);
                earned = true;
            }
            if (!earned && offering && OpenPlayer(p) != null)
            {
                // Reason: "here is the tuning" was said, and nothing was given - the words must not pretend otherwise.
                r.Say = Refusal(p);
                r.GiftGold = 0;
                ClearHands();
                if (r.Action == "give_item" || r.Action == "gift")
                    r.Action = "none";
                if (!string.IsNullOrEmpty(r.Memory) && DoneClaim.IsMatch(r.Memory))
                    r.Memory = "";
                noteFor = "(" + p.Name + " has not seen the task done, so nothing is given.)";
            }
            else if (earned && (offering || ask || r.Action == "give_item" || r.Action == "gift"))
            {
                NpcPrize due = Due(p);
                if (due != null)
                {
                    r.Say = "Here. Your " + (string.IsNullOrEmpty(due.Task) ? "gift" : "reward") + " is " + due.Label + ". It is on the list. Take it.";
                    r.GiftGold = 0;
                    ClearHands();
                    if (r.Action == "give_item" || r.Action == "gift")
                        r.Action = "none";
                    openFor = p;
                    noteFor = "(" + p.Name + " sets out " + due.Label + " for you to take.)";
                }
            }
            NpcProfileStore.AddChat(p, p.Name, r.Say);
        }

        /// <summary>The talk note for a reward that was held back or set out, or null when this turn is an ordinary gift.</summary>
        public static string Hold(NpcProfile p, NpcReply r)
        {
            if (noteFor == null)
                return null;
            string note = noteFor;
            noteFor = null;
            return note;
        }

        public static void Rows(List<TalkRow> rows, NpcProfile p)
        {
            rows.Clear();
            rows.Add(new TalkRow("< Back", NpcTalkRows.Back, ""));
            NpcPrize due = Due(p);
            if (due == null)
            {
                rows.Add(new TalkRow("(Nothing is set out for you.)", NpcTalkRows.None, ""));
                return;
            }
            string mark = string.IsNullOrEmpty(due.Task) ? "GIFT" : "REWARD";
            TalkRow row = new TalkRow(mark + "   " + due.Label + "    free", NpcTalkRows.RewardTake, "");
            row.Data = due;
            rows.Add(row);
        }

        /// <summary>The player clicked the marked prize. It moves for free, and only that.</summary>
        public static string Take(NpcProfile p)
        {
            NpcPrize due = Due(p);
            if (p == null || due == null)
                return "Nothing was set out.";
            string got;
            if (due.Kind.StartsWith("gold:"))
            {
                int n;
                if (!int.TryParse(due.Kind.Substring(5), out n) || n <= 0)
                    return "There is no gold to take.";
                n = Mathf.Min(n, Mathf.Max(0, p.Gold));
                if (n <= 0)
                    return p.Name + " has no gold to give.";
                if (!dry && GameManager.HasInstance && GameManager.Instance.PlayerEntity != null)
                    GameManager.Instance.PlayerEntity.GoldPieces += n;
                p.Gold -= n;
                p.GoldGiven += n;
                got = n + " gold";
            }
            else
            {
                int at = -1;
                for (int i = 0; i < p.Goods.Count; i++)
                    if (p.Goods[i] == due.Kind)
                        at = i;
                DaggerfallUnityItem item = NpcGoods.Create(due.Kind);
                if (item == null)
                    return "That is not a real item.";
                if (at >= 0)
                    p.Goods.RemoveAt(at);
                if (!dry && GameManager.HasInstance && GameManager.Instance.PlayerEntity != null)
                    GameManager.Instance.PlayerEntity.Items.AddItem(item);
                got = item.LongName;
                if (!dry)
                    NpcOwnWordKeep.Gave(p, got);
            }
            due.Taken = true;
            due.Label = got;
            if (!dry)
            {
                NpcProfileStore.AddMemory(p, "I set out " + got + " and the stranger took it.");
                NpcProfileStore.MarkDirty();
            }
            return "You take " + got + ".";
        }

        public static void Open(IUserInterfaceManager ui, IUserInterfaceWindow previous, NpcProfile p)
        {
            if (ui == null || p == null)
                return;
            NpcTalkScreen screen = ui.TopWindow as NpcTalkScreen;
            if (screen != null)
            {
                screen.ShowReward(p);
                return;
            }
            var picker = new DaggerfallListPickerWindow(ui, previous);
            var rows = new List<TalkRow>();
            Rows(rows, p);
            int takeAt = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Code == NpcTalkRows.None)
                    continue;
                picker.ListBox.AddItem(rows[i].Label);
                if (rows[i].Code == NpcTalkRows.RewardTake)
                    takeAt = picker.ListBox.Count - 1;
            }
            if (picker.ListBox.Count == 0)
                return;
            DaggerfallListPickerWindow.OnItemPickedEventHandler pick = (index, label) =>
            {
                picker.CloseWindow();
                if (index == takeAt)
                    TalkWindowBridge.Note(p, Take(p));
            };
            picker.OnItemPicked += pick;
            picker.ListBox.OnSelectItem += () => pick(picker.ListBox.SelectedIndex, null);
            ui.PushWindow(picker);
        }

        /// <summary>Once, in play: a spoken delivery does not finish or break the task, and a finished one pays only from the list.</summary>
        public static void CheckOnce()
        {
            if (checkedOnce)
                return;
            checkedOnce = true;
            try { Debug.Log("NPC Minds reward check: " + Check()); }
            catch (System.Exception ex) { Debug.LogWarning("NPC Minds reward check: " + ex.Message); }
        }

        public static string Check()
        {
            NpcProfile wasOpen = openFor;
            string wasNote = noteFor;
            openFor = null;
            noteFor = null;
            dry = true;
            var p = new NpcProfile
            {
                Key = "reward-check",
                Name = "Reward Check",
                Gold = 40,
                Promises = new List<NpcPromise>(),
                Memories = new List<string>(),
                Goods = new List<string>(),
                Chat = new List<string>(),
                Prizes = new List<NpcPrize>()
            };
            p.Promises.Add(new NpcPromise { By = "player", Text = "deliver the message" });
            FromPromise(p, "pay you 40 gold for the message");
            var lie = new NpcReply
            {
                PromiseDone = "deliver the message",
                PromiseKept = true,
                Say = "Here is the tuning.",
                Action = "give_item",
                Memory = "The stranger delivered the message and I paid you."
            };
            BeforeChat(p, lie, "I delivered the message.");
            Heard(p, lie);
            bool open = false;
            foreach (NpcPromise pr in p.Promises)
                if (pr.By == "player" && !pr.Done)
                    open = true;
            bool noTuning = lie.Say.IndexOf("tuning", System.StringComparison.OrdinalIgnoreCase) < 0;
            bool notGiven = Due(p) == null && openFor == null;
            Earn(p, "deliver the message");
            NpcPrize due = Due(p);
            bool earned = due != null && due.Earned && due.Kind == "gold:40";
            var ask = new NpcReply { Say = "What reward?", Action = "none" };
            BeforeChat(p, ask, "Where is my reward?");
            bool listed = openFor == p && ask.Say.IndexOf("40 gold", System.StringComparison.Ordinal) >= 0;
            var rows = new List<TalkRow>();
            Rows(rows, p);
            int takes = 0;
            bool marked = false;
            foreach (TalkRow row in rows)
            {
                if (row.Code == NpcTalkRows.RewardTake)
                {
                    takes++;
                    marked = row.Label.StartsWith("REWARD");
                }
            }
            int purse = p.Gold;
            string took = Take(p);
            bool paid = p.Gold == purse - 40 && took.IndexOf("40 gold", System.StringComparison.Ordinal) >= 0 && Due(p) == null;
            string again = Take(p);
            bool once = again.IndexOf("Nothing", System.StringComparison.Ordinal) >= 0 && p.Gold == purse - 40;
            dry = false;
            openFor = wasOpen;
            noteFor = wasNote;
            bool ok = open && noTuning && notGiven && earned && listed && takes == 1 && marked && paid && once;
            return (ok ? "OK" : "FAIL") + " open=" + open + " noTuning=" + noTuning + " notGiven=" + notGiven +
                   " earned=" + earned + " listed=" + listed + " oneRow=" + (takes == 1) + " marked=" + marked +
                   " paid=" + paid + " once=" + once + " say=\"" + lie.Say + "\"";
        }

        static void ClearHands()
        {
            if (dry || !NpcMeaning.Judged)
                return;
            NpcMeaning.Now.GivesItem = "";
            NpcMeaning.Now.GivesGold = 0;
        }

        static string Refusal(NpcProfile p)
        {
            return "I have not seen that done. When it is done, the reward will be on the list and you may take it. Nothing today.";
        }

        static NpcPromise OpenPlayer(NpcProfile p)
        {
            if (p.Promises == null)
                return null;
            NpcPromise last = null;
            foreach (NpcPromise pr in p.Promises)
                if (!pr.Done && pr.By == "player")
                    last = pr;
            return last;
        }

        static string NpcPromisesText(NpcProfile p)
        {
            if (p.Promises == null)
                return "";
            var sb = new StringBuilder();
            foreach (NpcPromise pr in p.Promises)
                if (!pr.Done && pr.By == "npc")
                    sb.Append(' ').Append(pr.Text);
            return sb.ToString();
        }

        static void Fill(NpcProfile p, NpcPrize prize, string words)
        {
            Match m = GoldNum.Match(words ?? "");
            if (!m.Success && p.Promises != null)
                foreach (NpcPromise pr in p.Promises)
                    if (!pr.Done && pr.By == "npc" && (m = GoldNum.Match(pr.Text ?? "")).Success)
                        break;
            if (m.Success && p.Gold > 0)
            {
                int n;
                if (!int.TryParse(m.Groups[1].Value, out n))
                    n = 0;
                n = Mathf.Clamp(n, 1, p.Gold);
                prize.Kind = "gold:" + n;
                prize.Label = n + " gold";
                return;
            }
            int at = NpcGoods.Find(p, words);
            if (at < 0)
                at = NpcOwnWordDeed.ReadyAt(p, words);
            if (at < 0)
                at = NpcOwnWordDeed.ReadyAt(p, "");
            if (at >= 0 && at < p.Goods.Count)
            {
                prize.Kind = p.Goods[at];
                prize.Label = NpcGoods.NameOf(prize.Kind);
            }
        }

        static bool Shares(string task, string text)
        {
            if (string.IsNullOrEmpty(task) || string.IsNullOrEmpty(text))
                return false;
            string t = task.ToLowerInvariant();
            int score = 0;
            foreach (string w in text.ToLowerInvariant().Split(' ', ',', '.'))
                if (w.Length > 3 && t.Contains(w))
                    score++;
            return score > 0;
        }

        static List<NpcPrize> List(NpcProfile p)
        {
            if (p.Prizes == null)
                p.Prizes = new List<NpcPrize>();
            return p.Prizes;
        }
    }
}
