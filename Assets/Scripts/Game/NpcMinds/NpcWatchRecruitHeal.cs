// NPC Minds - F-watch-recruit: watch recruit prefers Courage+lean, not IdleDays-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWatchRecruitHeal
    {
        /// <summary>Among picks bold warm; timid high-Idle listed first so IdleDays Find would lose.</summary>
        public static int HealWatchRecruit(string hereR, string hereT)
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
                NpcProfile face = null, timid = null, bold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (face == null) { face = x; continue; }
                    if (timid == null) { timid = x; continue; }
                    bold = x;
                    break;
                }
                if (face == null || timid == null || bold == null)
                    continue;
                n++;
                face.Status = "home";
                timid.Status = "home";
                bold.Status = "home";
                face.HasShop = false;
                timid.HasShop = false;
                bold.HasShop = false;
                face.EmployerKey = "";
                timid.EmployerKey = "";
                bold.EmployerKey = "";
                face.Occupation = "merchant";
                timid.Occupation = "labourer";
                bold.Occupation = "labourer";
                LifeState lt = NpcSimStore.Life(timid);
                LifeState lb = NpcSimStore.Life(bold);
                // Reason: timid IdleDays high so old FindRecruit would pick timid; Courage tips bold.
                lt.Courage = 10;
                lt.IdleDays = 20;
                timid.Skill = 10;
                lb.Courage = 80;
                lb.IdleDays = 0;
                bold.Skill = 40;
                NpcTiesRich.Set(timid, face, 5, 10, 5, 30, 0, 0, "watch cold");
                NpcTiesRich.Set(face, timid, 5, 10, 5, 30, 0, 0, "watch cold back");
                NpcTiesRich.Set(bold, face, 55, 70, 60, 0, 5, 0, "watch warm");
                NpcTiesRich.Set(face, bold, 55, 70, 60, 0, 5, 0, "watch warm back");
                var pool = new List<NpcProfile> { timid, bold, face };
                NpcProfile got = NpcWatchRecruitPick.Among(pool, face, true);
                int hi = NpcWatchRecruitPick.Score(bold, face);
                int lo = NpcWatchRecruitPick.Score(timid, face);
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
                File.WriteAllText(Path.Combine(dir, "watch_recruit_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after watch-recruit.
            return okTowns + NpcHallClerkHeal.HealHallClerk(hereR, hereT);
        }
    }
}
