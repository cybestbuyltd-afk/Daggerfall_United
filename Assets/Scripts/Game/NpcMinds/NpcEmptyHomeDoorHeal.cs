// NPC Minds - F-empty-home-door: evidence AnyoneHome shape via OughtToBeHome + OwnerLabel.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcEmptyHomeDoorHeal
    {
        /// <summary>Home activity unlocks; work locks; owner label non-empty.</summary>
        public static int HealEmptyHomeDoor(string hereR, string hereT)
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
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile owner = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    // Reason: the family of a built house is not at home behind the door of the plan's key.
                    if (x == null || x.HomeKey == 0 || x.Occupation == "child" || NpcSiteDoors.BuiltOn(x, x.HomeKey, true) != null)
                        continue;
                    owner = x;
                    break;
                }
                if (owner == null)
                    continue;
                n++;
                int key = owner.HomeKey;
                // Reason: many profiles have empty HomeName; label must still name the house.
                if (string.IsNullOrEmpty(owner.HomeName))
                    owner.HomeName = owner.Name + "'s house";
                owner.Status = "home";
                LifeState life = NpcSimStore.Life(owner);
                life.Activity = NpcRoutine.Home;
                bool homeYes = NpcSiteDoors.LivesHere(owner, key) && NpcFamilyLife.OughtToBeHome(owner);
                life.Activity = NpcRoutine.Work;
                bool homeNo = !(NpcSiteDoors.LivesHere(owner, key) && NpcFamilyLife.OughtToBeHome(owner));
                life.Activity = NpcRoutine.Home;
                string label = NpcEmptyHomeDoor.OwnerLabel(key, ots.Region, ots.Town);
                bool labelOk = !string.IsNullOrEmpty(label) && label != "this house";
                bool ok = homeYes && homeNo && labelOk;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + owner.Name + " label=" + label;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " homeYes=" + homeYes + " homeNo=" + homeNo + " label=" + label;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "empty_home_door_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcShopDayHeal.HealShopDay(hereR, hereT);
        }
    }
}
