// NPC Minds - F-theft-pick: cold TiesRich preferred over warm friend.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTheftPickHeal
    {
        /// <summary>Stranger with cold lean beats friend with warm lean as theft mark.</summary>
        public static int HealTheftPick(string hereR, string hereT)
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
                NpcProfile thief = null, friend = null, stranger = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (thief == null) { thief = x; continue; }
                    if (friend == null) { friend = x; continue; }
                    stranger = x;
                    break;
                }
                if (thief == null || friend == null || stranger == null)
                    continue;
                n++;
                friend.Gold = Mathf.Max(friend.Gold, 40);
                stranger.Gold = Mathf.Max(stranger.Gold, 40);
                NpcTiesRich.Set(thief, friend, 60, 70, 50, 0, 20, 10, "theft pick friend base");
                NpcTiesRich.Set(thief, stranger, 5, 10, 5, 20, 0, 0, "theft pick stranger base");
                // Reason: null rng = lean-only scores; Victim noise cannot flip a 60-vs-5 gap.
                int friendScore = NpcTheftPick.Score(thief, friend, null);
                int strangerScore = NpcTheftPick.Score(thief, stranger, null);
                NpcProfile pick = NpcTheftPick.Victim(thief, new List<NpcProfile> { thief, friend, stranger }, new System.Random(17));
                bool ok = strangerScore < friendScore && pick == stranger;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + thief.Name + "->" + stranger.Name +
                                 " lo=" + strangerScore + " hi=" + friendScore;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " pick=" + (pick != null ? pick.Name : "?") +
                             " lo=" + strangerScore + " hi=" + friendScore;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "theft_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-fight-odds — fear tips street-fight chance.
            return okTowns + NpcFightOddsHeal.HealFightOdds(hereR, hereT);
        }
    }
}
