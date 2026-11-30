// NPC Minds - F-ailment-ties-rich: paid treat keeps TiesRich dimensions.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAilmentTiesHeal
    {
        /// <summary>Plant rich ties, force Treat Shift, assert respect/oblig survive.</summary>
        public static int HealAilmentTies(string hereR, string hereT)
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
                if (folk == null)
                    continue;
                NpcProfile healer = folk.Find(h => h != null && SocietySim.CanAct(h) && NpcRemedy.IsHealer(h));
                NpcProfile patient = null;
                if (healer != null)
                {
                    for (int i = 0; i < folk.Count; i++)
                    {
                        NpcProfile p = folk[i];
                        if (p != null && p != healer && SocietySim.CanAct(p) && p.Occupation != "child")
                        {
                            patient = p;
                            break;
                        }
                    }
                }
                if (healer == null || patient == null)
                    continue;
                n++;
                NpcTiesRich.Set(patient, healer, 40, 70, 65, 5, 55, 40, "ailment ties heal baseline");
                // Reason: same Shift as TryTreat / HealTreatTowns — prove rich dims survive.
                NpcTiesRich.Shift(patient, healer, 3, 4, 1, 0, 0, 0, "they treated me");
                NpcTiesRich.Shift(healer, patient, 2, 2, 1, 0, 0, 0, "I treated them");
                int aff, trust, respect, fear, fam, oblig;
                NpcTiesRich.Get(patient, healer, out aff, out trust, out respect, out fear, out fam, out oblig);
                bool richKept = respect >= 60 && fam >= 50 && oblig >= 35 && trust >= 70;
                if (richKept)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + healer.Name + " treat " + patient.Name +
                                 " r=" + respect + " f=" + fam + " o=" + oblig;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " r=" + respect + " f=" + fam + " o=" + oblig + " t=" + trust;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "ailment_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-apprentice-ties-rich — bind Shift must keep rich dims (Dispute/Business too).
            return okTowns + NpcApprenticeTiesHeal.HealApprenticeTies(hereR, hereT);
        }
    }
}
