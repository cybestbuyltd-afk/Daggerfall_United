// NPC Minds - F-contagion-victim: spread prefers reckless kin, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContagionVictimHeal
    {
        /// <summary>Among picks reckless kin; cautious stranger listed first so Find would lose.</summary>
        public static int HealContagionVictim(string hereR, string hereT)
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
                NpcProfile src = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (src == null) { src = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (src == null || cold == null || warm == null)
                    continue;
                n++;
                src.Status = "home";
                cold.Status = "home";
                warm.Status = "home";
                NpcSimStore.Life(src).Ailment = "|illness|2|" + (NpcWorldStore.Today() + 5) + "|0|0";
                NpcSimStore.Life(cold).Ailment = "";
                NpcSimStore.Life(warm).Ailment = "";
                NpcSimStore.Life(cold).Caution = 90;
                NpcSimStore.Life(warm).Caution = 10;
                cold.Spouse = "";
                warm.Spouse = src.Name;
                src.Spouse = warm.Name;
                LifeState ls = NpcSimStore.Life(src);
                ls.Activity = "tavern";
                ls.Place = "the tavern";
                NpcSimStore.Life(cold).Activity = "home";
                NpcSimStore.Life(cold).Place = "home";
                NpcSimStore.Life(warm).Activity = "home";
                NpcSimStore.Life(warm).Place = "home";
                var pool = new List<NpcProfile> { cold, warm, src };
                NpcProfile got = NpcContagionPick.Among(src, pool);
                int hi = NpcContagionPick.Score(src, warm);
                int lo = NpcContagionPick.Score(src, cold);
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
                File.WriteAllText(Path.Combine(dir, "contagion_victim_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after contagion-victim.
            return okTowns + NpcCraftReaderHeal.HealCraftReader(hereR, hereT);
        }
    }
}
