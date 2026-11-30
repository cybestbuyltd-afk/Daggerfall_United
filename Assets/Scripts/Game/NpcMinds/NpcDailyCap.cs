// NPC Minds - daily caps on what talk alone can change in one NPC: opinion gained, beliefs shifted and life-goal progress.
// Reason: an endless stream of sweet words must not buy a best friend, convict a neighbour or fulfil a life dream in one day.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDailyCap
    {
        public const int OpinionPerDay = 15, BeliefPerDay = 40, GoalPerDay = 5, GoalTalkCeiling = 80;

        /// <summary>
        /// How much of today's budget under this key is already used ("opinion|...", "potion|key", "back|a>b").
        /// Reason: the budget lived in memory, so a reload the same day or a restart handed out a fresh one; it now rides
        /// in the sim state, which goes into every save and is rewound with it.
        /// </summary>
        public static int Spent(string key)
        {
            List<string> log = Log();
            string head = NpcProfileStore.CurrentDay() + "|" + key + "#";
            foreach (string e in log)
            {
                int n;
                if (e.StartsWith(head) && int.TryParse(e.Substring(head.Length), out n))
                    return n;
            }
            return 0;
        }

        public static void Spend(string key, int amount)
        {
            if (amount <= 0)
                return;
            List<string> log = Log();
            string head = NpcProfileStore.CurrentDay() + "|" + key + "#";
            int total = Spent(key) + amount;
            log.RemoveAll(e => e.StartsWith(head));
            log.Add(head + total);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Today's entries ("day|key#amount"); older days are dropped.</summary>
        static List<string> Log()
        {
            SimState s = NpcSimStore.State;
            if (s.Today == null)
                s.Today = new List<string>();
            string day = NpcProfileStore.CurrentDay() + "|";
            if (s.Today.Count > 0 && !s.Today[0].StartsWith(day))
                s.Today.RemoveAll(e => !e.StartsWith(day));
            return s.Today;
        }

        /// <summary>
        /// Lets through as much of the wanted change as today's budget for this NPC and kind allows.
        /// Only gains are capped when gainsOnly is set (a threat must still hurt in full).
        /// </summary>
        public static int Take(NpcProfile p, string kind, int wanted, int perDay, bool gainsOnly)
        {
            if (p == null || wanted == 0 || (gainsOnly && wanted < 0))
                return wanted;
            string key = kind + "|" + p.Region + "|" + p.Town + "|" + p.Name;
            int room = Mathf.Max(0, perDay - Spent(key));
            int allowed = Mathf.Clamp(Mathf.Abs(wanted), 0, room);
            Spend(key, allowed);
            int result = wanted < 0 ? -allowed : allowed;
            // #region agent log
            if (result != wanted)
                NpcHandover.Dbg("H16", "daily cap", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(kind) + ",\"wanted\":" + wanted + ",\"allowed\":" + result + "}");
            // #endregion
            return result;
        }
    }
}
