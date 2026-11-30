// NPC Minds - refused private builds ask the council again when coin and trust allow (F-refused-retry).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBuildRetry
    {
        const int HouseCost = 200, ShopCost = 300;

        /// <summary>One refused house/shop per day may re-fund and re-ask leave when the owner can pay.</summary>
        public static int Restart(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null || ts.Projects == null)
                return 0;
            // Reason: do not stack another permit vote while one is open.
            if (ts.Projects.Exists(x => x != null && x.Status == "permit"))
                return 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "refused")
                    continue;
                if (pr.Kind != "house" && pr.Kind != "shop")
                    continue;
                NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
                if (owner == null || !SocietySim.CanAct(owner))
                    continue;
                LifeState l = NpcSimStore.Life(owner);
                bool shop = pr.Kind == "shop";
                int cost = pr.Cost > 0 ? pr.Cost : (shop ? ShopCost : HouseCost);
                int own = Mathf.Clamp(owner.Gold - 20, 0, cost);
                int need = cost - own;
                bool trusted = !ts.Loans.Exists(x => x.BorrowerKey == owner.Key && x.Missed > 0) && l.Honesty >= 30;
                // Reason: same bar as Ambitions - town keeps 100 gold after the loan.
                if (need > 0 && (!trusted || ts.Purse < need + 100 || l.Caution >= 70))
                    continue;
                owner.Gold -= own;
                if (need > 0)
                {
                    ts.Purse -= need;
                    int owed = need * 110 / 100;
                    ts.Loans.Add(new Loan
                    {
                        BorrowerKey = owner.Key, BorrowerName = owner.Name,
                        For = shop ? "a shop" : "a house", Principal = need, Owed = owed,
                        PerWeek = Mathf.Max(5, owed / 10), NextDueDay = day + 7
                    });
                }
                pr.Funds = cost;
                pr.Cost = cost;
                pr.Status = "permit";
                NpcCouncil.AskPermit(ts, pr, owner);
                NpcProfileStore.AddMemory(owner, "I asked the council again for leave to build " + pr.Name +
                    " - I put " + own + " gold of my own" + (need > 0 ? " and borrowed " + need : "") + ".");
                NpcWorldStore.AddEvent(t, owner.Name + " asked again for leave to build " + pr.Name + ".");
                NpcSimStore.MarkDirty();
                return 1;
            }
            return 0;
        }

        /// <summary>Acceptance: seed a refused house, restart when purse and gold allow, expect status=permit.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            NpcProfile who = null;
            foreach (NpcProfile p in folk)
                if (p != null && SocietySim.CanAct(p) && (who == null || p.Gold > who.Gold))
                    who = p;
            if (who == null || ts == null)
                return "who=False ok=False";
            int purse0 = ts.Purse, gold0 = who.Gold;
            who.Gold = Mathf.Max(who.Gold, 80);
            ts.Purse = Mathf.Max(ts.Purse, 400);
            var pr = new Project
            {
                Id = NpcSimStore.NextId(), Kind = "house", OwnerKey = who.Key, OwnerName = who.Name,
                Name = who.Name.Split(' ')[0] + "'s retry house", Funds = 0, Cost = HouseCost,
                StartDay = day - 20, Status = "refused", Progress = 0, LastWorkDay = -1
            };
            ts.Projects.Add(pr);
            int n = Restart(t, ts, day);
            bool ok = n == 1 && pr.Status == "permit" && pr.Funds == HouseCost;
            string line = "restarted=" + (n == 1) + " status=" + pr.Status + " funds=" + pr.Funds +
                          " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                File.WriteAllText(Path.Combine(dir, "refused_retry_test.txt"), line);
            }
            catch { }
            // Reason: sandbox restores disk; still scrub the seeded ask so live heal sees a clean list if restore fails.
            ts.Projects.Remove(pr);
            who.Gold = gold0;
            ts.Purse = purse0;
            return line;
        }
    }
}
