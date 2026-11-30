// NPC Minds - F-bind-trust: BindScore tips by mentor→youth TiesRich trust.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBindTrustHeal
    {
        /// <summary>Same age/xp: high-trust youth scores above stranger.</summary>
        public static int HealBindTrust(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile mentor = null, trusted = null, stranger = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (mentor == null) { mentor = x; continue; }
                    if (trusted == null) { trusted = x; continue; }
                    stranger = x;
                    break;
                }
                if (mentor == null || trusted == null || stranger == null)
                    continue;
                n++;
                trusted.Age = 20;
                stranger.Age = 20;
                NpcSimStore.Life(trusted).Xp = 5;
                NpcSimStore.Life(stranger).Xp = 5;
                NpcTiesRich.Set(mentor, trusted, 30, 80, 70, 0, 20, 10, "bind trust heal high");
                NpcTiesRich.Set(mentor, stranger, 0, 20, 30, 10, 0, 0, "bind trust heal low");
                int hi = NpcApprentice.BindScore(mentor, trusted);
                int lo = NpcApprentice.BindScore(mentor, stranger);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + mentor.Name + " prefers " + trusted.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "bind_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-repay-oblig — debt repay uses WillRepay from obligation.
            return okTowns + NpcRepayObligHeal.HealRepayOblig(hereR, hereT);
        }
    }
}
