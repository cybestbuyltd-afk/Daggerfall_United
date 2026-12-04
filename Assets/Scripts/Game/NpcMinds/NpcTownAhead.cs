// NPC Minds - the towns just ahead of the player have their people before the player arrives.
// A town used to get its people the first time the player stood in it, so the road ahead was always empty:
// no news came from the next village and nobody there had lived a day. Now every town within a few map
// squares is read from the game's own layout, one town at a time, and its people are made exactly as the
// arrival census makes them (same key, same name, same house). Arriving later finds them already known.
// Only near towns: the whole map at once would be far too heavy.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcTownAhead
    {
        /// <summary>How many map squares around the player are looked at.</summary>
        public const int Reach = 3;
        // Reason: one town costs a short moment; spaced out, the player never feels several in a row.
        const float Every = 4f;

        public static int LastNew, LastChildren, LastMs, TownsDone, PeopleDone;

        static float next;
        static int lastX = -1, lastY = -1;
        static readonly List<NpcWorldMap.Town> queue = new List<NpcWorldMap.Town>();
        // Reason: a town is read once in a session, whether it gave people or not.
        static readonly HashSet<string> tried = new HashSet<string>();

        public static void Reset()
        {
            next = Time.realtimeSinceStartup + 15f;
            lastX = lastY = -1;
            queue.Clear();
            tried.Clear();
        }

        public static void Tick()
        {
            if (Time.realtimeSinceStartup < next)
                return;
            next = Time.realtimeSinceStartup + Every;
            GameManager game = GameManager.Instance;
            if (!NpcMindsConfig.Settings.SocietySim || game == null || !game.IsPlayingGame() || game.PlayerGPS == null)
                return;
            // Reason: a test window must not add towns to the player's world by itself; the test asks for it by name.
            if (DaggerfallWorkshop.Game.Utility.UnattendedRun.On)
                return;
            DFPosition at = game.PlayerGPS.CurrentMapPixel;
            if (at.X != lastX || at.Y != lastY)
            {
                lastX = at.X;
                lastY = at.Y;
                queue.Clear();
                queue.AddRange(Plan(at.X, at.Y));
            }
            if (queue.Count == 0)
                return;
            NpcWorldMap.Town t = queue[0];
            queue.RemoveAt(0);
            People(t.Region, t.Name);
        }

        /// <summary>The near towns that still have none of the game's own people, nearest first. Reads only.</summary>
        public static List<NpcWorldMap.Town> Plan(int x, int y)
        {
            var open = new List<NpcWorldMap.Town>();
            HashSet<string> peopled = Peopled();
            foreach (NpcWorldMap.Town t in NpcWorldMap.Around(x, y, Reach))
            {
                string id = t.Region + "|" + t.Name;
                if (tried.Contains(id) || peopled.Contains(id) || Here(t.Region, t.Name))
                    continue;
                open.Add(t);
            }
            return open;
        }

        /// <summary>Towns where at least one person of the game's layout is already known (visited, or made ahead).</summary>
        static HashSet<string> Peopled()
        {
            var set = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                int building;
                string place;
                if (p != null && NpcLookLayout.OfLayout(p, out building, out place))
                    set.Add(p.Region + "|" + p.Town);
            }
            return set;
        }

        static bool Here(string region, string town)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps != null && gps.CurrentLocation.Loaded && gps.CurrentRegionName == region && gps.CurrentLocation.Name == town;
        }

        /// <summary>
        /// Makes the people the game's layout stands in the buildings of a town the player is not in.
        /// Returns how many are new. A second call makes nobody: each person has one key.
        /// </summary>
        public static int People(string region, string town)
        {
            LastNew = LastChildren = LastMs = 0;
            // Reason: the town the player stands in is counted by the arrival census, with its real building list.
            if (!NpcMindsConfig.Settings.SocietySim || Here(region, town))
                return 0;
            tried.Add(region + "|" + town);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                DFLocation location;
                DFBlock[] blocks = NpcLookLayout.BlocksOf(region, town, out location);
                if (blocks == null || !location.Loaded)
                    return 0;
                Count(region, town, location, blocks);
                if (LastNew > 0)
                {
                    foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
                        if (p != null && (p.Role == "Child" || NpcLifeStage.IsChild(p)))
                            NpcChildMind.Settle(p);
                    // Reason: the same step as on arrival - the people of one house are that house's family.
                    NpcFoundingKin.Link(region, town);
                    NpcProfileStore.MarkDirty();
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds towns ahead, " + town + ": " + ex.Message);
            }
            finally
            {
                // Reason: a whole town's layout is big; only the town the player is in needs it kept.
                NpcLookLayout.Forget(region, town);
            }
            LastMs = (int)watch.ElapsedMilliseconds;
            if (LastNew > 0)
            {
                TownsDone++;
                PeopleDone += LastNew;
                Debug.Log("NPC Minds towns ahead: " + town + " (" + region + ") has its people before the player arrives: " +
                          LastNew + " people, " + LastChildren + " of them children, " + LastMs + " ms.");
            }
            return LastNew;
        }

        static void Count(string region, string town, DFLocation location, DFBlock[] blocks)
        {
            var known = new HashSet<string>();
            // Reason: someone who moved away or died keeps their key with "|past" behind it; they are not made twice.
            var gone = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || p.Key == null)
                    continue;
                known.Add(p.Key);
                int cut = p.Key.IndexOf("|past", System.StringComparison.Ordinal);
                if (cut > 0)
                    gone.Add(p.Key.Substring(0, cut));
            }
            // Reason: a person is named from the name list of the town's own region, as the standing figure is.
            int regionIndex = location.RegionIndex;
            var bank = regionIndex >= 0 && regionIndex < MapsFile.RegionRaces.Length
                ? (DaggerfallWorkshop.Game.Utility.NameHelper.BankTypes)MapsFile.RegionRaces[regionIndex]
                : DaggerfallWorkshop.Game.Utility.NameHelper.BankTypes.Breton;
            string townShown = TextManager.Instance.GetLocalizedLocationName(location.MapTableData.MapId, location.Name);
            string regionShown = TextManager.Instance.GetLocalizedRegionName(regionIndex);
            int width = location.Exterior.ExteriorData.Width, height = location.Exterior.ExteriorData.Height;
            // Reason: the same order as on arrival - first the children, then the grown people.
            for (int pass = 0; pass < 2; pass++)
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int at = y * width + x;
                        if (at >= blocks.Length || blocks[at].RmbBlock.SubRecords == null)
                            continue;
