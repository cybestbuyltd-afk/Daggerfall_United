// NPC Minds - the steps of a trade (Living World: Professions).
// The profession book gives each trade its steps ("heating a blade in the forge", "hammering at the anvil").
// The town's own people work them: what a person is doing at work is the step of the hour, or - when the player
// is in the room - the step they are seen at (NpcWorkFloor). A crafter who is truly good at the trade now and
// then finishes a masterwork; it is remembered, practised, recorded, and sent out as the town's news.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTradeWork
    {
        const int MasterLevel = 60;     // skill at the trade needed for a masterwork
        const int MasterEvery = 28;     // about one chance in this many days
        const float SeenFor = 90f;      // seconds a step seen in the room stays "what they are doing"

        // trade | what a masterwork of it is
        static readonly string[] Crafts =
        {
            "smith|a blade of rare temper", "armourer|a cuirass without a flaw", "weaver|a tapestry of fine thread",
            "tailor|a robe of the finest cut", "jeweller|a ring set with a perfect stone", "carpenter|a chest joined without a nail",
        };

        static readonly Dictionary<string, List<LivingProfessions.Step>> plans = new Dictionary<string, List<LivingProfessions.Step>>();
        static readonly Dictionary<string, string> seen = new Dictionary<string, string>();
        static readonly Dictionary<string, float> seenAt = new Dictionary<string, float>();

        /// <summary>The steps of this person's trade from the book, or null when the book has none for it.</summary>
        public static List<LivingProfessions.Step> Plan(NpcProfile p)
        {
            return PlanOf(p != null ? p.Occupation ?? "" : "");
        }

        /// <summary>The steps of a guest at the tavern: a table, the bar, the hearth.</summary>
        public static List<LivingProfessions.Step> Guest()
        {
            return PlanOf("patron");
        }

        static List<LivingProfessions.Step> PlanOf(string job)
        {
            if (job.Length == 0 || job == "child")
                return null;
            List<LivingProfessions.Step> plan;
            if (!plans.TryGetValue(job, out plan))
            {
                plan = LivingProfessions.Steps(job);
                // Reason: the book is read once per trade; before the pack has started the answer is not kept.
                if (plan.Count > 0 || Time.realtimeSinceStartup > 60f)
                    plans[job] = plan;
            }
            return plan.Count > 0 ? plan : null;
        }

        /// <summary>What they are doing at their work now: the step seen in the room, else the step of the hour.</summary>
        public static string Verb(NpcProfile p, int hour)
        {
            List<LivingProfessions.Step> plan = Plan(p);
            if (plan == null)
                return "";
            float at;
            if (seenAt.TryGetValue(p.Key, out at) && Time.realtimeSinceStartup - at < SeenFor)
                return seen[p.Key];
            return plan[(Hash(p.Key) + hour) % plan.Count].Verb;
        }

        /// <summary>The player is in the room and this person is at this step.</summary>
        public static void Seen(NpcProfile p, string verb)
        {
            seen[p.Key] = verb;
            seenAt[p.Key] = Time.realtimeSinceStartup;
        }

        /// <summary>One town day: a crafter who is good enough may finish a masterwork.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                string thing = Thing(p);
                if (thing.Length == 0 || !SocietySim.CanAct(p) || (Hash(p.Key) + day) % MasterEvery != 0)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                LearnedSkill s = NpcSkills.Trade(p, l);
                string head = p.Name + " finished a masterwork";
                // Reason: the day can be run again after a load; the work is finished once.
                if (s == null || s.Level < MasterLevel || t.Journal.Exists(e => e.StartsWith(day + "|" + head)))
                    continue;
                NpcSkills.Gain(p, l, s, NpcSkills.DayPoints * 2, true);
                NpcFeelings.Feel(p, 15, 0, 0, 0, 0, "I finished a masterwork");
                NpcProfileStore.AddMemory(p, "I finished a masterwork today: " + thing + ". It is the best work of my hands so far.");
                NpcWorldStore.AddEvent(t, head + ": " + thing + ".");
                NpcWorldStore.AddNews(t.Region, t.Town, p.Name + ", " + p.Occupation + " of " + t.Town + ", finished a masterwork: " + thing + ".");
                // #region agent log
                NpcHandover.Dbg("H302", "masterwork", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"thing\":" + NpcHandover.Q(thing) + ",\"level\":" + s.Level + "}");
                // #endregion
            }
        }

        static string Thing(NpcProfile p)
        {
            string job = p != null ? p.Occupation ?? "" : "";
            foreach (string row in Crafts)
            {
                // Reason: a "blacksmith" is a smith too.
                int bar = row.IndexOf('|');
                if (job.Contains(row.Substring(0, bar)))
                    return row.Substring(bar + 1);
            }
            return "";
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char c in s ?? "")
                h = h * 31 + c;
            return h & 0x7fffffff;
        }

        /// <summary>The picture test: the trades of this town the book has steps for, and who is nearest a masterwork. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null || folk.Count == 0)
                return "no town";
            var trades = new Dictionary<string, string>();
            int withSteps = 0, working = 0;
            string best = "none";
            int bestLevel = -1;
            int hour = NpcRoutine.Hour();
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                working++;
                List<LivingProfessions.Step> plan = Plan(p);
                if (plan != null)
                {
                    withSteps++;
                    if (!trades.ContainsKey(p.Occupation))
                        trades[p.Occupation] = p.Name + " now: " + Verb(p, hour) + " (" + plan.Count + " steps)";
                }
                if (Thing(p).Length > 0)
                {
                    LearnedSkill s = NpcSkills.Best(NpcSimStore.Life(p), "craft");
                    int level = s != null ? s.Level : 0;
                    if (level > bestLevel)
                    {
                        bestLevel = level;
                        best = p.Name + " (" + p.Occupation + ", level " + level + " of " + MasterLevel + ")";
                    }
                }
            }
            string list = "";
            foreach (KeyValuePair<string, string> pair in trades)
                if (list.Length < 700)
                    list += pair.Key + " - " + pair.Value + "; ";
            return "ok=" + (withSteps > 0) + " people=" + working + " with steps=" + withSteps + " trades=" + trades.Count + " | " + list + "| nearest a masterwork: " + best;
        }
    }
}
