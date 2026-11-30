// NPC Minds - F-plan-ties: plan harm deepens TiesRich enmity.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlanTiesHeal
    {
        /// <summary>After MarkPlanEnemy, target fear rises and aff/trust fall.</summary>
        public static int HealPlanTies(string hereR, string hereT)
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
                NpcProfile target = null, owner = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (target == null) { target = x; continue; }
                    owner = x;
                    break;
                }
                if (target == null || owner == null)
                    continue;
                n++;
                NpcTiesRich.Set(target, owner, 20, 40, 30, 5, 5, 0, "plan ties heal base");
                NpcTiesRich.Set(owner, target, 15, 30, 25, 5, 0, 0, "plan ties heal base back");
                int aff0, trust0, respect0, fear0, fam0, oblig0;
                NpcTiesRich.Get(target, owner, out aff0, out trust0, out respect0, out fear0, out fam0, out oblig0);
                NpcPlanAct.MarkPlanEnemy(target, owner);
                int aff1, trust1, respect1, fear1, fam1, oblig1;
                NpcTiesRich.Get(target, owner, out aff1, out trust1, out respect1, out fear1, out fam1, out oblig1);
                bool ok = fear1 > fear0 && aff1 < aff0 && trust1 < trust0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + target.Name + "<-" + owner.Name +
                                 " fear=" + fear0 + "->" + fear1 + " trust=" + trust0 + "->" + trust1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " fear=" + fear0 + "->" + fear1 + " trust=" + trust0 + "->" + trust1;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "plan_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-crew-ties — shared-deed friendship warms TiesRich.
            return okTowns + NpcCrewTiesHeal.HealCrewTies(hereR, hereT);
        }
    }
}
