// NPC Minds - F-dispute-escalate: WillEscalate tipped by low mutual trust / high fear.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDisputeEscalateHeal
    {
        /// <summary>Low trust→WillEscalate; high trust→cool. Same middling fear.</summary>
        public static int HealDisputeEscalate(string hereR, string hereT)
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
                n++;
                // Reason: escalate = (100-trust)/2 *2 + fear - aff/4; low trust 15 → ~85; high 80 → ~20.
                NpcTiesRich.Set(a, b, -10, 15, 40, 40, 0, 0, "dispute escalate heal hot");
                NpcTiesRich.Set(b, a, -10, 15, 40, 40, 0, 0, "dispute escalate heal hot");
                bool hot = NpcTiesRich.WillEscalate(a, b);
                NpcTiesRich.Set(a, b, 30, 80, 60, 5, 20, 10, "dispute escalate heal cool");
                NpcTiesRich.Set(b, a, 30, 80, 60, 5, 20, 10, "dispute escalate heal cool");
                bool cool = !NpcTiesRich.WillEscalate(a, b);
                if (hot && cool)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "/" + b.Name + " hotOk coolRefuse";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hot=" + hot + " cool=" + cool;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "dispute_escalate_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-bind-trust — mentor pick uses TiesRich trust.
            return okTowns + NpcBindTrustHeal.HealBindTrust(hereR, hereT);
        }
    }
}
