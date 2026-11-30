// NPC Minds - F-witch-accuse: false witch charge deepens TiesRich enmity.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWitchAccuseHeal
    {
        /// <summary>After MarkFalseAccuser, accused fear/distrust of accuser rises.</summary>
        public static int HealWitchAccuse(string hereR, string hereT)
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
                NpcProfile accused = null, accuser = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (accused == null) { accused = x; continue; }
                    accuser = x;
                    break;
                }
                if (accused == null || accuser == null)
                    continue;
                n++;
                NpcTiesRich.Set(accused, accuser, 20, 40, 30, 5, 5, 0, "witch accuse heal base");
                NpcTiesRich.Set(accuser, accused, 15, 30, 25, 5, 0, 0, "witch accuse heal base back");
                int aff0, trust0, respect0, fear0, fam0, oblig0;
                NpcTiesRich.Get(accused, accuser, out aff0, out trust0, out respect0, out fear0, out fam0, out oblig0);
                SocietyDrama.MarkFalseAccuser(accused, accuser);
                int aff1, trust1, respect1, fear1, fam1, oblig1;
                NpcTiesRich.Get(accused, accuser, out aff1, out trust1, out respect1, out fear1, out fam1, out oblig1);
                bool ok = fear1 > fear0 && aff1 < aff0 && trust1 < trust0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + accused.Name + "<-" + accuser.Name +
                                 " fear=" + fear0 + "->" + fear1 + " trust=" + trust0 + "->" + trust1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " fear=" + fear0 + "->" + fear1 + " trust=" + trust0 + "->" + trust1;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "witch_accuse_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-heir-rival — will quarrel deepens TiesRich rivalry.
            return okTowns + NpcHeirRivalHeal.HealHeirRival(hereR, hereT);
        }
    }
}
