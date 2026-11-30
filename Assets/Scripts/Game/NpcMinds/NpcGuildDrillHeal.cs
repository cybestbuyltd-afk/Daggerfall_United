// NPC Minds - F-guild-drill: drill pick prefers Ambition+Skill, not first guild Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuildDrillHeal
    {
        /// <summary>Among picks ambitious skilled; content listed first so Find would lose.</summary>
        public static int HealGuildDrill(string hereR, string hereT)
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
                NpcProfile content = null, driven = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (content == null) { content = x; continue; }
                    driven = x;
                    break;
                }
                if (content == null || driven == null)
                    continue;
                n++;
                content.Status = "home";
                driven.Status = "home";
                content.Guild = "The Fighters Guild";
                driven.Guild = "The Fighters Guild";
                LifeState lc = NpcSimStore.Life(content);
                LifeState ld = NpcSimStore.Life(driven);
                lc.Ambition = 10;
                content.Skill = 10;
                ld.Ambition = 80;
                driven.Skill = 50;
                var pool = new List<NpcProfile> { content, driven };
                NpcProfile got = NpcGuildDrillPick.Among(pool);
                int hi = NpcGuildDrillPick.Score(driven);
                int lo = NpcGuildDrillPick.Score(content);
                bool ok = got == driven && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + driven.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guild_drill_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after guild-drill.
            return okTowns + NpcAmbitionAimHeal.HealAmbitionAim(hereR, hereT);
        }
    }
}
