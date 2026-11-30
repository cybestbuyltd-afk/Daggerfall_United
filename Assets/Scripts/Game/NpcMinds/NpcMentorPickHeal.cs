// NPC Minds - F-mentor-pick: warmer mentor–youth pair binds first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMentorPickHeal
    {
        /// <summary>BestPair prefers warm mentor lean over cold mentor lean for same youth.</summary>
        public static int HealMentorPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(43);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile youth = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected)
                        continue;
                    if (youth == null) { youth = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (youth == null || warm == null || cold == null)
                    continue;
                n++;
                youth.Occupation = "labourer";
                youth.Age = 20;
                NpcSimStore.Life(youth).Mentor = "";
                NpcSimStore.Life(youth).Xp = 5;
                warm.Occupation = "smith";
                cold.Occupation = "smith";
                NpcSimStore.Life(warm).Xp = 40;
                NpcSimStore.Life(cold).Xp = 40;
                NpcSimStore.Life(warm).Mentor = "";
                NpcSimStore.Life(cold).Mentor = "";
                // Reason: F-mentor-pick — cold listed first so Find would pick cold; BestPair must take warm.
                NpcTiesRich.Set(cold, youth, 5, 10, 5, 20, 0, 0, "mentor pick cold");
                NpcTiesRich.Set(youth, cold, 5, 10, 5, 20, 0, 0, "mentor pick cold back");
                NpcTiesRich.Set(warm, youth, 55, 70, 60, 0, 10, 5, "mentor pick warm");
                NpcTiesRich.Set(youth, warm, 55, 70, 60, 0, 10, 5, "mentor pick warm back");
                NpcProfile gotM, gotY;
                NpcMentorPick.BestPair(new List<NpcProfile> { cold, warm, youth }, rng, out gotM, out gotY);
                int hi = NpcApprentice.BindScore(warm, youth);
                int lo = NpcApprentice.BindScore(cold, youth);
                bool ok = gotM == warm && gotY == youth && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + youth.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " m=" + (gotM != null ? gotM.Name : "?") +
                             " y=" + (gotY != null ? gotY.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "mentor_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-defend-close — warmest close brawler defends, not RelationTo first.
            return okTowns + NpcDefendPickHeal.HealDefendClose(hereR, hereT);
        }
    }
}
