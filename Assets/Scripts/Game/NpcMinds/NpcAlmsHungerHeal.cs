// NPC Minds - F-alms-hunger: market dole prefers highest Hunger, not folk list order.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAlmsHungerHeal
    {
        /// <summary>AmongAlms picks hungrier; milder hunger listed first so foreach would lose.</summary>
        public static int HealAlmsHunger(string hereR, string hereT)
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
                NpcProfile mild = null, starve = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (mild == null) { mild = x; continue; }
                    starve = x;
                    break;
                }
                if (mild == null || starve == null)
                    continue;
                n++;
                ots.FoodPrice = 5;
                mild.Gold = 0;
                starve.Gold = 0;
                LifeState lm = NpcSimStore.Life(mild);
                LifeState ls = NpcSimStore.Life(starve);
                lm.Food = 0;
                ls.Food = 0;
                lm.Hunger = 75;
                ls.Hunger = 95;
                var pool = new List<NpcProfile> { mild, starve };
                NpcProfile got = NpcEconomyMarket.AmongAlms(pool, ots, null);
                bool ok = got == starve && ls.Hunger > lm.Hunger;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + starve.Name + " hung=" + ls.Hunger +
                                 " mild=" + lm.Hunger;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hungS=" + ls.Hunger + " hungM=" + lm.Hunger;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "alms_hunger_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after alms-hunger.
            return okTowns + NpcLodgerPickHeal.HealLodgerPick(hereR, hereT);
        }
    }
}
