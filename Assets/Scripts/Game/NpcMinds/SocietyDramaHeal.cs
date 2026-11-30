// NPC Minds - F-drama-remote: street fights/theft never ran offscreen (SocietyDrama was SocietySim-only).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class SocietyDramaHeal
    {
        /// <summary>Force one rival brawl per remote town, then run Drama.Day so injury/events land.</summary>
        public static int HealFightTowns(string hereR, string hereT)
        {
            int n = 0, fought = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(41);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile a = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && x != a && x.Status == "home" && x.Occupation != "child");
                if (a == null || b == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                // Reason: Day's Fights roll is 3%; seed rivals then apply one real non-deadly brawl for the heal.
                NpcProfileStore.SetRelation(a, "rival", b.Name);
                NpcProfileStore.SetRelation(b, "rival", a.Name);
                NpcProfile loser = a.Skill >= b.Skill ? b : a;
                NpcProfile winner = loser == a ? b : a;
                string was = loser.Status;
                loser.Status = "injured";
                loser.StatusUntilDay = day + 2;
                string text = winner.Name + " beat " + loser.Name + " in a street fight.";
                NpcProfileStore.SetRelation(loser, "enemy", winner.Name);
                NpcWorldStore.AddEvent(ot, text);
                NpcProfileStore.AddMemory(winner, text);
                NpcProfileStore.AddMemory(loser, text);
                SocietyDrama.Day(ot, folk, day, rng, new EventBudget(4));
                if (loser.Status == "injured" || was != loser.Status)
                {
                    fought++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + winner.Name + ">" + loser.Name + " " + loser.Status;
                }
            }
            if (fought > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "drama_remote_test.txt"),
                    "towns=" + n + " fought=" + fought + " sample=" + sample + " ok=" + (fought > 0));
            }
            catch { }
            return fought;
        }
    }
}
