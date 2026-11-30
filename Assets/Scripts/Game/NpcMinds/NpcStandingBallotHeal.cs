// NPC Minds - F-standing-ballot: OfficeRep from finished works raises election Form score.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcStandingBallotHeal
    {
        /// <summary>F-standing-ballot: RewardBuilt +6 OfficeRep lifts voter Form by +3 (rep/2).</summary>
        public static int HealStandingBallot(string hereR, string hereT)
        {
            int n = 0, lifted = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 5)
                    continue;
                NpcProfile cand = null;
                if (ots.Council != null && ots.Council.Count > 0)
                    cand = NpcProfileStore.FindByKey(ots.Council[0]);
                if (cand == null)
                    cand = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (cand == null)
                    continue;
                NpcProfile voter = folk.Find(x => x != null && x.Key != cand.Key &&
                    NpcOpinions.EligibleVoter(x));
                if (voter == null)
                    continue;
                n++;
                if (ots.Council == null || ots.Council.Count == 0)
                {
                    ots.Council = new List<string>();
                    ots.Council.Add(cand.Key);
                }
                const int baseRep = 40;
                NpcOfficial.SetRepPublic(cand, baseRep);
                // Reason: Form always recomputes; strip stored row so Score path also sees fresh Form.
                LifeState vl = NpcSimStore.Life(voter);
                if (vl.Lessons != null)
                    vl.Lessons.RemoveAll(x => x != null && x.IndexOf("|pol|op|") >= 0 &&
                        x.IndexOf(cand.Key) >= 0);
                int before = NpcOpinions.Form(voter, cand, ots);
                NpcPolitics.RewardBuilt(ots, NpcPublicWorks.Granary);
                if (vl.Lessons != null)
                    vl.Lessons.RemoveAll(x => x != null && x.IndexOf("|pol|op|") >= 0 &&
                        x.IndexOf(cand.Key) >= 0);
                int after = NpcOpinions.Form(voter, cand, ots);
                int rep = NpcOfficial.OfficeRep(cand);
                bool ok = rep == baseRep + 6 && after == before + 3;
                if (ok)
                {
                    lifted++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + cand.Name + " form=" + before + "->" + after +
                                 " rep=" + rep;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " form=" + before + "->" + after + " rep=" + rep;
            }
            if (lifted > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "standing_ballot_test.txt"),
                    "towns=" + n + " lifted=" + lifted + " sample=" + sample +
                    " ok=" + (lifted > 0 && lifted * 2 >= n));
            }
            catch { }
            return lifted + NpcRoadBoostHeal.HealRoadBoost(hereR, hereT);
        }
    }
}
