// NPC Minds - F-magic-mage: mage pick prefers Skill, not first IsMage Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMagicMageHeal
    {
        /// <summary>Among picks skilled mage; low-skill listed first so Find would lose.</summary>
        public static int HealMagicMage(string hereR, string hereT)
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
                NpcProfile weak = null, strong = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (weak == null) { weak = x; continue; }
                    strong = x;
                    break;
                }
                if (weak == null || strong == null)
                    continue;
                n++;
                weak.Status = "home";
                strong.Status = "home";
                weak.Occupation = "mage";
                strong.Occupation = "mage";
                weak.Guild = "The Mages Guild";
                strong.Guild = "The Mages Guild";
                weak.Skill = 20;
                strong.Skill = 80;
                var pool = new List<NpcProfile> { weak, strong };
                NpcProfile got = NpcMagicMagePick.Among(pool);
                int hi = NpcMagicMagePick.Score(strong);
                int lo = NpcMagicMagePick.Score(weak);
                bool ok = got == strong && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + strong.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "magic_mage_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after magic-mage.
            return okTowns + NpcMagicHealerHeal.HealMagicHealer(hereR, hereT);
        }
    }
}
