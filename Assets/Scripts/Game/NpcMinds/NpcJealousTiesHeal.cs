// NPC Minds - F-jealous-ties: jealous attack deepens TiesRich enmity.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcJealousTiesHeal
    {
        /// <summary>After MarkJealousAttack, victim fear rises and aff/trust fall.</summary>
        public static int HealJealousTies(string hereR, string hereT)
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
                NpcProfile victim = null, attacker = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (victim == null) { victim = x; continue; }
                    attacker = x;
                    break;
                }
                if (victim == null || attacker == null)
                    continue;
                n++;
                NpcTiesRich.Set(victim, attacker, 20, 40, 30, 5, 5, 0, "jealous ties heal base");
                NpcTiesRich.Set(attacker, victim, 15, 30, 25, 5, 0, 0, "jealous ties heal base back");
                int aff0, trust0, respect0, fear0, fam0, oblig0;
                NpcTiesRich.Get(victim, attacker, out aff0, out trust0, out respect0, out fear0, out fam0, out oblig0);
                NpcFeelings.MarkJealousAttack(victim, attacker);
                int aff1, trust1, respect1, fear1, fam1, oblig1;
                NpcTiesRich.Get(victim, attacker, out aff1, out trust1, out respect1, out fear1, out fam1, out oblig1);
                bool ok = fear1 > fear0 && aff1 < aff0 && trust1 < trust0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + victim.Name + "<-" + attacker.Name +
                                 " fear=" + fear0 + "->" + fear1 + " trust=" + trust0 + "->" + trust1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " fear=" + fear0 + "->" + fear1 + " trust=" + trust0 + "->" + trust1;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "jealous_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-plan-ties — plan harm deepens TiesRich enmity.
            return okTowns + NpcPlanTiesHeal.HealPlanTies(hereR, hereT);
        }
    }
}
