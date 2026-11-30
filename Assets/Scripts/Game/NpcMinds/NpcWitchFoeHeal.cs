// NPC Minds - F-witch-foe: labeled cold foe beats warm foe and odd marks.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWitchFoeHeal
    {
        /// <summary>Accused prefers cold rival over warm enemy and odd herbalist.</summary>
        public static int HealWitchFoe(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(33);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 4)
                    continue;
                NpcProfile acc = null, cold = null, warm = null, odd = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child" || x.Protected)
                        continue;
                    if (acc == null) { acc = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    odd = x;
                    break;
                }
                if (acc == null || cold == null || warm == null || odd == null)
                    continue;
                n++;
                if (acc.Relations != null) acc.Relations.Clear();
                NpcProfileStore.SetRelation(acc, "enemy", warm.Name);
                NpcProfileStore.SetRelation(acc, "rival", cold.Name);
                odd.Occupation = "herbalist";
                odd.Status = "home";
                cold.Status = "home";
                warm.Status = "home";
                NpcTiesRich.Set(acc, warm, 40, 45, 40, 5, 5, 0, "witch foe warm");
                NpcTiesRich.Set(acc, cold, 0, 5, 0, 45, 0, 0, "witch foe cold");
                NpcTiesRich.Set(acc, odd, 10, 15, 10, 20, 0, 0, "witch foe odd");
                NpcProfile got = NpcWitchFoe.Accused(acc, new List<NpcProfile> { acc, cold, warm, odd }, rng);
                int lo = NpcTiesRich.BallotLean(acc, cold);
                int hi = NpcTiesRich.BallotLean(acc, warm);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + acc.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "witch_foe_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-goal-foe — revenge dream aims at coldest foe.
            return okTowns + NpcGoalFoeHeal.HealGoalFoe(hereR, hereT);
        }
    }
}
