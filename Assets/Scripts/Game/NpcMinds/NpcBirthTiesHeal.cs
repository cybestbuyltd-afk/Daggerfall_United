// NPC Minds - F-birth-ties: birth deepens family TiesRich.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBirthTiesHeal
    {
        /// <summary>After MarkBirthTies, parent fam toward child rises.</summary>
        public static int HealBirthTies(string hereR, string hereT)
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
                NpcProfile mother = null, father = null, child = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x))
                        continue;
                    if (mother == null && x.Occupation != "child") { mother = x; continue; }
                    if (father == null && x.Occupation != "child" && x != mother) { father = x; continue; }
                    if (child == null && x != mother && x != father) { child = x; break; }
                }
                if (mother == null || father == null || child == null)
                    continue;
                n++;
                NpcTiesRich.Set(mother, child, 20, 30, 20, 0, 10, 5, "birth ties heal base");
                NpcTiesRich.Set(father, child, 20, 30, 20, 0, 10, 5, "birth ties heal base dad");
                NpcTiesRich.Set(child, mother, 15, 25, 15, 0, 10, 2, "birth ties heal base child");
                NpcTiesRich.Set(mother, father, 25, 35, 25, 0, 20, 10, "birth ties heal couple");
                NpcTiesRich.Set(father, mother, 25, 35, 25, 0, 20, 10, "birth ties heal couple back");
                int aff0, trust0, respect0, fear0, fam0, oblig0;
                NpcTiesRich.Get(mother, child, out aff0, out trust0, out respect0, out fear0, out fam0, out oblig0);
                NpcFamily.MarkBirthTies(mother, father, child);
                int aff1, trust1, respect1, fear1, fam1, oblig1;
                NpcTiesRich.Get(mother, child, out aff1, out trust1, out respect1, out fear1, out fam1, out oblig1);
                bool ok = fam1 > fam0 && aff1 > aff0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + mother.Name + "->" + child.Name +
                                 " fam=" + fam0 + "->" + fam1 + " aff=" + aff0 + "->" + aff1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " fam=" + fam0 + "->" + fam1 + " aff=" + aff0 + "->" + aff1;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "birth_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-claim-ties — claimed kin warms family TiesRich.
            return okTowns + NpcClaimTiesHeal.HealClaimTies(hereR, hereT);
        }
    }
}
