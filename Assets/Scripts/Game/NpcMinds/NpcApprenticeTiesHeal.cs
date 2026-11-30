// NPC Minds - F-apprentice-ties-rich: bind Shift keeps TiesRich dimensions.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcApprenticeTiesHeal
    {
        /// <summary>Mentor bind Shift → respect/oblig survive (+respect +oblig).</summary>
        public static int HealApprenticeTies(string hereR, string hereT)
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
                NpcProfile mentor = null, youth = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || !SocietySim.CanAct(b))
                            continue;
                        mentor = a;
                        youth = b;
                        break;
                    }
                    if (mentor != null)
                        break;
                }
                if (mentor == null || youth == null)
                    continue;
                n++;
                NpcTiesRich.Set(youth, mentor, 40, 70, 65, 5, 55, 40, "apprentice ties heal baseline");
                // Reason: same Shift as TryBindOne — prove rich dims survive bind.
                NpcTiesRich.Shift(youth, mentor, 5, 6, 1, 0, 0, 1, "they took me as apprentice");
                NpcTiesRich.Shift(mentor, youth, 4, 5, 1, 0, 0, 1, "I took them as apprentice");
                int aff, trust, respect, fear, fam, oblig;
                NpcTiesRich.Get(youth, mentor, out aff, out trust, out respect, out fear, out fam, out oblig);
                bool richKept = respect >= 60 && fam >= 50 && oblig >= 40 && trust >= 70;
                if (richKept)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + mentor.Name + " mentored " + youth.Name +
                                 " r=" + respect + " f=" + fam + " o=" + oblig;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " r=" + respect + " f=" + fam + " o=" + oblig + " t=" + trust;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "apprentice_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-dispute-mediate — WillMediate uses respect for mediator.
            return okTowns + NpcDisputeMediateHeal.HealDisputeMediate(hereR, hereT);
        }
    }
}
