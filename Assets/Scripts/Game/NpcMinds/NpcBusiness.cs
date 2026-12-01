// NPC Minds - shop businesses (T4.05/T4.06): till, hours, hire contracts; daily takings and wages from the till.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBusiness
    {
        const int MaxWorkers = 2, HireReserveDays = 3;

        /// <summary>Finish opening a stall: seed the till and default hours.</summary>
        public static void Opened(NpcProfile p)
        {
            if (p == null || !p.HasShop)
                return;
            if (p.ShopAccount <= 0)
                p.ShopAccount = 40;
            if (p.ShopOpenHour <= 0)
                p.ShopOpenHour = 8;
            if (p.ShopCloseHour <= p.ShopOpenHour)
                p.ShopCloseHour = 18;
            if (p.ShopWorkers == null)
                p.ShopWorkers = new List<string>();
            NpcHandover.Dbg("H200", "shop opened", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"shop\":" + NpcHandover.Q(p.ShopName) +
                ",\"account\":" + p.ShopAccount + ",\"hours\":" + p.ShopOpenHour + "-" + p.ShopCloseHour + "}");
        }

        /// <summary>True when this shop is open at the given hour.</summary>
        public static bool IsOpen(NpcProfile p, int hour)
        {
            return p != null && p.HasShop && hour >= p.ShopOpenHour && hour < p.ShopCloseHour;
        }

        /// <summary>True when wages come from an employer till, not the anonymous town purse.</summary>
        public static bool Employed(NpcProfile p)
        {
            return p != null && !string.IsNullOrEmpty(p.EmployerKey);
        }

        /// <summary>Hire under a daily-wage contract if the till can cover a few days of pay.</summary>
        public static bool TryHire(NpcProfile owner, NpcProfile worker, int wageDay)
        {
            if (owner == null || worker == null || !owner.HasShop || wageDay <= 0)
                return false;
            if (owner.ShopWorkers == null)
                owner.ShopWorkers = new List<string>();
            if (owner.ShopWorkers.Count >= MaxWorkers || owner.ShopWorkers.Contains(worker.Key))
                return false;
            if (worker.HasShop || Employed(worker) || !SocietySim.CanAct(worker))
                return false;
            if (owner.ShopAccount < wageDay * HireReserveDays)
                return false;
            owner.ShopWorkers.Add(worker.Key);
            worker.EmployerKey = owner.Key;
            worker.WageDay = wageDay;
            NpcProfileStore.AddMemory(worker, "I took work at " + owner.ShopName + " for " + wageDay + " gold a day.");
            NpcProfileStore.AddMemory(owner, "I hired " + worker.Name + " at " + wageDay + " gold a day.");
            // Reason: T5.01 - worker trusts the boss more than the boss trusts the new hire.
            NpcTiesRich.Shift(worker, owner, 6, 8, 1, 0, 0, 1, "hired me");
            NpcTiesRich.Shift(owner, worker, 3, 4, 1, 0, 0, 1, "I hired them");
            NpcHandover.Dbg("H201", "shop hire", "{\"shop\":" + NpcHandover.Q(owner.ShopName) + ",\"worker\":" + NpcHandover.Q(worker.Name) +
                ",\"wage\":" + wageDay + ",\"account\":" + owner.ShopAccount + "}");
            return true;
        }

        /// <summary>Quiet day of trade: customers pay the till, staff are hired and paid from it, owner draws a living.</summary>
        public static void Day(NpcProfile p, TownSim ts, System.Random rng)
        {
            if (p == null || !p.HasShop || ts == null)
                return;
            // Reason: older shops predate ShopAccount - give them a small till once without re-logging open.
            if (p.ShopAccount == 0)
                p.ShopAccount = 40;
            if (p.ShopAccount < 0)
                p.ShopAccount = 0;
            if (p.ShopWorkers == null)
                p.ShopWorkers = new List<string>();
            // Reason: customers pay the till through the town purse - closed transfer, not a boundary.
            // Reason: L10 - how well the owner sells moves the day's takings a little (NpcSkillStall).
            int sales = NpcSkillStall.Takings(p, 4 + (rng != null ? rng.Next(8) : 4), ts.Purse);
            NpcSkillStall.Day(p, ts.Purse >= sales);
            if (ts.Purse >= sales)
            {
                ts.Purse -= sales;
                p.ShopAccount += sales;
                NpcLedger.Record("transfer", "completed", "", "town purse", p.Region, p.Town,
                                 "shop takings", "paid " + sales + " gold to " + p.ShopName, 0);
            }
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            StaffUp(p, folk, rng);
            int wages = PayStaff(p, folk);
            // Reason: the owner draws a living from the till once a day when it can spare it.
            int draw = Mathf.Min(6, p.ShopAccount / 4);
            if (draw > 0)
            {
                p.ShopAccount -= draw;
                p.Gold += draw;
                int did = NpcLedger.Record("transfer", "completed", p.Key, p.ShopName, p.Region, p.Town,
                                          "shop draw", "paid " + draw + " gold to " + p.Name, 0);
                NpcLedger.SetTarget(did, p);
            }
            NpcHandover.Dbg("H200", "shop day", "{\"shop\":" + NpcHandover.Q(p.ShopName) + ",\"sales\":" + sales +
                ",\"account\":" + p.ShopAccount + ",\"workers\":" + p.ShopWorkers.Count +
                ",\"wages\":" + wages + ",\"open\":" + p.ShopOpenHour + "-" + p.ShopCloseHour + "}");
        }

        /// <summary>Pay each hired worker from the till (T4.06 - employer, not purse customers).</summary>
        public static int PayStaff(NpcProfile owner, List<NpcProfile> folk)
        {
            if (owner == null || owner.ShopWorkers == null || owner.ShopWorkers.Count == 0)
                return 0;
            int paidAll = 0;
            var gone = new List<string>();
            foreach (string key in owner.ShopWorkers)
            {
                NpcProfile w = folk != null ? folk.Find(x => x.Key == key) : NpcProfileStore.FindByKey(key);
                if (w == null || w.Status == "dead" || w.Status == "exiled")
                {
                    gone.Add(key);
                    continue;
                }
                if (w.EmployerKey != owner.Key)
                    w.EmployerKey = owner.Key;
                int wage = w.WageDay > 0 ? w.WageDay : NpcEconomy.DayWage(w.Occupation);
                if (wage <= 0)
                    wage = 5;
                w.WageDay = wage;
                int pay = Mathf.Min(wage, owner.ShopAccount);
                if (pay <= 0)
                {
                    NpcProfileStore.AddMemory(w, "My pay from " + owner.ShopName + " was short today - the till was thin.");
                    continue;
                }
                owner.ShopAccount -= pay;
                w.Gold += pay;
                paidAll += pay;
                int wid = NpcLedger.Record("transfer", "completed", owner.Key, owner.ShopName, owner.Region, owner.Town,
                                          "shop wage", "paid " + pay + " gold to " + w.Name, 0);
                NpcLedger.SetTarget(wid, w);
                NpcHandover.Dbg("H201", "shop wage", "{\"shop\":" + NpcHandover.Q(owner.ShopName) + ",\"worker\":" + NpcHandover.Q(w.Name) +
                    ",\"paid\":" + pay + ",\"account\":" + owner.ShopAccount + "}");
            }
            foreach (string key in gone)
            {
                owner.ShopWorkers.Remove(key);
                NpcProfile left = NpcProfileStore.FindByKey(key);
                if (left != null && left.EmployerKey == owner.Key)
                {
                    left.EmployerKey = "";
                    left.WageDay = 0;
                }
            }
            return paidAll;
        }

        /// <summary>How strongly an owner prefers this candidate (idle, trade fit, TiesRich).</summary>
        public static int HireScore(NpcProfile owner, NpcProfile worker)
        {
            if (owner == null || worker == null)
                return 0;
            LifeState l = NpcSimStore.Life(worker);
            int score = 1 + (l.IdleDays > 0 ? 3 : 0) + (worker.Gold < 20 ? 2 : 0);
            string job = worker.Occupation ?? "";
            if (job == owner.Occupation || job == "labourer" || job == "merchant")
                score += 2;
            // Reason: F-hire-trust — CONNECT §27 supplier/worker reputation via TiesRich.
            int aff, trust, respect, fear, fam, oblig;
            NpcTiesRich.Get(owner, worker, out aff, out trust, out respect, out fear, out fam, out oblig);
            score += trust / 20 + respect / 25 - fear / 15 + aff / 40;
            return score;
        }

        /// <summary>Hire one idle local when the till can afford a short wage reserve.</summary>
        static void StaffUp(NpcProfile owner, List<NpcProfile> folk, System.Random rng)
        {
            if (owner.ShopWorkers.Count >= MaxWorkers || folk == null || folk.Count == 0)
                return;
            int wage = NpcEconomy.DayWage(owner.Occupation);
            if (wage < 5)
                wage = 5;
            if (owner.ShopAccount < wage * HireReserveDays)
                return;
            // Reason: F-staff-hand — hire best HireScore hand, not random skip of warmer candidates.
            NpcProfile pick = NpcShopHirePick.AmongHands(owner, folk);
            if (pick != null)
                TryHire(owner, pick, wage);
        }
    }
}
