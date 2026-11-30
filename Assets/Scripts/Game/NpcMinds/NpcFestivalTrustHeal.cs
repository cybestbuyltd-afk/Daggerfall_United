// NPC Minds - F-festival-trust: festival Stance tipped by TiesRich toward honoree.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFestivalTrustHeal
    {
        /// <summary>Same voter/honoree: high respect lean &gt; low respect lean.</summary>
        public static int HealFestivalTrust(string hereR, string hereT)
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
                NpcProfile voter = null, honoree = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (voter == null) { voter = x; continue; }
                    honoree = x;
                    break;
                }
                if (voter == null || honoree == null || voter.Key == honoree.Key)
                    continue;
                n++;
                CouncilMotion m = new CouncilMotion();
                m.Kind = "festival";
                m.ByKey = honoree.Key;
                m.ByName = honoree.Name;
                m.Why = "the day the town was saved";
                m.Text = "keep the feast";
                m.Cost = 30;
                NpcTiesRich.Set(voter, honoree, 20, 70, 80, 0, 10, 5, "festival trust heal high");
                int hi = NpcCouncilLean.Festival(voter, m, ots);
                NpcTiesRich.Set(voter, honoree, 0, 20, 15, 10, 0, 0, "festival trust heal low");
                int lo = NpcCouncilLean.Festival(voter, m, ots);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + voter.Name + "->" + honoree.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "festival_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-guards-trust — guards Stance tips by TiesRich toward proposer.
            return okTowns + NpcGuardsTrustHeal.HealGuardsTrust(hereR, hereT);
        }
    }
}
