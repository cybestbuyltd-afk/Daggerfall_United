// NPC Minds - F-observance-host: custom observance prefers generous high-standing host, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcObservanceHostHeal
    {
        /// <summary>AmongHosts picks warm generous; cold low standing listed first so Find would lose.</summary>
        public static int HealObservanceHost(string hereR, string hereT)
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
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Generosity = 20;
                lw.Generosity = 80;
                NpcOfficial.SetRepPublic(cold, 10);
                NpcOfficial.SetRepPublic(warm, 70);
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcCustoms.AmongHosts(pool);
                int hi = lw.Generosity * 2 + NpcOfficial.OfficeRep(warm);
                int lo = lc.Generosity * 2 + NpcOfficial.OfficeRep(cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " gen=" + lw.Generosity +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " genW=" + lw.Generosity + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "observance_host_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after observance-host.
            return okTowns + NpcObservanceGuestHeal.HealObservanceGuest(hereR, hereT);
        }
    }
}
