// NPC Minds - blocked roads: bandits cut wagons until a real bounty wins or they move on.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRoadBlock
    {
        const int FadeDays = 30;

        public static bool RoadBlocked(TownSim ts)
        {
            return ts != null && !string.IsNullOrEmpty(ts.Blocked);
        }

        public static string BlockText(TownSim ts)
        {
            return ts != null ? ts.Blocked : "";
        }

        /// <summary>Empty market for days: a named band cuts the wagons; the hardest-hit trader asks for help.</summary>
        public static void MaybeBlockRoad(TownState t, TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            if (RoadBlocked(ts) || ts.ShortDays < 3 || rng.NextDouble() > 0.5)
                return;
            NpcProfile victim = null;
            foreach (NpcProfile p in folk)
                if (SocietySim.CanAct(p) && !NpcNeeds.Has(p) && !p.Protected &&
                    (p.Occupation == "merchant" || p.Occupation == "innkeeper" || p.Occupation == "farmer" ||
                     p.Occupation == "cook"))
                    victim = p;
            if (victim == null)
                return;
            int day = NpcWorldStore.Today();
            string band = NpcThreatGroup.Spawn(t, ts, day, rng);
            if (string.IsNullOrEmpty(band))
                return;
            ts.Blocked = "the " + band + " are robbing the supply wagons on the road";
            ts.BlockedBy = victim.Key;
            ts.BlockedDay = day;
            ts.BlockedWon = false;
            string id, nm, camp, st;
            int mem, g, born, def;
            if (!NpcThreatGroup.Active(ts, out id, out nm, out mem, out g, out camp, out born, out st, out def))
                camp = "the wilds near " + t.Town;
            NpcNeeds.Set(victim, "bounty", "Rogue", "The " + band + " rob every wagon that comes to " + t.Town +
                " - the market is empty and people go hungry. Their camp is at " + camp + ".");
            NpcQuestClaim.BindThreat(victim, ts);
            NpcWorldStore.AddEvent(t, "The " + band + " are robbing the wagons bound for " + t.Town +
                "; the market stays empty.");
            NpcWorldStore.AddNews(t.Region, t.Town, "The " + band + " cut off the road to " + t.Town + ".");
            NpcSimStore.Remember(ts, "crisis", "The " + band + " cut off the road and the market went empty.");
        }

        /// <summary>Won bounty reopens; give-up/death waits FadeDays then robbers leave (never false "driven off").</summary>
        public static void RoadCleared(TownState t, TownSim ts, int day)
        {
            if (!RoadBlocked(ts))
                return;
            if (ts.BlockedDay < 0)
                ts.BlockedDay = day;
            NpcProfile holder = NpcProfileStore.FindByKey(ts.BlockedBy);
            string text;
            if (ts.BlockedWon)
            {
                NpcThreatGroup.Defeat(t, ts, day, "camp");
                text = "The band on the road was driven off" +
                    (holder != null ? " - " + holder.Name + "'s plea was answered" : "") +
                    ", and the wagons reached " + t.Town + " again.";
                NpcSimStore.Remember(ts, "defence", text, holder != null ? holder.Name : "");
            }
            else if (day - ts.BlockedDay >= FadeDays)
            {
                NpcThreatGroup.Defeat(t, ts, day, "moved");
                text = "The robbers on the road to " + t.Town +
                    " moved on - no one drove them off - and the wagons came again.";
                NpcSimStore.Remember(ts, "crisis", text);
            }
            else
                return;
            ts.Blocked = "";
            ts.BlockedBy = "";
            ts.BlockedDay = -1;
            ts.BlockedWon = false;
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
        }

        /// <summary>Only a won bounty on the blocked-road plea marks the road cleared.</summary>
        public static void OnNeedEnded(NpcProfile p, bool success)
        {
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (ts != null && RoadBlocked(ts) && ts.BlockedBy == p.Key && p.NeedKind == "bounty" && success)
                ts.BlockedWon = true;
        }
    }
}
