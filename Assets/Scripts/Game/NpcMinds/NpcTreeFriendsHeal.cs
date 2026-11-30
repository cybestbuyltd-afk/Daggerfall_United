// NPC Minds - F-tree-friends: second friend appears on the inspection friendships page.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTreeFriendsHeal
    {
        /// <summary>AppendInspection lists second friend; RelationTo still names first.</summary>
        public static int HealTreeFriends(string hereR, string hereT)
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
                NpcProfile p = null, first = null, second = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Status == "dead" || x.Occupation == "child")
                        continue;
                    if (p == null) { p = x; continue; }
                    if (first == null) { first = x; continue; }
                    second = x;
                    break;
                }
                if (p == null || first == null || second == null)
                    continue;
                n++;
                if (p.Relations != null) p.Relations.Clear();
                // Reason: F-tree-friends — first friend listed first; page must still show second.
                NpcProfileStore.SetRelation(p, "friend", first.Name);
                NpcProfileStore.SetRelation(p, "friend", second.Name);
                string only = SocietySim.RelationTo(p, "friend");
                var pages = new List<string>();
                NpcFamilyTree.AppendInspection(pages, new List<NpcProfile> { p, first, second });
                string blob = string.Join("\n", pages.ToArray());
                bool ok = only == first.Name && blob.IndexOf(second.Name) >= 0 &&
                          blob.IndexOf(p.Name + " and " + second.Name) >= 0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + "+" + second.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " only=" + only + " has2=" + (blob.IndexOf(second.Name) >= 0);
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "tree_friends_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-bonds-close — disputed beliefs touch any close row.
            return okTowns + NpcBondsCloseHeal.HealBondsClose(hereR, hereT);
        }
    }
}
