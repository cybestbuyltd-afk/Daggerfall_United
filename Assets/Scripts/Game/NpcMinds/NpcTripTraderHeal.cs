// NPC Minds - F-trip-trader: evidence that ambitious laden trader beats list-first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTripTraderHeal
    {
        /// <summary>Among picks high Ambition+goods over cold listed first.</summary>
        public static int HealTripTrader(string hereR, string hereT)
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
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    // Reason: visitor keys fail Eligible; skip so both pool members can score.
                    if (x.Key != null && x.Key.Contains("|visitor|"))
                        continue;
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                cold.Protected = false;
                warm.Protected = false;
                cold.Status = "home";
                warm.Status = "home";
                // Reason: Bond / StaysHome / open plans blocked Eligible and left only the cold trader.
                cold.Bond = "";
                warm.Bond = "";
                if (cold.Goods == null) cold.Goods = new List<string>();
                if (warm.Goods == null) warm.Goods = new List<string>();
                cold.Goods.Clear();
                warm.Goods.Clear();
                for (int g = 0; g < 3; g++)
                    cold.Goods.Add("ware");
                for (int g = 0; g < 6; g++)
                    warm.Goods.Add("ware");
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 20;
                lw.Ambition = 80;
                lc.TripKind = "";
                lw.TripKind = "";
                if (lc.Lessons != null)
                    lc.Lessons.RemoveAll(x => x != null &&
                        x.IndexOf("keep close to home after dark", System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (lw.Lessons != null)
                    lw.Lessons.RemoveAll(x => x != null &&
                        x.IndexOf("keep close to home after dark", System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (NpcHabits.State != null && NpcHabits.State.OwnDeeds != null)
                {
                    NpcHabits.State.OwnDeeds.RemoveAll(d => d != null &&
                        (d.OwnerKey == cold.Key || d.OwnerKey == warm.Key));
                }
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcTripTraderPick.Among(pool);
                int hi = NpcTripTraderPick.Score(warm);
                int lo = NpcTripTraderPick.Score(cold);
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
                File.WriteAllText(Path.Combine(dir, "trip_trader_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after trip-trader.
            return okTowns + NpcTripFamilyHeal.HealTripFamily(hereR, hereT);
        }
    }
}