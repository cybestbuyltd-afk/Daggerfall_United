// NPC Minds - F-bonds-close: BeliefTouches sees second friend of the disputed person.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBondsCloseHeal
    {
        /// <summary>BeliefTouches true for second friend; RelationTo still names first.</summary>
        public static int HealBondsClose(string hereR, string hereT)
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
                NpcProfile b = null, first = null, subj = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (b == null) { b = x; continue; }
                    if (first == null) { first = x; continue; }
                    subj = x;
                    break;
                }
                if (b == null || first == null || subj == null)
                    continue;
                n++;
                if (b.Relations != null) b.Relations.Clear();
                // Reason: F-bonds-close — first friend listed first; BeliefTouches must still see subj.
                NpcProfileStore.SetRelation(b, "friend", first.Name);
                NpcProfileStore.SetRelation(b, "friend", subj.Name);
                string only = SocietySim.RelationTo(b, "friend");
                bool touch = NpcBonds.BeliefTouches(b, subj.Name);
                bool ok = touch && only == first.Name && only != subj.Name;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + b.Name + "->" + subj.Name + " touch=True";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " touch=" + touch + " only=" + only;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "bonds_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-family-friend — friend count sees every friend row.
            return okTowns + NpcFamilyFriendHeal.HealFamilyFriend(hereR, hereT);
        }
    }
}
