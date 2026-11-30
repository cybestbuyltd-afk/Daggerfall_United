// NPC Minds - F-parent-pick: warm parent-at-home wins over cold parent listed first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcParentPickHeal
    {
        /// <summary>Among prefers warm home parent; cold listed first so Find alone would not pick warm.</summary>
        public static int HealParentPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(51);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile child = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected)
                        continue;
                    if (child == null) { child = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (child == null || cold == null || warm == null)
                    continue;
                n++;
                child.Occupation = "child";
                child.Status = "home";
                cold.Occupation = "labourer";
                warm.Occupation = "labourer";
                cold.Status = "home";
                warm.Status = "home";
                if (child.Relations == null)
                    child.Relations = new List<string>();
                child.Relations.RemoveAll(r => r != null && r.StartsWith("family:"));
                // Reason: F-parent-pick — cold family listed first so old Parent would take cold.
                child.Relations.Add("family: " + cold.Name);
                child.Relations.Add("family: " + warm.Name);
                NpcTiesRich.Set(child, cold, 5, 10, 5, 30, 0, 0, "parent cold");
                NpcTiesRich.Set(cold, child, 5, 10, 5, 30, 0, 0, "parent cold back");
                NpcTiesRich.Set(child, warm, 55, 70, 60, 0, 5, 0, "parent warm");
                NpcTiesRich.Set(warm, child, 55, 70, 60, 0, 5, 0, "parent warm back");
                NpcProfile got = NpcParentPick.Among(child, new List<NpcProfile> { cold, warm, child }, rng);
                NpcProfile via = NpcHousehold.Parent(child);
                int hi = NpcTiesRich.BallotLean(child, warm);
                int lo = NpcTiesRich.BallotLean(child, cold);
                bool ok = got == warm && via == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + child.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " via=" + (via != null ? via.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "parent_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcSpendSellerHeal.HealSpendSeller(hereR, hereT);
        }
    }
}
