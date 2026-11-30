// NPC Minds - F-permit-trust: permit Stance tipped by TiesRich toward owner.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPermitTrustHeal
    {
        /// <summary>Same voter/owner: high respect lean &gt; low respect lean.</summary>
        public static int HealPermitTrust(string hereR, string hereT)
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
                NpcProfile voter = null, owner = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (voter == null) { voter = x; continue; }
                    owner = x;
                    break;
                }
                if (voter == null || owner == null || voter == owner)
                    continue;
                n++;
                NpcTiesRich.Set(voter, owner, 20, 70, 80, 0, 10, 5, "permit trust heal high");
                int hi = NpcCouncilLean.Permit(voter, owner);
                NpcTiesRich.Set(voter, owner, 0, 20, 15, 10, 0, 0, "permit trust heal low");
                int lo = NpcCouncilLean.Permit(voter, owner);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + voter.Name + "->" + owner.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "permit_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-ransom-trust — ransom Stance tips by TiesRich toward captive.
            return okTowns + NpcRansomTrustHeal.HealRansomTrust(hereR, hereT);
        }
    }
}
