// NPC Minds - F-heir-rival: will quarrel deepens TiesRich rivalry.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHeirRivalHeal
    {
        /// <summary>After WillFeud, mutual aff/trust fall and fear rises.</summary>
        public static int HealHeirRival(string hereR, string hereT)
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
                TownState t = NpcWorldStore.Town(ots.Region, ots.Town);
                if (t == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, b, 25, 50, 40, 5, 30, 5, "heir rival heal base");
                NpcTiesRich.Set(b, a, 25, 50, 40, 5, 30, 5, "heir rival heal base back");
                int aff0, trust0, respect0, fear0, fam0, oblig0;
                NpcTiesRich.Get(a, b, out aff0, out trust0, out respect0, out fear0, out fam0, out oblig0);
                NpcFamily.WillFeud(t, a, b, "Test Parent");
                int aff1, trust1, respect1, fear1, fam1, oblig1;
                NpcTiesRich.Get(a, b, out aff1, out trust1, out respect1, out fear1, out fam1, out oblig1);
                bool ok = aff1 < aff0 && trust1 < trust0 && fear1 > fear0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "+" + b.Name +
                                 " aff=" + aff0 + "->" + aff1 + " fear=" + fear0 + "->" + fear1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " aff=" + aff0 + "->" + aff1 + " fear=" + fear0 + "->" + fear1;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "heir_rival_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-jealous-ties — jealous attack deepens TiesRich enmity.
            return okTowns + NpcJealousTiesHeal.HealJealousTies(hereR, hereT);
        }
    }
}
