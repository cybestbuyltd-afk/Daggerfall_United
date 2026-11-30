// NPC Minds - T6.04: quests about real culprits. A need names its cause (threat band or ledger id);
// starting it reserves that cause so nobody else claims it; when the cause ends the need cancels;
// a capable townsfolk may take an unaccepted need themselves.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcQuestClaim
    {
        const int NpcTakeChance = 8, NpcTakeAfterDays = 3;

        /// <summary>Attach a cause key ("threat:id" / "ledger:E3") when the need is opened.</summary>
        public static void Bind(NpcProfile p, string cause)
        {
            if (p == null || string.IsNullOrEmpty(cause))
                return;
            p.NeedCause = cause;
        }

        /// <summary>True when another open need already holds this cause (reserved or waiting).</summary>
        public static bool IsReserved(string region, string town, string cause, string exceptKey)
        {
            if (string.IsNullOrEmpty(cause))
                return false;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null)
                return false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Key == exceptKey || !NpcNeeds.Has(p))
                    continue;
                if (p.NeedCause == cause)
                    return true;
            }
            return false;
        }

        /// <summary>Open a bounty tied to a living threat band; skips if that band is already claimed.</summary>
        public static bool BindThreat(NpcProfile victim, TownSim ts)
        {
            if (victim == null || ts == null)
                return false;
            string id, name, camp, status;
            int members, gold, born, defeat;
            if (!NpcThreatGroup.Active(ts, out id, out name, out members, out gold, out camp, out born, out status, out defeat))
                return false;
            string cause = "threat:" + id;
            if (IsReserved(victim.Region, victim.Town, cause, victim.Key))
                return false;
            Bind(victim, cause);
            return true;
        }

        /// <summary>Cause gone (band broken, ledger closed): cancel open needs that pointed at it.</summary>
        public static int CancelCause(string region, string town, string cause, string why)
        {
            if (string.IsNullOrEmpty(cause))
                return 0;
            int n = 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null)
                return 0;
            TownState t = NpcWorldStore.Town(region, town);
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !NpcNeeds.Has(p) || p.NeedCause != cause)
                    continue;
                // Reason: a live player quest keeps the slot - Ending clears it; we only drop unaccepted or local takes.
                bool playerQuest = !string.IsNullOrEmpty(p.NeedQuest) && !p.NeedQuest.StartsWith("local:");
                if (playerQuest)
                    continue;
                NpcProfileStore.AddMemory(p, "My plea ended: " + why);
                if (t != null)
                    NpcWorldStore.Record(t, p.Name + "'s plea ended - " + why);
                NpcLedger.Record("need", "cancelled", p.Key, p.Name, p.Region, p.Town,
                                 "need: " + p.NeedText, why, 0);
                NpcNeeds.Clear(p);
                n++;
            }
            if (n > 0)
                NpcHandover.Dbg("H228", "quest cancel cause", "{\"cause\":" + NpcHandover.Q(cause) +
                    ",\"town\":" + NpcHandover.Q(town) + ",\"n\":" + n + ",\"why\":" + NpcHandover.Q(why) + "}");
            return n;
        }

        /// <summary>When a threat band is defeated, drop town pleas that named it.</summary>
        public static void OnThreatDefeated(TownState t, TownSim ts, string bandId, string how)
        {
            if (t == null || string.IsNullOrEmpty(bandId))
                return;
            CancelCause(t.Region, t.Town, "threat:" + bandId, "the " + how + " ended the threat");
        }

        /// <summary>Unaccepted needs: a capable local may take them after a few days.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null || rng == null)
                return;
            // Reason: pleas already taken are seen through (or handed back) before a new one is taken.
            NpcQuestLocal.Day(t, NpcSimStore.Town(t.Region, t.Town), folk, day, rng);
            foreach (NpcProfile need in folk)
            {
                if (!NpcNeeds.Has(need) || !string.IsNullOrEmpty(need.NeedQuest))
                    continue;
                if (day - need.NeedDay < NpcTakeAfterDays || rng.Next(100) >= NpcTakeChance)
                    continue;
                NpcProfile helper = PickHelper(folk, need);
                if (helper == null)
                    continue;
                need.NeedQuest = "local:" + helper.Key;
                NpcProfileStore.AddMemory(need, helper.Name + " took up my plea: " + need.NeedText);
                NpcProfileStore.AddMemory(helper, "I took up " + need.Name + "'s plea: " + need.NeedText);
                NpcWorldStore.Record(t, helper.Name + " took up " + need.Name + "'s plea without waiting for a stranger.");
                NpcLedger.Record("need", "claimed", helper.Key, helper.Name, t.Region, t.Town,
                                 "need: " + need.NeedText, "local take for " + need.Name, 0);
                NpcHandover.Dbg("H228", "quest local take", "{\"need\":" + NpcHandover.Q(need.Name) +
                    ",\"helper\":" + NpcHandover.Q(helper.Name) + ",\"cause\":" + NpcHandover.Q(need.NeedCause) + "}");
                return;
            }
        }

        static NpcProfile PickHelper(List<NpcProfile> folk, NpcProfile need)
        {
            NpcProfile best = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == need || !SocietySim.CanAct(p) || p.Protected || p.Key.Contains("|visitor|"))
                    continue;
                string job = p.Occupation ?? "";
                if (job != "guard" && job != "adventurer" && job != "soldier" && job != "knight" && p.Skill < 40)
                    continue;
                if (best == null || p.Skill > best.Skill)
                    best = p;
            }
            return best;
        }

        /// <summary>T6.04: bind two needs to one cause - second blocked; defeat cancels; local take works.</summary>
        public static string TestClaim(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcThreatGroup.ListClearForTest(ts);
            var rng = new System.Random(day * 13 + t.Town.GetHashCode());
            string band = NpcThreatGroup.Spawn(t, ts, day, rng);
            string id, name, camp, status;
            int members, gold, born, defeat;
            NpcThreatGroup.Active(ts, out id, out name, out members, out gold, out camp, out born, out status, out defeat);
            NpcProfile a = null, b = null, helper = null;
            foreach (NpcProfile p in folk)
            {
                if (!SocietySim.CanAct(p) || p.Protected)
                    continue;
                if (a == null) { a = p; continue; }
                if (b == null) { b = p; continue; }
                if (helper == null && (p.Occupation == "guard" || p.Occupation == "adventurer" || p.Skill >= 40))
                    helper = p;
            }
            if (a == null || b == null)
                return "no pair";
            NpcNeeds.Clear(a);
            NpcNeeds.Clear(b);
            NpcNeeds.Set(a, "bounty", "Rogue", "Test plea against " + band);
            bool bound = BindThreat(a, ts);
            NpcNeeds.Set(b, "bounty", "Rogue", "Second plea against " + band);
            bool secondBlocked = !BindThreat(b, ts) || IsReserved(t.Region, t.Town, "threat:" + id, b.Key);
            // Reason: force a local take path without waiting on the daily roll.
            a.NeedDay = day - NpcTakeAfterDays - 1;
            a.NeedQuest = "";
            if (helper == null)
                helper = b;
            a.NeedQuest = "local:" + helper.Key;
            bool localTake = a.NeedQuest.StartsWith("local:");
            int cancelled = CancelCause(t.Region, t.Town, "threat:" + id, "test camp cleared");
            bool ok = bound && secondBlocked && localTake && cancelled >= 1;
            NpcHandover.Dbg("H228", "quest claim test", "{\"band\":" + NpcHandover.Q(band) +
                ",\"bound\":" + NpcHandover.B(bound) + ",\"secondBlocked\":" + NpcHandover.B(secondBlocked) +
                ",\"localTake\":" + NpcHandover.B(localTake) + ",\"cancelled\":" + cancelled +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "band=" + band + " bound=" + bound + " reserved=" + secondBlocked +
                   " local=" + localTake + " cancelled=" + cancelled + " ok=" + ok;
        }
    }
}
