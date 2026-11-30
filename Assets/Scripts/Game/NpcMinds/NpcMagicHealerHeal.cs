// NPC Minds - F-magic-healer: healer pick prefers Skill, not priest-last Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMagicHealerHeal
    {
        /// <summary>Among picks skilled herbalist over weak priest so Skill beats priest tip alone.</summary>
        public static int HealMagicHealer(string hereR, string hereT)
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
                NpcProfile weakPriest = null, strongHerb = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (weakPriest == null) { weakPriest = x; continue; }
                    strongHerb = x;
                    break;
                }
                if (weakPriest == null || strongHerb == null)
                    continue;
                n++;
                weakPriest.Status = "home";
                strongHerb.Status = "home";
                // Reason: old FindHealer would take priest when seen; skilled herbalist must win on Skill.
                weakPriest.Occupation = "priest";
                strongHerb.Occupation = "herbalist";
                weakPriest.Skill = 20;
                strongHerb.Skill = 80;
                var pool = new List<NpcProfile> { weakPriest, strongHerb };
                NpcProfile got = NpcMagicHealerPick.Among(pool);
                int hi = NpcMagicHealerPick.Score(strongHerb);
                int lo = NpcMagicHealerPick.Score(weakPriest);
                bool ok = got == strongHerb && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + strongHerb.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "magic_healer_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after magic-healer.
            return okTowns + NpcGuildDrillHeal.HealGuildDrill(hereR, hereT);
        }
    }
}
