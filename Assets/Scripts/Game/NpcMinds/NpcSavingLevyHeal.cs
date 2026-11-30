// NPC Minds - F-saving-levy: council saving levy pays from generous warm-to-council first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSavingLevyHeal
    {
        /// <summary>SavingLevy takes from warm first; cold richer listed first so foreach would lose.</summary>
        public static int HealSavingLevy(string hereR, string hereT)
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
                NpcProfile face = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (face == null) { face = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (face == null || cold == null || warm == null)
                    continue;
                n++;
                if (ots.Council == null)
                    ots.Council = new List<string>();
                ots.Council.Clear();
                ots.Council.Add(face.Key);
                face.Gold = 2;
                cold.Gold = 200;
                warm.Gold = 50;
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Generosity = 20;
                lw.Generosity = 80;
                NpcTiesRich.Set(cold, face, 5, 10, 5, 30, 0, 0, "save levy cold");
                NpcTiesRich.Set(face, cold, 5, 10, 5, 30, 0, 0, "save levy cold back");
                NpcTiesRich.Set(warm, face, 55, 70, 60, 0, 5, 0, "save levy warm");
                NpcTiesRich.Set(face, warm, 55, 70, 60, 0, 5, 0, "save levy warm back");
                var pool = new List<NpcProfile> { cold, warm, face };
                int wg0 = warm.Gold, cg0 = cold.Gold;
                int got = NpcEconomyMarket.SavingLevy(ots, pool, 8);
                int hi = NpcTiesRich.BallotLean(warm, face);
                int lo = NpcTiesRich.BallotLean(cold, face);
                // Reason: want=8 fits one warm take (gold/5); cold listed first must stay full.
                bool ok = got == 8 && warm.Gold == wg0 - 8 && cold.Gold == cg0 && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " paid=8 gen=" + lw.Generosity +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + got + " w=" + warm.Gold + " c=" + cold.Gold +
                             " genW=" + lw.Generosity + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "saving_levy_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after saving-levy.
            return okTowns + NpcAlmsHungerHeal.HealAlmsHunger(hereR, hereT);
        }
    }
}
