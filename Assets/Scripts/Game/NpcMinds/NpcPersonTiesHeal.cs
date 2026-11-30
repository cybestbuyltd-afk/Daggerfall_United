// NPC Minds - F-person-ties: three fishers, same neighbour, divergent WouldCare / RefuseLoan.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersonTiesHeal
    {
        /// <summary>F-person-ties: plant rich ties; assert care vs refuse diverge.</summary>
        public static int HealPersonTies(string hereR, string hereT)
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
                if (folk == null || folk.Count < 6)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 4; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && c.Status != "dead" && c.Occupation != "child")
                        adults.Add(c);
                }
                if (adults.Count < 4)
                    continue;
                n++;
                NpcProfile neighbour = adults[0];
                NpcProfile a = adults[1], b = adults[2], c2 = adults[3];
                a.Occupation = b.Occupation = c2.Occupation = "fisherman";
                // Reason: same neighbour — high obligation cares; high fear refuses; middling seeks balance.
                NpcTiesRich.Set(a, neighbour, 40, 60, 70, 5, 50, 80, "heal loyal neighbour");
                NpcTiesRich.Set(b, neighbour, 10, 30, 20, 80, 10, 5, "heal fearful of neighbour");
                NpcTiesRich.Set(c2, neighbour, 20, 50, 50, 20, 40, 35, "heal mild neighbour");
                bool careA = NpcTiesRich.WouldCare(a, neighbour);
                bool careB = NpcTiesRich.WouldCare(b, neighbour);
                bool refuseB = NpcTiesRich.RefuseLoan(b, neighbour);
                bool refuseA = NpcTiesRich.RefuseLoan(a, neighbour);
                bool careC = NpcTiesRich.WouldCare(c2, neighbour);
                bool ok = careA && !careB && refuseB && !refuseA;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " care=" + careA + "/" + careB + "/" + careC +
                                 " refuse=" + refuseA + "/" + refuseB;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " careA=" + careA + " careB=" + careB +
                             " refuseA=" + refuseA + " refuseB=" + refuseB;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "person_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcPersonCycleHeal.HealPersonCycle(hereR, hereT);
        }
    }
}
