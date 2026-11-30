// NPC Minds - F-game-gather: town game host prefers Courage+Ambition, not first CanAct.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGameGatherHeal
    {
        /// <summary>AmongGameHosts picks bold; timid listed first so first CanAct would lose.</summary>
        public static int HealGameGather(string hereR, string hereT)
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
                NpcProfile timid = null, bold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (timid == null) { timid = x; continue; }
                    bold = x;
                    break;
                }
                if (timid == null || bold == null)
                    continue;
                n++;
                LifeState lt = NpcSimStore.Life(timid);
                LifeState lb = NpcSimStore.Life(bold);
                lt.Courage = 10;
                lt.Ambition = 10;
                timid.Skill = 10;
                lb.Courage = 80;
                lb.Ambition = 70;
                bold.Skill = 40;
                var pool = new List<NpcProfile> { timid, bold };
                NpcProfile got = NpcGathering.AmongGameHosts(pool);
                int hi = lb.Courage + lb.Ambition + bold.Skill / 2;
                int lo = lt.Courage + lt.Ambition + timid.Skill / 2;
                bool ok = got == bold && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + bold.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "game_gather_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after game-gather.
            return okTowns + NpcWatchRecruitHeal.HealWatchRecruit(hereR, hereT);
        }
    }
}
