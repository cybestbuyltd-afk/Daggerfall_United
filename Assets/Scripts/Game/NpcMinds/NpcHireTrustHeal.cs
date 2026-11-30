// NPC Minds - F-hire-trust: StaffUp HireScore tips by TiesRich trust.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHireTrustHeal
    {
        /// <summary>Same idle/gold: high-trust candidate scores above stranger.</summary>
        public static int HealHireTrust(string hereR, string hereT)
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
                NpcProfile owner = null, trusted = null, stranger = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (owner == null) { owner = x; continue; }
                    if (trusted == null) { trusted = x; continue; }
                    stranger = x;
                    break;
                }
                if (owner == null || trusted == null || stranger == null)
                    continue;
                n++;
                NpcSimStore.Life(trusted).IdleDays = 2;
                NpcSimStore.Life(stranger).IdleDays = 2;
                trusted.Gold = 10;
                stranger.Gold = 10;
                // Reason: trust 80 → +4; trust 20 → +1 — enough gap with equal idle/gold.
                NpcTiesRich.Set(owner, trusted, 30, 80, 70, 0, 20, 10, "hire trust heal high");
                NpcTiesRich.Set(owner, stranger, 0, 20, 30, 10, 0, 0, "hire trust heal low");
                int hi = NpcBusiness.HireScore(owner, trusted);
                int lo = NpcBusiness.HireScore(owner, stranger);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + owner.Name + " prefers " + trusted.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hire_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-apprentice-skill — teach days must raise Skill toward mentor.
            return okTowns + NpcApprenticeSkillHeal.HealApprenticeSkill(hereR, hereT);
        }
    }
}
