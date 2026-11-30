// NPC Minds - F-guild-recruit: hall enroll prefers skilled warm-to-member, not first HallFit.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuildRecruitHeal
    {
        /// <summary>AmongRecruits picks warm skilled; cold low-skill listed first so foreach would lose.</summary>
        public static int HealGuildRecruit(string hereR, string hereT)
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
                NpcProfile face = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (face == null) { face = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (face == null || cold == null || warm == null)
                    continue;
                n++;
                face.Guild = "The Fighters Guild";
                cold.Guild = "";
                warm.Guild = "";
                cold.Occupation = "guard";
                warm.Occupation = "guard";
                cold.Skill = 20;
                warm.Skill = 60;
                NpcTiesRich.Set(cold, face, 5, 10, 5, 30, 0, 0, "guild cold");
                NpcTiesRich.Set(face, cold, 5, 10, 5, 30, 0, 0, "guild cold back");
                NpcTiesRich.Set(warm, face, 55, 70, 60, 0, 5, 0, "guild warm");
                NpcTiesRich.Set(face, warm, 55, 70, 60, 0, 5, 0, "guild warm back");
                var pool = new List<NpcProfile> { cold, warm, face };
                NpcProfile got = NpcGuildLife.AmongRecruits(pool, null);
                int hi = NpcTiesRich.BallotLean(warm, face);
                int lo = NpcTiesRich.BallotLean(cold, face);
                bool ok = got == warm && warm.Skill > cold.Skill && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " sk=" + warm.Skill +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " skW=" + warm.Skill + " skC=" + cold.Skill +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guild_recruit_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after guild-recruit.
            return okTowns + NpcObservanceHostHeal.HealObservanceHost(hereR, hereT);
        }
    }
}
