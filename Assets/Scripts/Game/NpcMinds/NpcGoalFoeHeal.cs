// NPC Minds - F-goal-foe: colder labeled foe is the revenge target.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGoalFoeHeal
    {
        /// <summary>Target prefers cold rival over warm enemy (first RelationTo).</summary>
        public static int HealGoalFoe(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(35);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile p = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child" || x.Protected)
                        continue;
                    if (p == null) { p = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (p == null || cold == null || warm == null)
                    continue;
                n++;
                if (p.Relations != null) p.Relations.Clear();
                NpcProfileStore.SetRelation(p, "enemy", warm.Name);
                NpcProfileStore.SetRelation(p, "rival", cold.Name);
                cold.Status = "home";
                warm.Status = "home";
                NpcTiesRich.Set(p, warm, 40, 45, 40, 5, 5, 0, "goal foe warm");
                NpcTiesRich.Set(p, cold, 0, 5, 0, 45, 0, 0, "goal foe cold");
                NpcProfile got = NpcGoalFoe.Target(p, new List<NpcProfile> { p, cold, warm }, rng);
                int lo = NpcTiesRich.BallotLean(p, cold);
                int hi = NpcTiesRich.BallotLean(p, warm);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "goal_foe_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-close-scan — second friend row still Close.
            return okTowns + NpcCloseHeal.HealClose(hereR, hereT);
        }
    }
}
