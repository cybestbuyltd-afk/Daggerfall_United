// NPC Minds - F-vote-close: biased VoteLean sees second friend as proposer.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVoteCloseHeal
    {
        /// <summary>VoteLean tips up when proposer is second friend (RelationTo names first).</summary>
        public static int HealVoteClose(string hereR, string hereT)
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
                NpcProfile c = null, first = null, by = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (c == null) { c = x; continue; }
                    if (first == null) { first = x; continue; }
                    by = x;
                    break;
                }
                if (c == null || first == null || by == null)
                    continue;
                n++;
                if (c.Relations != null) c.Relations.Clear();
                NpcProfileStore.SetRelation(c, "friend", first.Name);
                NpcProfileStore.SetRelation(c, "friend", by.Name);
                LifeState lc = NpcSimStore.Life(c);
                lc.Honesty = 40;
                lc.Loyalty = 70;
                lc.Generosity = 50;
                var m = new CouncilMotion();
                m.ByKey = by.Key;
                m.Cost = 0;
                int lean = NpcOfficial.VoteLean(c, m, ots, 50);
                string only = SocietySim.RelationTo(c, "friend");
                bool ok = lean >= 75 && only == first.Name && NpcClose.Is(c, by);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + c.Name + " lean=" + lean + " by=" + by.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " lean=" + lean + " only=" + only + " close=" + NpcClose.Is(c, by);
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "vote_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-mentor-pick — best BindScore pair binds first.
            return okTowns + NpcMentorPickHeal.HealMentorPick(hereR, hereT);
        }
    }
}
