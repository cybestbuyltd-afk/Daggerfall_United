// NPC Minds - F-ambition-aim: lasting aim prefers high Ambition, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAmbitionAimHeal
    {
        /// <summary>AmongAimers picks high Ambition; low listed first so Find would lose.</summary>
        public static int HealAmbitionAim(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile low = null, high = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Status == "dead" || x.Status == "exiled" ||
                        x.Protected || x.Occupation == "child")
                        continue;
                    if (low == null) { low = x; continue; }
                    high = x;
                    break;
                }
                if (low == null || high == null)
                    continue;
                n++;
                low.Status = "home";
                high.Status = "home";
                LifeState ll = NpcSimStore.Life(low);
                LifeState lh = NpcSimStore.Life(high);
                ll.Ambition = 55;
                lh.Ambition = 90;
                ll.AimDay = -1;
                lh.AimDay = -1;
                var pool = new List<NpcProfile> { low, high };
                NpcProfile got = NpcAmbition.AmongAimers(pool, day);
                bool ok = got == high && lh.Ambition > ll.Ambition;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + high.Name + " hi=" + lh.Ambition + " lo=" + ll.Ambition;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + lh.Ambition + " lo=" + ll.Ambition;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "ambition_aim_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after ambition-aim.
            return okTowns + NpcHealerSeedHeal.HealHealerSeed(hereR, hereT);
        }
    }
}