#if DFU_CORE_NPC
                        BuildingSummary[] buildings = RMBLayout.GetBuildingData(blocks[at], x, y);
#else
                        BuildingSummary[] buildings = RMBLayout.GetBuildingData(ref blocks[at], x, y);
#endif
                        foreach (BuildingSummary b in buildings)
                            Building(region, town, location, b, pass == 0, known, gone, bank, townShown, regionShown);
                    }
        }

        static void Building(string region, string town, DFLocation location, BuildingSummary b, bool children, HashSet<string> known,
                             HashSet<string> gone, DaggerfallWorkshop.Game.Utility.NameHelper.BankTypes bank, string townShown, string regionShown)
        {
            // Reason: the game takes the people out of a house the player owns.
            if (PlayerOwns(location, b.buildingKey))
                return;
            DFLocation unused;
            DFBlock.RmbBlockPeopleRecord[] people = NpcLookLayout.PeopleOf(region, town, b.buildingKey, out unused);
            if (people == null || people.Length == 0)
                return;
            bool house = b.BuildingType.ToString().StartsWith("House");
            string place = children ? "" : PlaceName(b, townShown, regionShown);
            foreach (DFBlock.RmbBlockPeopleRecord o in people)
            {
                if (NpcTownChildren.IsChild(o) != children || NpcTownCensus.StoryPerson(o.FactionID))
                    continue;
                int seed;
                string key = NpcTownChildren.KeyOf(region, town, b.buildingKey, o, location.LocationIndex, out seed);
                if (known.Contains(key) || gone.Contains(key))
                    continue;
                NpcProfile made = children
                    ? NpcTownChildren.Make(region, town, b, o, key, seed, bank)
                    : NpcTownCensus.Make(region, town, b, o, key, seed, bank, place, house);
                if (made == null)
                    continue;
                known.Add(key);
                LastNew++;
                if (children)
                    LastChildren++;
            }
        }

        static bool PlayerOwns(DFLocation location, int buildingKey)
        {
            HouseData_v1[] houses = DaggerfallBankManager.Houses;
            int r = location.RegionIndex;
            if (houses == null || r < 0 || r >= houses.Length || houses[r] == null)
                return false;
            return houses[r].buildingKey == buildingKey && houses[r].mapID == location.MapTableData.MapId;
        }

        /// <summary>The name the game gives this building, as the talk list of the town shows it.</summary>
        static string PlaceName(BuildingSummary b, string townShown, string regionShown)
        {
            string name = "";
            try
            {
                name = BuildingNames.GetName(b.NameSeed, b.BuildingType, b.FactionId, townShown, regionShown);
            }
            catch (System.Exception)
            {
                name = "";
            }
            return string.IsNullOrEmpty(name) ? b.BuildingType.ToString() : name;
        }

        public static string Status()
        {
            return "towns given people ahead this session=" + TownsDone + " people=" + PeopleDone + " waiting=" + queue.Count;
        }

        /// <summary>Plans only: which near towns would get their people. Changes nothing.</summary>
        public static string Test()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.PlayerGPS == null)
                return "towns ahead: no game";
            DFPosition at = game.PlayerGPS.CurrentMapPixel;
            List<NpcWorldMap.Town> near = NpcWorldMap.Around(at.X, at.Y, Reach);
            List<NpcWorldMap.Town> open = Plan(at.X, at.Y);
            var names = new List<string>();
            foreach (NpcWorldMap.Town t in open)
                names.Add(t.Name + "(" + t.Distance + ")");
            return "towns ahead: reach=" + Reach + " near=" + near.Count + " without people=" + open.Count +
                   (names.Count > 0 ? " [" + string.Join(", ", names.ToArray()) + "]" : "");
        }
    }
}
