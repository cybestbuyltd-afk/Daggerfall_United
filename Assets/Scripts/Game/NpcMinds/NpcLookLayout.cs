// NPC Minds - the picture the game itself draws a house, shop or temple person with, read from the town's own
// layout (Request M: a person's picture is never replaced).
// Reason: a person the game placed in a building has a standing picture there whether the player has seen it yet
// or not. Without this, someone met only by name (a keeper who came to the tavern, a visitor at the door) was given
// a walking look - and turned into another body the day the player walked into their shop.
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcLookLayout
    {
        // Reason: asked on every showing; a town's layout does not change, so each answer is worked out once.
        static readonly Dictionary<string, int[]> found = new Dictionary<string, int[]>();
        static readonly Dictionary<string, DFBlock[]> towns = new Dictionary<string, DFBlock[]>();
        static readonly Dictionary<string, DFLocation> places = new Dictionary<string, DFLocation>();

        /// <summary>True for a key the game gives the people of its buildings: region|town|building|place.</summary>
        public static bool OfLayout(NpcProfile p, out int building, out string place)
        {
            building = 0;
            place = "";
            string[] parts = (p != null ? p.Key ?? "" : "").Split('|');
            if (parts.Length != 4 || !int.TryParse(parts[2], out building) || building == 0)
                return false;
            place = parts[3];
            return true;
        }

        /// <summary>The people the game's layout places in a building of a town, or null when it is no building of the layout.</summary>
        public static DFBlock.RmbBlockPeopleRecord[] PeopleOf(string region, string townName, int building, out DFLocation location)
        {
            DFBlock.RmbBlockData inside;
            return InteriorOf(region, townName, building, out inside, out location) ? inside.BlockPeopleRecords : null;
        }

        /// <summary>Everything the game's layout puts inside a building of a town: its furniture, things and people.</summary>
        public static bool InteriorOf(string region, string townName, int building, out DFBlock.RmbBlockData inside, out DFLocation location)
        {
            inside = new DFBlock.RmbBlockData();
            DFBlock[] blocks = BlocksOf(region, townName, out location);
            if (blocks == null)
                return false;
            int layoutX, layoutY, index;
            BuildingDirectory.ReverseBuildingKey(building, out layoutX, out layoutY, out index);
            int width = location.Exterior.ExteriorData.Width;
            int at = layoutY * width + layoutX;
            if (layoutX < 0 || layoutX >= width || at < 0 || at >= blocks.Length || blocks[at].RmbBlock.SubRecords == null ||
                index < 0 || index >= blocks[at].RmbBlock.SubRecords.Length)
                return false;
            inside = blocks[at].RmbBlock.SubRecords[index].Interior;
            return true;
        }

        /// <summary>Drops the layout kept for a town the player is not in (NpcTownAhead reads many towns once).</summary>
        public static void Forget(string region, string townName)
        {
            string town = region + "|" + townName;
            towns.Remove(town);
            places.Remove(town);
        }

        /// <summary>The blocks of a town's layout with their building data, or null. Read once for each town.</summary>
        public static DFBlock[] BlocksOf(string region, string townName, out DFLocation location)
        {
            string town = region + "|" + townName;
            DFBlock[] blocks;
            if (!towns.TryGetValue(town, out blocks))
            {
                towns[town] = null;
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                if (gps.CurrentLocation.Loaded && gps.CurrentRegionName == region && gps.CurrentLocation.Name == townName)
                    location = gps.CurrentLocation;
                else if (!DaggerfallUnity.Instance.ContentReader.GetLocation(region, townName, out location))
                    return null;
                // Reason: the parameter is declared 'in'; see NpcSiteModel.BlockName for the two compilers.
#if DFU_CORE_NPC
                blocks = RMBLayout.GetLocationBuildingData(location);
#else
                blocks = RMBLayout.GetLocationBuildingData(ref location);
#endif
                towns[town] = blocks;
                places[town] = location;
            }
            location = new DFLocation();
            if (blocks == null || !places.TryGetValue(town, out location))
                return null;
            return blocks;
        }

        /// <summary>The standing picture the game draws this person with in their building, when they are one of its own.</summary>
        public static bool Find(NpcProfile p, out int archive, out int record)
        {
            archive = record = -1;
            int building;
            string place;
            if (!OfLayout(p, out building, out place))
                return false;
            int[] known;
            if (found.TryGetValue(p.Key, out known))
            {
                if (known == null)
                    return false;
                archive = known[0];
                record = known[1];
                return true;
            }
            found[p.Key] = null;
            try
            {
                DFLocation location;
                DFBlock.RmbBlockPeopleRecord[] people = PeopleOf(p.Region, p.Town, building, out location);
                if (people == null)
                    return false;
                foreach (DFBlock.RmbBlockPeopleRecord o in people)
                {
                    // Reason: the same two numbers NpcTarget.KeyOf builds the key from (StaticNPC.SetLayoutData).
                    int hash = StaticNPC.GetPositionHash(o.XPos, o.YPos, o.ZPos);
                    string id = hash != 0 ? hash.ToString() : "n" + ((int)o.Position ^ building + location.LocationIndex);
                    if (id != place)
                        continue;
                    archive = o.TextureArchive;
                    record = o.TextureRecord;
                    found[p.Key] = new[] { archive, record };
                    return archive > 0;
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogWarning("NPC Minds layout picture of " + p.Name + ": " + ex.Message);
            }
            return false;
        }
    }
}
