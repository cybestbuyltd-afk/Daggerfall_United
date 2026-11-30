// NPC Minds - F-knowhow-craft: Graduate Lived("craft", trade) raises Trust above default.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcKnowHowCraftHeal
    {
        /// <summary>Graduate → KnowHow Trust(craft,trade) &gt; 0.5.</summary>
        public static int HealKnowHowCraft(string hereR, string hereT)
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
                string trade = string.IsNullOrEmpty(mentor.Occupation) ? "smith" : mentor.Occupation;
                LifeState yl = NpcSimStore.Life(youth);
                if (yl.Know != null)
                    yl.Know.RemoveAll(x => x != null && x.StartsWith("craft|" + trade + "|"));
                yl.Mentor = mentor.Key + "|11|" + trade;
                string yStat = youth.Status, mStat = mentor.Status;
                youth.Status = "home";
                mentor.Status = "home";
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                NpcApprentice.TickTeachOnce(ot, youth, folk, day);
                youth.Status = yStat;
                mentor.Status = mStat;
                float trust = NpcKnowHow.Trust(yl, "craft", trade);
                bool ok = trust > 0.55f;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + youth.Name + " craft|" + trade +
                                 " trust=" + trust.ToString("0.00");
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " trust=" + trust.ToString("0.00");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "knowhow_craft_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-gift-aff — Bonds gifts need WillGift from affinity.
            return okTowns + NpcGiftAffHeal.HealGiftAff(hereR, hereT);
        }
    }
}
