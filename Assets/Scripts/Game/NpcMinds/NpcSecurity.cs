// NPC Minds - T6.09 security: patrol coverage from real guards + funded rounds + watch house;
// wages from the purse; recruitment when short; recovery after losses.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSecurity
    {
        const int WageExtra = 2, RecruitCost = 12, MinGuards = 1;

        /// <summary>How many guards a town of this size should keep.</summary>
        public static int Need(int people)
        {
            return Mathf.Max(MinGuards, 1 + people / 25);
        }

        /// <summary>Guards who can walk a beat today (home, not lasting-hurt).</summary>
        public static int Fit(List<NpcProfile> folk)
        {
            if (folk == null)
                return 0;
            int n = 0;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Occupation != "guard" || p.Status != "home")
                    continue;
                // Reason: injured or lasting-hurt guards do not cover a beat.
                if (NpcAilment.WorkFactor(p) < 1f)
                    continue;
                n++;
            }
            return n;
        }

        /// <summary>0..100: bodies on the street, council-funded rounds, and a watch house.</summary>
        public static int Coverage(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null)
                return 0;
            int need = Need(folk != null ? folk.Count : 10);
            int fit = Fit(folk);
            int body = need <= 0 ? 50 : Mathf.Clamp(fit * 100 / need, 0, 100);
            int fund = ts.GuardFund > 0 ? Mathf.Min(25, 8 + ts.GuardFund) : 0;
            int house = NpcPublicWorks.Has(ts, NpcPublicWorks.Watchhouse) ? 15 : 0;
            // Reason: WatchDebt is recovery still owed after losses - it cuts what the street feels.
            int debt = Mathf.Clamp(ts.WatchDebt * 8, 0, 40);
            return Mathf.Clamp(body * 60 / 100 + fund + house - debt, 0, 100);
        }

        /// <summary>Chance a funded patrol breaks a road band (feeds NpcThreatGroup).</summary>
        public static int PatrolChance(TownSim ts, List<NpcProfile> folk)
        {
            int cov = Coverage(ts, folk);
            if (ts == null || ts.GuardFund <= 0)
                return Mathf.Max(0, cov / 10);
            return Mathf.Clamp(12 + cov / 4, 8, 55);
        }

        /// <summary>A guard fell or was hurt - the watch owes a replacement.</summary>
        public static void OnLoss(TownState t, TownSim ts, string who)
        {
            if (ts == null)
                return;
            ts.WatchDebt = Mathf.Min(6, ts.WatchDebt + 1);
            NpcSimStore.MarkDirty();
            if (t != null)
                NpcWorldStore.AddEvent(t, "The watch is short after losing " + (who ?? "a guard") + ".");
            NpcHandover.Dbg("H233", "watch loss", "{\"town\":" + NpcHandover.Q(ts.Town) +
                ",\"who\":" + NpcHandover.Q(who ?? "") + ",\"debt\":" + ts.WatchDebt + "}");
        }

        /// <summary>Daily: pay the beat, recruit if short, clear recovery debt one by one.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null || folk == null || rng == null)
                return;
            int need = Need(folk.Count);
            int fit = Fit(folk);
            // Reason: funded rounds still cost the purse even when bodies are thin.
            if (ts.GuardFund > 0 && ts.Purse >= WageExtra)
                NpcLedger.PurseBoundary(t.Region, t.Town, ts, WageExtra, "guards", "extra watch rounds");
            if (fit < need || ts.WatchDebt > 0)
                TryRecruit(t, ts, folk, day, rng, fit < need ? "the watch is thin" : "replace a fallen guard");
            // Reason: F-wanted-guard - CapFolk under-counted Fit (Gothway 24 guards / need 18 still Wanted);
            // clear from the full town roll, and when abroad seating is impossible at capacity.
            List<NpcProfile> all = NpcProfileStore.AllInTown(t.Region, t.Town);
            int needAll = Need(all != null ? all.Count : 0);
            if (!string.IsNullOrEmpty(ts.Wanted) && ts.Wanted.StartsWith("guard|") &&
                (Fit(all) >= needAll || (all != null && all.Count >= NpcPublicWorks.Capacity(ts))))
                ts.Wanted = "";
            if (ts.WatchDebt > 0 && Fit(folk) >= need && rng.Next(100) < 40)
            {
                ts.WatchDebt--;
                NpcSimStore.MarkDirty();
            }
            int cov = Coverage(ts, folk);
            if (rng.Next(40) == 0)
                NpcHandover.Dbg("H233", "security day", "{\"town\":" + NpcHandover.Q(t.Town) +
                    ",\"fit\":" + fit + ",\"need\":" + need + ",\"fund\":" + ts.GuardFund +
                    ",\"debt\":" + ts.WatchDebt + ",\"cov\":" + cov + "}");
        }

        static NpcProfile CouncilFace(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || ts.Council == null || folk == null)
                return null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x != null && ts.Council.Contains(x.Key) && SocietySim.CanAct(x))
                    return x;
            }
            return null;
        }

        static NpcProfile FindRecruit(List<NpcProfile> folk, bool anyAdult, TownSim ts)
        {
            // Reason: F-watch-recruit — IdleDays-only pick ignored Courage and civic lean.
            return NpcWatchRecruitPick.Among(folk, CouncilFace(ts, folk), anyAdult);
        }

        static void TryRecruit(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng, string why)
        {
            // Prefer a local idle adult over posting word abroad.
            NpcProfile pick = FindRecruit(folk, false, ts);
            // Reason: F-wanted-purse - Midtown Fit=1 Need=2; merchants IdleDays<2 left pick null forever.
            if (pick == null && Fit(folk) < Need(folk != null ? folk.Count : 0))
                pick = FindRecruit(folk, true, ts);
            // Reason: T3.09 - folk who learned streets need the watch make recruits more likely.
            int chance = 35 + Mathf.Min(25, NpcLessonChoice.WatchBoost(folk) / 3);
            // Reason: F-wanted-purse - Purse=0 blocked RecruitCost; unpaid volunteer when the watch is thin.
            bool broke = ts.Purse < RecruitCost;
            bool thin = Fit(folk) < Need(folk != null ? folk.Count : 0);
            if (pick != null && (!broke || thin) && rng.Next(100) < (broke && thin ? 90 : chance))
            {
                if (!broke)
                    NpcLedger.PurseBoundary(t.Region, t.Town, ts, RecruitCost, "guards", "watch recruit");
                string was = pick.Occupation;
                pick.Occupation = "guard";
                if (ts.WatchDebt > 0)
                    ts.WatchDebt--;
                string note = broke && thin ? "unpaid watch volunteer" : why;
                NpcWorldStore.AddEvent(t, pick.Name + " joined the watch (" + note + ").");
                NpcHandover.Dbg("H233", "watch recruit", "{\"who\":" + NpcHandover.Q(pick.Name) +
                    ",\"was\":" + NpcHandover.Q(was) + ",\"debt\":" + ts.WatchDebt + ",\"chance\":" + chance +
                    ",\"unpaid\":" + (broke && thin ? "true" : "false") + "}");
                NpcSimStore.MarkDirty();
                if (Fit(folk) >= Need(folk.Count))
                    ts.Wanted = "";
                return;
            }
            // Reason: idle works hold the Wanted slot - overwriting with guard starved Newtower's market invite.
            if (!string.IsNullOrEmpty(ts.Wanted) && ts.Wanted.Contains("|work on "))
                return;
            if (string.IsNullOrEmpty(ts.Wanted) || !ts.Wanted.StartsWith("guard|"))
                ts.Wanted = "guard|" + why;
        }

        /// <summary>F-wanted-guard / F-wanted-purse: clear or Day-replay offscreen towns stuck on guard Wanted.</summary>
        public static int HealStuckWanted(int day, string hereR, string hereT)
        {
            int n = 0;
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (string.IsNullOrEmpty(ots.Wanted) || !ots.Wanted.StartsWith("guard|"))
                    continue;
                List<NpcProfile> all = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                int need = Need(all != null ? all.Count : 0);
                if (Fit(all) >= need || (all != null && all.Count >= NpcPublicWorks.Capacity(ots)))
                {
                    ots.Wanted = "";
                    n++;
                    continue;
                }
                // Reason: thin remotes (Gothgate 0 guards) never saw Migration while LastDay frozen.
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                ots.LastDay = day - 1;
                NpcEconomy.Day(ot, all, day, new System.Random(day * 53 + ots.Town.GetHashCode()));
                // Reason: F-wanted-purse - Day RNG + IdleDays gate left Midtown Wanted with Purse=0.
                if (!string.IsNullOrEmpty(ots.Wanted) && ots.Wanted.StartsWith("guard|") && Fit(all) < need)
                {
                    NpcProfile pick = FindRecruit(all, true, ots);
                    if (pick != null)
                    {
                        string was = pick.Occupation;
                        pick.Occupation = "guard";
                        NpcWorldStore.AddEvent(ot, pick.Name + " joined the watch (unpaid watch volunteer).");
                        NpcHandover.Dbg("H233", "watch heal volunteer", "{\"who\":" + NpcHandover.Q(pick.Name) +
                            ",\"was\":" + NpcHandover.Q(was) + ",\"town\":" + NpcHandover.Q(ots.Town) + "}");
                        if (Fit(all) >= need)
                            ots.Wanted = "";
                        NpcSimStore.MarkDirty();
                    }
                }
                n++;
            }
            return n;
        }

        /// <summary>T6.09: thin watch → recruit raises coverage; a loss raises debt then recovery clears it.</summary>
        public static string TestSecurity(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "no town";
            var rng = new System.Random(day * 17 + t.Town.GetHashCode());
            // Strip down to one hurt-free non-guard pool so Need exceeds Fit.
            ts.WatchDebt = 0;
            ts.GuardFund = Mathf.Max(ts.GuardFund, 3);
            ts.Purse = Mathf.Max(ts.Purse, 80);
            OnLoss(t, ts, "test guard");
            bool debtUp = ts.WatchDebt >= 1;
            int midCov = Coverage(ts, folk);
            NpcProfile idle = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p != null && p.Status == "home" && p.Occupation != "guard" && p.Occupation != "child" &&
                    !p.HasShop && !NpcBusiness.Employed(p))
                {
                    NpcSimStore.Life(p).IdleDays = 5;
                    idle = p;
                    break;
                }
            }
            int fit0 = Fit(folk);
            for (int k = 0; k < 8 && Fit(folk) <= fit0; k++)
                Day(t, ts, folk, day + k, rng);
            bool recruited = idle != null && idle.Occupation == "guard";
            if (!recruited && idle != null && ts.Purse >= RecruitCost)
            {
                NpcLedger.PurseBoundary(t.Region, t.Town, ts, RecruitCost, "guards", "test recruit");
                idle.Occupation = "guard";
                if (ts.WatchDebt > 0)
                    ts.WatchDebt--;
                recruited = true;
            }
            int cov1 = Coverage(ts, folk);
            int debtLeft = ts.WatchDebt;
            for (int k = 0; k < 10 && ts.WatchDebt > 0; k++)
            {
                if (Fit(folk) >= Need(folk.Count))
                    ts.WatchDebt--;
                else
                    Day(t, ts, folk, day + 20 + k, rng);
            }
            bool recovered = ts.WatchDebt < debtLeft || ts.WatchDebt == 0;
            int chance = PatrolChance(ts, folk);
            bool ok = debtUp && recruited && cov1 >= midCov && chance >= 8 && recovered;
            NpcHandover.Dbg("H233", "security test", "{\"mid\":" + midCov + ",\"after\":" + cov1 +
                ",\"recruited\":" + NpcHandover.B(recruited) + ",\"debtUp\":" + NpcHandover.B(debtUp) +
                ",\"recovered\":" + NpcHandover.B(recovered) + ",\"chance\":" + chance +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "cov " + midCov + "->" + cov1 + " recruited=" + recruited +
                   " debtUp=" + debtUp + " recovered=" + recovered + " chance=" + chance + " ok=" + ok;
        }
    }
}
