// NPC Minds - F-family-ties-rich: FamilyLife Care keeps TiesRich dimensions.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFamilyTiesHeal
    {
        /// <summary>Home Care → respect/oblig survive; fam rises by 1.</summary>
        public static int HealFamilyTies(string hereR, string hereT)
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
                NpcProfile carer = null, sick = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || !NpcFamily.IsKin(a, b) || b.Occupation == "child")
                            continue;
                        if (!SocietySim.CanAct(b))
                            continue;
                        carer = a;
                        sick = b;
                        break;
                    }
                    if (carer != null)
                        break;
                }
                if (carer == null || sick == null)
                    continue;
                n++;
                LifeState ls = NpcSimStore.Life(sick);
                NpcAilment.Strike(sick, day, "injury", 2);
                NpcTiesRich.Set(sick, carer, 40, 70, 65, 5, 55, 40, "family ties heal baseline");
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                bool cared = NpcFamilyLife.HealCareOnce(ot, carer, sick, day);
                int aff, trust, respect, fear, fam, oblig;
                NpcTiesRich.Get(sick, carer, out aff, out trust, out respect, out fear, out fam, out oblig);
                bool richKept = respect >= 60 && oblig >= 35 && fam >= 55;
                if (cared && richKept)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + carer.Name + " care " + sick.Name +
                                 " r=" + respect + " f=" + fam + " o=" + oblig;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " cared=" + cared + " r=" + respect + " f=" + fam +
                             " o=" + oblig + " ail=" + (ls.Ailment ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "family_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-ailment-ties-rich — paid treat must keep rich dims.
            return okTowns + NpcAilmentTiesHeal.HealAilmentTies(hereR, hereT);
        }
    }
}
