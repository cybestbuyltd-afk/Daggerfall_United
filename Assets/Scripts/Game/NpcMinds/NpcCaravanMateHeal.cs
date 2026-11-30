// NPC Minds - F-caravan-mate: evidence that ambitious laden mate beats list-first seat.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCaravanMateHeal
    {
        /// <summary>Rank puts warm ahead of cold when both trusted; foreach would seat cold first.</summary>
        public static int HealCaravanMate(string hereR, string hereT)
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
                NpcProfile lead = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (x.Key != null && x.Key.Contains("|visitor|"))
                        continue;
                    if (lead == null) { lead = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (lead == null || cold == null || warm == null)
                    continue;
                n++;
                string town = "Ashford";
                lead.Status = cold.Status = warm.Status = "home";
                lead.Protected = cold.Protected = warm.Protected = false;
                lead.Bond = cold.Bond = warm.Bond = "";
                lead.Occupation = cold.Occupation = warm.Occupation = "merchant";
                if (lead.Goods == null) lead.Goods = new List<string>();
                if (cold.Goods == null) cold.Goods = new List<string>();
                if (warm.Goods == null) warm.Goods = new List<string>();
                lead.Goods.Clear();
                cold.Goods.Clear();
                warm.Goods.Clear();
                for (int g = 0; g < 3; g++)
                {
                    lead.Goods.Add("ware");
                    cold.Goods.Add("ware");
                }
                for (int g = 0; g < 6; g++)
                    warm.Goods.Add("ware");
                LifeState ll = NpcSimStore.Life(lead);
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                ll.TripKind = lc.TripKind = lw.TripKind = "";
                ll.AvoidTown = lc.AvoidTown = lw.AvoidTown = "";
                lc.Ambition = 20;
                lw.Ambition = 80;
                lc.Caution = 60;
                lw.Caution = 60;
                // Reason: Trust needs a lived good row so both clear the 0.4 / >0.5 gates.
                NpcKnowHow.Lived(lc, "trade", town, true);
                NpcKnowHow.Lived(lw, "trade", town, true);
                if (NpcHabits.State != null && NpcHabits.State.OwnDeeds != null)
                {
                    NpcHabits.State.OwnDeeds.RemoveAll(d => d != null &&
                        (d.OwnerKey == lead.Key || d.OwnerKey == cold.Key || d.OwnerKey == warm.Key));
                }
                System.Func<NpcProfile, bool> trader = p =>
                {
                    string j = p != null ? (p.Occupation ?? "") : "";
                    return j == "merchant" || j == "herbalist" || j == "weaver" || j == "smith" ||
                           j == "farmer" || j == "fisher";
                };
                var pool = new List<NpcProfile> { lead, cold, warm };
                List<NpcProfile> ranked = NpcCaravanMatePick.Rank(lead, town, pool, trader);
                int hi = NpcCaravanMatePick.Score(warm);
                int lo = NpcCaravanMatePick.Score(cold);
                bool ok = ranked.Count >= 1 && ranked[0] == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " first=" + (ranked.Count > 0 ? ranked[0].Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "caravan_mate_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after caravan-mate.
            return okTowns + NpcFireHelperHeal.HealFireHelper(hereR, hereT);
        }
    }
}
