// NPC Minds - F-marry-ties: sweetheart Wed odds tipped by TiesRich.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMarryTiesHeal
    {
        /// <summary>Same pair: high TiesRich MarryChance &gt; low TiesRich.</summary>
        public static int HealMarryTies(string hereR, string hereT)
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
                NpcProfile a = null, b = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    b = x;
                    break;
                }
                if (a == null || b == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, b, 30, 70, 80, 0, 25, 10, "marry ties heal high");
                NpcTiesRich.Set(b, a, 30, 70, 80, 0, 25, 10, "marry ties heal high back");
                double hi = SocietySim.MarryChance(a, b);
                NpcTiesRich.Set(a, b, 0, 15, 10, 20, 0, 0, "marry ties heal low");
                NpcTiesRich.Set(b, a, 0, 15, 10, 20, 0, 0, "marry ties heal low back");
                double lo = SocietySim.MarryChance(a, b);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "+" + b.Name +
                                 " hi=" + hi.ToString("0.###") + " lo=" + lo.ToString("0.###");
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi.ToString("0.###") + " lo=" + lo.ToString("0.###");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "marry_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-brawl-ties — street fight deepens fear / cools trust.
            return okTowns + NpcBrawlTiesHeal.HealBrawlTies(hereR, hereT);
        }
    }
}
