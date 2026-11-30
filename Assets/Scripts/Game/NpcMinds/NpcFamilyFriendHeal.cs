// NPC Minds - F-family-friend: Friend sees second friend when RelationTo names first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFamilyFriendHeal
    {
        /// <summary>NpcClose.Friend true for second friend; RelationTo still names first.</summary>
        public static int HealFamilyFriend(string hereR, string hereT)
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
                NpcProfile a = null, first = null, second = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Status == "dead" || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (first == null) { first = x; continue; }
                    second = x;
                    break;
                }
                if (a == null || first == null || second == null)
                    continue;
                n++;
                if (a.Relations != null) a.Relations.Clear();
                // Reason: F-family-friend — first friend listed first; Friend must still see second.
                NpcProfileStore.SetRelation(a, "friend", first.Name);
                NpcProfileStore.SetRelation(a, "friend", second.Name);
                string only = SocietySim.RelationTo(a, "friend");
                bool see = NpcClose.Friend(a, second);
                bool ok = see && only == first.Name && NpcClose.Friend(a, first);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "~" + second.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " see=" + see + " only=" + only;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "family_friend_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-market-seller — meal coin prefers a trusted merchant.
            return okTowns + NpcMarketSellerHeal.HealMarketSeller(hereR, hereT);
        }
    }
}
