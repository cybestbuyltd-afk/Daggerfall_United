// NPC Minds - gold an NPC agreed to pay ("I'll reward you with 10 gold coins") is a debt, not a gift: when they pay up
// it is paid in gold from their own purse - never swapped for a random item from their goods, never held back by the
// daily gift limit.
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcDebt
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        // Their own memory of the deal: "I agreed to pay Mario 10 gold coins for ...".
        static readonly Regex Agreed = new Regex(@"^I\b[^.!?]*\b(agreed|promised|offered|will|'ll)\b[^.!?]*\b(pay|reward|give)\w*\b[^.!?]{0,60}?\b(\d+)\s*(gold|coins?|septims?)", I);
        static readonly Regex Paid = new Regex(@"^I paid the stranger \d+ gold", I);
        static readonly Regex GoldTalk = new Regex(@"\b(gold|coins?|septims?|payment|pay|paid)\b", I);

        static readonly Regex Borrow = new Regex(@"\b(lend|loan|borrow|pay (you|it) back|repay)\b", I);

        /// <summary>
        /// Gold just handed to a player who asked to borrow it is a loan the NPC remembers and expects back.
        /// Returns the game line, or "" for a plain gift.
        /// </summary>
        public static string Lent(NpcProfile p, int amount)
        {
            // Reason: "lend me 15 gold" came a line before "yes, I'll take the 10 now" - the loan is asked for over a few lines.
            string asked = "";
            int lines = 0;
            for (int i = p.Chat.Count - 1; i >= 0 && lines < 3; i--)
                if (p.Chat[i].StartsWith("Player:"))
                {
                    asked += " " + p.Chat[i];
                    lines++;
                }
            // #region agent log
            NpcHandover.Dbg("H74", "loan?", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"asked\":" + NpcHandover.Q(asked) + ",\"amount\":" + amount + "}");
            // #endregion
            if (!Borrow.IsMatch(asked))
                return "";
            NpcProfileStore.AddMemory(p, "I lent the stranger " + amount + " gold; they promised to pay it back.");
            return " (It is a loan - " + p.Name + " expects it back.)";
        }

        /// <summary>The reply speaks of handing over money.</summary>
        public static bool SpeaksGold(string say)
        {
            return GoldTalk.IsMatch(say ?? "");
        }

        /// <summary>Gold they agreed to pay and have not paid yet, or 0.</summary>
        public static int Owed(NpcProfile p)
        {
            if (p == null || p.Memories == null)
                return 0;
            for (int i = p.Memories.Count - 1; i >= 0; i--)
            {
                string m = p.Memories[i] ?? "";
                if (Paid.IsMatch(m))
                    return 0;
                Match a = Agreed.Match(m);
                int n;
                if (a.Success && int.TryParse(a.Groups[3].Value, out n) && n > 0)
                    return n;
            }
            return 0;
        }

        /// <summary>
        /// The reply pays money (the AI's meaning.gives_gold; without a judged meaning: gift_gold set and the words speak
        /// of gold) and they owe the player by agreement: pays the agreed sum. Returns the game line, or null when this is
        /// no debt being paid (the caller handles it as before).
        /// </summary>
        public static string Settle(NpcProfile p, NpcReply r)
        {
            if (p == null || r == null)
                return null;
            bool pays = NpcMeaning.Judged ? NpcMeaning.Now.GivesGold > 0 : r.GiftGold > 0 && SpeaksGold(r.Say);
            if (!pays)
                return null;
            int owed = Owed(p);
            // #region agent log
            if (NpcMeaning.Judged)
                NpcHandover.Dbg("H47", "debt judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"givesGold\":" + NpcMeaning.Now.GivesGold + ",\"owed\":" + owed + "}");
            // #endregion
            if (owed <= 0)
                return null;
            int amount = Mathf.Min(owed, Mathf.Max(0, p.Gold));
            // #region agent log
            NpcHandover.Dbg("H40", "debt paid", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"owed\":" + owed + ",\"paid\":" + amount + ",\"npcGold\":" + p.Gold + "}");
            // #endregion
            if (amount <= 0)
                return "(" + p.Name + " has no gold left to pay you.)";
            GameManager.Instance.PlayerEntity.GoldPieces += amount;
            p.Gold -= amount;
            p.GoldGiven += amount;
            NpcOwnWordKeep.Gave(p, "gold");
            if (NpcMeaning.Judged)
                NpcMeaning.Now.GivesGold = 0;
            NpcProfileStore.AddMemory(p, "I paid the stranger " + amount + " gold, as we agreed.");
            return amount < owed
                ? "(" + p.Name + " pays you " + amount + " gold - all they have of the " + owed + " agreed.)"
                : "(" + p.Name + " pays you " + amount + " gold, as agreed.)";
        }
    }
}
