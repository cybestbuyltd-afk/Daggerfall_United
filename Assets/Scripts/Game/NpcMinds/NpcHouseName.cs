// NPC Minds - the name on a house of the game's own is the name of the household that lives in it now.
// Reason: the name was written on the map once, by whoever moved in (also a lodger or a relative joining), and
// never taken back: building 196865 was still "Lysausa Greenston's house" on the map and inside while Chrystyna
// Ashing lived there, and an emptied house kept a name for good. One place now says what a house is called, and
// the map, the door and the rooms are set from it. Built houses keep their own names (NpcSiteLabels).
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcHouseName
    {
        const string Tail = "'s house";

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        /// <summary>The living people of this town whose home is the game's own house under this key.</summary>
        public static List<NpcProfile> Household(int key, List<NpcProfile> folk)
        {
            var here = new List<NpcProfile>();
            if (key == 0 || folk == null || NpcSiteDoors.IsSiteKey(key))
                return here;
            foreach (NpcProfile p in folk)
                if (Alive(p) && p.HomeKey == key && NpcSiteDoors.BuiltOn(p, key, true) == null)
                    here.Add(p);
            return here;
        }

        /// <summary>What the house under this key is called by who lives in it; "" when nobody does.</summary>
        public static string Of(int key, List<NpcProfile> folk, TownSim ts)
        {
            List<NpcProfile> here = Household(key, folk);
            if (here.Count == 0)
                return "";
            return NameBy(NpcHouseholds.Owner(here, ts), ts);
        }

        static string NameBy(NpcProfile head, TownSim ts)
        {
            // Reason: someone whose new house is finished but does not stand yet still lives in the old one - a
            // house of the game's own is never shown under the name of a house the town built.
            bool own = string.IsNullOrEmpty(head.HomeName) || (ts != null && ts.Projects != null && ts.Projects.Exists(pr =>
                pr != null && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse) && pr.Name == head.HomeName));
            return own ? head.Name + Tail : head.HomeName;
        }

        /// <summary>The house name a newcomer takes: the name the people already living there use, else their own.</summary>
        public static string For(NpcProfile p, int key)
        {
            if (p == null)
                return "";
            List<NpcProfile> here = Household(key, NpcProfileStore.AllInTown(p.Region, p.Town));
            here.Remove(p);
            if (here.Count == 0)
                return p.Name + Tail;
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            return NameBy(NpcHouseholds.Owner(here, ts), ts);
        }

        /// <summary>True when the house is called after somebody who is not one of the people living in it.</summary>
        public static bool NamedAfterAbsent(string label, List<NpcProfile> household)
        {
            if (string.IsNullOrEmpty(label) || !label.EndsWith(Tail) || household == null)
                return false;
            return !household.Exists(p => p != null && label == p.Name + Tail);
        }

        /// <summary>The grown person longest in the house (a child only when there is no grown one).</summary>
        public static NpcProfile Head(List<NpcProfile> household)
        {
            NpcProfile best = null;
            foreach (NpcProfile p in household)
            {
                if (p == null)
                    continue;
                bool grown = p.Occupation != "child", bestGrown = best != null && best.Occupation != "child";
                if (best == null || (grown && !bestGrown) || (grown == bestGrown && p.ArrivedDay < best.ArrivedDay))
                    best = p;
            }
            return best;
        }

        static bool QuestNamed(PlayerGPS gps, int key)
        {
            string name = "";
            bool a = false, b = false, c = false;
            TalkManager talk = GameManager.Instance.TalkManager;
            return talk != null && talk.IsBuildingQuestResource(gps.CurrentMapID, key, ref name, ref a, ref b, ref c);
        }

        /// <summary>
        /// Sets the name the map holds for one of the game's own houses in the town the player is in: the
        /// household's name, or the game's own name again when nobody lives there. A house in a quest is left alone.
        /// With discover=false a house the player has not found yet stays unfound. True when the name changed.
        /// </summary>
        public static bool Publish(int key, bool discover)
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded || NpcSiteDoors.IsSiteKey(key) || !NpcSiteDoors.IsResidence(key))
                return false;
            string region = gps.CurrentRegionName, town = gps.CurrentLocation.Name;
            return Publish(key, discover, NpcProfileStore.AllInTown(region, town), NpcSimStore.Town(region, town), gps);
        }

        /// <summary>As above for a house of the named town: only the town the player is in has a map to set.</summary>
        public static bool Publish(int key, bool discover, string region, string town)
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded || gps.CurrentRegionName != region || gps.CurrentLocation.Name != town)
                return false;
            return Publish(key, discover);
        }

        static bool Publish(int key, bool discover, List<NpcProfile> folk, TownSim ts, PlayerGPS gps)
        {
            PlayerGPS.DiscoveredBuilding db;
            bool known = gps.GetDiscoveredBuilding(key, out db);
            if (!known && !discover)
                return false;
            string want = Of(key, folk, ts);
            if (want == "")
            {
                // Reason: only a name of this kind is taken back - a quest's name or the game's own is not ours.
                if (!known || !db.isOverrideName || string.IsNullOrEmpty(db.displayName) || !db.displayName.EndsWith(Tail) ||
                    string.IsNullOrEmpty(db.oldDisplayName) || QuestNamed(gps, key))
                    return false;
                // Reason: overriding with the old name is how the game itself clears an override.
                Rename(gps, key, db.oldDisplayName, known, db);
                return true;
            }
            if ((known && db.displayName == want) || QuestNamed(gps, key))
                return false;
            Rename(gps, key, want, known, db);
            return true;
        }

        static void Rename(PlayerGPS gps, int key, string name, bool known, PlayerGPS.DiscoveredBuilding was)
        {
            if (known)
                UnityEngine.Debug.Log("NPC Minds house name: building " + key + " was '" + was.displayName + "', is '" + name + "' now");
            gps.DiscoverBuilding(key, name);
            // Reason: naming a building writes its record anew - the name the player wrote on it and the lock
            // they failed at are theirs and stay.
            if (known && !string.IsNullOrEmpty(was.customUserDisplayName))
                gps.SetDiscoveredBuildingCustomName(key, was.customUserDisplayName);
            if (known && was.lastLockpickAttempt != 0)
                gps.SetLastLockpickAttempt(key, was.lastLockpickAttempt);
        }

        /// <summary>After the households were put right: every house the player has found carries its household's name.</summary>
        public static int PublishAll(List<NpcProfile> folk, BuildingDirectory dir, TownSim ts)
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded || folk == null || dir == null)
                return 0;
            int n = 0;
            foreach (int key in NpcHomes.AllHouses(dir))
                if (Publish(key, false, folk, ts, gps))
                    n++;
            return n;
        }

        /// <summary>The player stands in a house of the game's own: the name the rooms go by is the household's.</summary>
        public static void Inside(int key)
        {
            GameManager gm = GameManager.Instance;
            PlayerEnterExit pee = gm != null ? gm.PlayerEnterExit : null;
            if (pee == null || gm.PlayerGPS == null || key == 0 || NpcSiteDoors.IsSiteKey(key))
                return;
            Publish(key, false);
            PlayerGPS.DiscoveredBuilding db;
            // Reason: the game copied the building's record before the door opened; hand it the record as it is now.
            if (pee.BuildingDiscoveryData.buildingKey == key && gm.PlayerGPS.GetDiscoveredBuilding(key, out db))
                pee.BuildingDiscoveryData = db;
        }
    }
}
