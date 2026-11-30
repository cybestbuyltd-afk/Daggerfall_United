// NPC Minds - F-trade-guard: road escort prefers Skill+trust, not Skill-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTradeGuardHeal
    {
        /// <summary>Among picks trusted skilled; cold equal-skill listed first so Skill Find would lose.</summary>
        public static int HealTradeGuard(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile trader = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (trader == null) { trader = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (trader == null || cold == null || warm == null)
                    continue;
                n++;
                trader.Status = "home";
                cold.Status = "home";
                warm.Status = "home";
                cold.Occupation = "guard";
                warm.Occupation = "guard";
                cold.Skill = 50;
                warm.Skill = 50;
                NpcSimStore.Life(cold).TripKind = "";
                NpcSimStore.Life(warm).TripKind = "";
                NpcTiesRich.Set(trader, cold, 5, 10, 5, 30, 0, 0, "trade cold");
                NpcTiesRich.Set(cold, trader, 5, 10, 5, 30, 0, 0, "trade cold back");
                NpcTiesRich.Set(trader, warm, 55, 70, 60, 0, 5, 0, "trade warm");
                NpcTiesRich.Set(warm, trader, 55, 70, 60, 0, 5, 0, "trade warm back");
                var pool = new List<NpcProfile> { cold, warm, trader };
                NpcProfile got = NpcTradeGuardPick.Among(trader, pool);
                int hi = NpcTradeGuardPick.Score(trader, warm);
                int lo = NpcTradeGuardPick.Score(trader, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "trade_guard_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after trade-guard.
            return okTowns + NpcMagicMageHeal.HealMagicMage(hereR, hereT);
        }
    }
}
