// NPC Minds - F-hall-clerk: hall reception prefers Skill+lean, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHallClerkHeal
    {
        /// <summary>Among picks skilled warm; low-skill cold listed first so Find would lose.</summary>
        public static int HealHallClerk(string hereR, string hereT)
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
                if (ots.Council == null)
                    ots.Council = new List<string>();
                if (!ots.Council.Contains(face.Key))
                    ots.Council.Add(face.Key);
                cold.Occupation = "scribe";
                warm.Occupation = "scribe";
                cold.Skill = 15;
                warm.Skill = 70;
                NpcTiesRich.Set(cold, face, 5, 10, 5, 30, 0, 0, "hall cold");
                NpcTiesRich.Set(face, cold, 5, 10, 5, 30, 0, 0, "hall cold back");
                NpcTiesRich.Set(warm, face, 55, 70, 60, 0, 5, 0, "hall warm");
                NpcTiesRich.Set(face, warm, 55, 70, 60, 0, 5, 0, "hall warm back");
                var hall = new Project { Kind = NpcWorksPick.Hall, Name = "Town Hall", Status = "done" };
                var pool = new List<NpcProfile> { cold, warm, face };
                NpcProfile got = NpcHallClerkPick.Among(pool, ots, hall);
                int hi = NpcHallClerkPick.Score(warm, face, hall);
                int lo = NpcHallClerkPick.Score(cold, face, hall);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hall_clerk_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after hall-clerk.
            return okTowns + NpcContagionVictimHeal.HealContagionVictim(hereR, hereT);
        }
    }
}
