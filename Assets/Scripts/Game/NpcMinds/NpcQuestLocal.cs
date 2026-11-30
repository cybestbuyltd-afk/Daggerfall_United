// NPC Minds - T6.04 follow-up: a townsperson who took up a neighbour's plea really sees it through.
// Reason: NpcQuestClaim marked the plea "local:<helper>" and nothing ever ended it. A taken plea never gives up
// (only unaccepted ones do), so in a long game 249 of 698 townsfolk sat on rats in the house for up to 107 days,
// and their talk said "the player agreed to help" about a job the player never took.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcQuestLocal
    {
        public const string Prefix = "local:";
        // Reason: one in four per day is about four days of work; three a day drains an old backlog without
        // filling the town journal in one morning.
        const int FinishChance = 25, MaxPerDay = 3;

        public static bool IsLocal(NpcProfile p)
        {
            return p != null && p.NeedQuest != null && p.NeedQuest.StartsWith(Prefix);
        }

        /// <summary>The helper of a locally taken plea, or null when they are gone.</summary>
        public static NpcProfile Helper(NpcProfile need)
        {
            if (!IsLocal(need))
                return null;
            NpcProfile h = NpcProfileStore.FindByKey(need.NeedQuest.Substring(Prefix.Length));
            if (h == null || h.Status == "dead" || h.Town != need.Town || h.Region != need.Region)
                return null;
            return h;
        }

        /// <summary>Once a day per town: pleas whose cause is over end; helpers finish or hand back what they took.</summary>
        public static int Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null || rng == null)
                return 0;
            int done = 0;
            foreach (NpcProfile need in folk)
            {
                if (need == null || !NpcNeeds.Has(need) || need.Status == "dead")
                    continue;
                bool local = IsLocal(need);
                // Reason: a quest the player holds is ended by the quest itself, never from here.
                if (!local && !string.IsNullOrEmpty(need.NeedQuest))
                    continue;
                string over = CauseOver(need, ts);
                if (over != null)
                {
                    End(t, need, over);
                    continue;
                }
                if (!local || done >= MaxPerDay)
                    continue;
                NpcProfile helper = Helper(need);
                if (helper == null)
                {
                    Release(t, need, null, day);
                    continue;
                }
                // Reason: a band on the road is broken by the watch or the guilds (NpcThreatGroup), not by one helper.
                if (need.NeedCause != null && need.NeedCause.StartsWith("threat:"))
                    continue;
                if (need.NeedKind == "care" || !SocietySim.CanAct(helper) || rng.Next(100) >= FinishChance)
                    continue;
                Finish(t, need, helper, day, rng);
                done++;
            }
            return done;
        }

        /// <summary>Why this plea has nothing left to ask for, or null while its cause still stands.</summary>
        static string CauseOver(NpcProfile need, TownSim ts)
        {
            string cause = need.NeedCause;
            if (string.IsNullOrEmpty(cause))
                return null;
            if (cause.StartsWith(NpcPersonKin.CausePrefix))
            {
                NpcProfile kin = NpcProfileStore.FindByKey(cause.Substring(NpcPersonKin.CausePrefix.Length));
                if (kin == null)
                    return null;
                if (kin.Status == "dead")
                    return kin.Name + " has died";
                return NpcPersonKin.IsDistressed(kin) ? null : kin.Name + " is on the mend";
            }
            if (cause.StartsWith("threat:") && ts != null)
            {
                string id, name, camp, status;
                int members, gold, born, defeat;
                bool alive = NpcThreatGroup.Active(ts, out id, out name, out members, out gold, out camp, out born, out status, out defeat);
                if (!alive || "threat:" + id != cause)
                    return "the band that caused it is gone";
            }
            return null;
        }

        static void End(TownState t, NpcProfile need, string why)
        {
            NpcProfileStore.AddMemory(need, "My plea ended: " + why + ".");
            NpcWorldStore.Record(t, need.Name + "'s plea ended - " + why + ".");
            NpcLedger.Record("need", "cancelled", need.Key, need.Name, need.Region, need.Town, "need: " + need.NeedText, why, 0);
            NpcNeeds.Clear(need);
        }

        /// <summary>The helper cannot go on (dead, moved away, or failed): the plea is open again from today.</summary>
        static void Release(TownState t, NpcProfile need, NpcProfile helper, int day)
        {
            string who = helper != null ? helper.Name : "The one who took up my plea";
            NpcProfileStore.AddMemory(need, who + " could not see it through: " + need.NeedText);
            NpcWorldStore.Record(t, need.Name + "'s plea is open again" + (helper != null ? " - " + helper.Name + " could not end it." : " - their helper is gone."));
            need.NeedQuest = "";
            // Reason: the twenty days of hoping count again, or the plea would be given up the morning after.
            need.NeedDay = day;
        }

        /// <summary>The helper does the job. Vermin in a house always ends; a beast or thief in a far lair follows skill.</summary>
        public static bool Finish(TownState t, NpcProfile need, NpcProfile helper, int day, System.Random rng)
        {
            string text = need.NeedText, kind = need.NeedKind;
            string beast = (need.NeedFoe ?? "").Replace('_', ' ').ToLowerInvariant();
            bool house = kind == "clear_house";
            bool won = house || rng.Next(100) < Mathf.Clamp(helper.Skill, 25, 85);
            if (!won)
            {
                NpcProfileStore.AddMemory(helper, "I went after " + need.Name + "'s trouble and came back with nothing: " + text);
                NpcLedger.Record("need", "open", helper.Key, helper.Name, need.Region, need.Town, "need: " + text, "local help failed for " + need.Name, 0);
                Release(t, need, helper, day);
                return false;
            }
            string pests = need.NeedFoe == "Spider" ? "spiders" : "rats";
            string foe = beast.Length > 0 ? beast : "one";
            string deed = house ? "cleared the " + pests + " out of " + need.Name + "'s house"
                        : kind == "retrieve" ? "brought back what " + need.Name + " had lost"
                        : "hunted down the " + foe + " that troubled " + need.Name;
            // The same deed in the words of the one who was helped.
            string mine = house ? "cleared the " + pests + " out of my house"
                        : kind == "retrieve" ? "brought back what I had lost"
                        : "hunted down the " + foe + " that troubled me";
            // Reason: thanks are paid only from gold the person really has.
            int thanks = Mathf.Min(need.Gold, house ? 3 : 10);
            if (thanks > 0)
            {
                need.Gold -= thanks;
                helper.Gold += thanks;
            }
            NpcProfileStore.AddMemory(need, helper.Name + " " + mine + ".");
            NpcProfileStore.AddMemory(helper, "I " + deed + ".");
            NpcFeelings.Feel(need, 25, -10, -10, -15, 0, helper.Name + " solved my problem");
            NpcTiesRich.Shift(need, helper, 8, 10, 8, 0, 0, 10, "took up my plea and saw it through");
            NpcTiesRich.Shift(helper, need, 4, 2, 0, 0, 0, 0, "I helped them");
            // Reason: learning comes from deeds really done.
            helper.Skill = Mathf.Min(100, helper.Skill + 1);
            NpcWorldStore.Record(t, helper.Name + " " + deed + (thanks > 0 ? " and was thanked with " + thanks + " gold." : "."));
            NpcLedger.Record("need", "resolved", helper.Key, helper.Name, need.Region, need.Town, "need: " + text, "local help for " + need.Name, 0);
            NpcNeeds.Clear(need);
            return true;
        }

        /// <summary>Chord check: a taken plea is finished by its helper, and a plea whose helper is gone opens again.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            NpcProfile a = null, h = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || p.Protected)
                    continue;
                if (a == null) { a = p; continue; }
                h = p;
                break;
            }
            if (t == null || a == null || h == null)
                return "localHelp ok=False need two adults";
            NpcNeeds.Clear(a);
            NpcNeeds.Set(a, "clear_house", "Giant_rat", "Rats have got into my house. I can't sleep for the scratching.");
            a.NeedQuest = Prefix + h.Key;
            int journal0 = t.Journal.Count, skill0 = h.Skill;
            bool won = Finish(t, a, h, day, new System.Random(1));
            bool finished = won && !NpcNeeds.Has(a) && h.Skill >= skill0 &&
                            a.Memories.Exists(m => m != null && m.IndexOf(h.Name + " cleared the rats out of my house") >= 0) &&
                            h.Memories.Exists(m => m != null && m.IndexOf("I cleared the rats out of " + a.Name) >= 0) &&
                            t.Journal.Count > 0 && t.Journal[t.Journal.Count - 1].IndexOf("cleared the rats") >= 0;
            NpcNeeds.Set(a, "bounty", "Orc", "An orc nearly killed me out in the wilds.");
            a.NeedQuest = Prefix + "nobody|at|all";
            a.NeedDay = day - 30;
            Day(t, ts, new List<NpcProfile> { a }, day, new System.Random(1));
            bool reopened = NpcNeeds.Has(a) && a.NeedQuest == "" && a.NeedDay == day;
            NpcNeeds.Clear(a);
            // Ten town days on the pleas this town really holds: the ones neighbours took up must get fewer.
            int open0 = folk.FindAll(IsLocal).Count;
            for (int d = 1; d <= 10; d++)
                Day(t, ts, folk, day + d, new System.Random(day + d));
            int open1 = folk.FindAll(IsLocal).Count;
            bool drained = open0 == 0 || open1 < open0;
            return "localHelp finished=" + finished + " reopened=" + reopened + " journal=" + (t.Journal.Count - journal0) +
                   " taken=" + open0 + "->" + open1 + " ok=" + (finished && reopened && drained);
        }
    }
}
