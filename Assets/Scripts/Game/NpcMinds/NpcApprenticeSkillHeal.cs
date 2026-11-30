// NPC Minds - F-apprentice-skill: teach Tick raises youth Skill toward mentor.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcApprenticeSkillHeal
    {
        /// <summary>Force one teach day; Skill must rise when below mentor.</summary>
        public static int HealApprenticeSkill(string hereR, string hereT)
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
                NpcProfile mentor = null, youth = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || !SocietySim.CanAct(b) || b.Occupation == "child")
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
                LifeState yl = NpcSimStore.Life(youth);
                string trade = string.IsNullOrEmpty(mentor.Occupation) ? "smith" : mentor.Occupation;
                yl.Mentor = mentor.Key + "|3|" + trade;
                mentor.Skill = 50;
                youth.Skill = 20;
                string yStat = youth.Status, mStat = mentor.Status;
                youth.Status = "home";
                mentor.Status = "home";
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int before = youth.Skill;
                NpcApprentice.TickTeachOnce(ot, youth, folk, day);
                youth.Status = yStat;
                mentor.Status = mStat;
                bool up = youth.Skill > before;
                if (up)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + youth.Name + " " + before + "->" + youth.Skill +
                                 " under " + mentor.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " skill=" + youth.Skill + " before=" + before;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "apprentice_skill_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-dispute-escalate — failed mediate quarrel tipped by distrust.
            return okTowns + NpcDisputeEscalateHeal.HealDisputeEscalate(hereR, hereT);
        }
    }
}
