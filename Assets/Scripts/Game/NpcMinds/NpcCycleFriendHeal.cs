// NPC Minds - F-cycle-friend: tend gratitude sets Relations friend (patient→carer) for non-kin care.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleFriendHeal
    {
        /// <summary>Non-kin neighbour tend; assert patient Relations friend = carer (Bonds feed parity).</summary>
        public static int HealCycleFriend(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "", bad = "";   // bad: the first town that did not pass, and why
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile carer = null, hurt = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    if (NpcPlan.Of(a.Key) != null)
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || b.Occupation == "child")
                            continue;
                        if (NpcPlan.Of(b.Key) != null)
                            continue;
                        // Reason: SetRelation(friend) refuses when a Bond row already names the other.
                        if (NpcFamily.IsKin(a, b))
                            continue;
                        carer = a;
                        hurt = b;
                        break;
                    }
                    if (carer != null)
                        break;
                }
                if (carer == null || hurt == null)
                    continue;
                n++;
                // Reason: Medicate needs a real Ailment row — Status alone is not enough.
                NpcAilment.Strike(hurt, NpcWorldStore.Today(), "injury", 3);
                NpcNeeds.Clear(carer);
                LifeState lk = NpcSimStore.Life(carer);
                if (lk.Vows != null) lk.Vows.Clear();
                NpcSelfImage.Set(carer, NpcSelfImage.Protector, 80);
                lk.DriveValue = "";
                lk.DriveAim = "";
                lk.Doing = "";
                string suffix = ": " + carer.Name;
                if (hurt.Relations == null) hurt.Relations = new List<string>();
                // Reason: SetRelation(friend) no-ops if any Bond row names the carer — clear that suffix entirely.
                hurt.Relations.RemoveAll(r => r != null &&
                    r.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                // Reason: RelationTo("friend") returns the first friend only — clear all friends so carer is visible.
                hurt.Relations.RemoveAll(r => r != null &&
                    r.StartsWith("friend:", StringComparison.OrdinalIgnoreCase));
                if (hurt.Spouse != null &&
                    string.Equals(hurt.Spouse, carer.Name, StringComparison.OrdinalIgnoreCase))
                    hurt.Spouse = "";
                bool before = HasFriend(hurt, carer.Name);
                NpcTiesRich.Set(carer, hurt, 50, 60, 70, 5, 40, 70, "friend heal care");
                if (carer.Goods == null) carer.Goods = new List<string>();
                while (carer.Goods.Count >= NpcInventory.MaxUnits)
                    carer.Goods.RemoveAt(0);
                while (NpcInventory.Count(carer, "potion") > 0)
                    NpcInventory.Take(carer, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(carer, "potion", 1);
                NpcPersonCycle.Run(carer, hurt, "kin_seen");
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                bool friend = HasFriend(hurt, carer.Name);
                if (!before && tended && friend)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + hurt.Name + " friend=" + carer.Name;
                }
                else if (bad.Length == 0)
                    bad = ots.Town + " before=" + before + " tended=" + tended +
                          " friend=" + friend + " doing=" + (lk.Doing ?? "") + " hurt=" + hurt.Status;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_friend_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample + " bad=" + bad +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcCycleLoyaltyHeal.HealCycleLoyalty(hereR, hereT);
        }

        static bool HasFriend(NpcProfile p, string otherName)
        {
            if (p == null || p.Relations == null || string.IsNullOrEmpty(otherName))
                return false;
            string want = "friend: " + otherName;
            for (int i = 0; i < p.Relations.Count; i++)
            {
                string r = p.Relations[i];
                if (r != null && string.Equals(r, want, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
