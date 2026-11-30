// NPC Minds - only real places. Every AI request gets the true names of the provinces of the Iliac Bay, the towns
// and cities of the current province, the dungeons nearby and the buildings of the town, and every reply is checked:
// a made-up dungeon, town or province ("the Tomb of Garelaus") is swapped for a real one before anyone reads it.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FullSerializer;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcRealWorld
    {
        const int MaxTowns = 12;
        const int MaxDungeons = 6;

        static readonly HashSet<string> allPlaces = new HashSet<string>();   // every location name in the game, lower case
        static readonly HashSet<string> regions = new HashSet<string>();
        static readonly List<string> regionList = new List<string>();
        static string cacheKey;
        static string cachedBlock = "", cachedHead = "", cachedOutside = "", cachedBuildings = "";
        static string nearestDungeon;
        static string nearestTown;

        static readonly Regex DungeonLike = new Regex(
            @"\b(?:[Tt]he\s+)?(?:Tomb|Crypts?|Caves?|Cavern|Caverns|Ruins|Tower|Keep|Castle|Fortress|Fort|Mines?|Lair|Den|Barrow|Barrows|Halls?|Sanctum|Grotto|Catacombs|Labyrinth|Citadel|Dungeon|Temple|Shrine|Stronghold|Hold|Pit|Depths|Vaults?)\s+of\s+(?:the\s+)?[A-Z][\w']+(?:[ -][A-Z][\w']+)?",
            RegexOptions.Compiled);
        static readonly Regex TownLike = new Regex(
            @"\b(?:city|town|village|hamlet|port)\s+of\s+([A-Z][\w']+(?:[ -][A-Z][\w']+)?)", RegexOptions.Compiled);
        static readonly Regex RegionLike = new Regex(
            @"\b(?:kingdom|province|realm|region|lands?|duchy|county|barony)\s+of\s+([A-Z][\w']+(?:[ -][A-Z][\w']+)?)", RegexOptions.Compiled);

        /// <summary>Adds the real-world block to the first system message of a request.</summary>
        public static List<string[]> WithWorld(List<string[]> messages)
        {
            if (messages == null || messages.Count == 0 || messages[0][0] != "system")
                return messages;
            string block = Block();
            if (block.Length == 0)
                return messages;
            // Reason: a talk prompt already lists the nearby towns and dungeons and the town's buildings with directions;
            // sending the same names again only costs tokens.
            string sys = messages[0][1];
            bool hasOutside = sys.Contains(NpcWorldPlaces.Header);
            bool hasTown = sys.Contains(NpcTownGuide.Header);
            if (hasOutside || hasTown)
                block = cachedHead + (hasOutside ? "" : cachedOutside) + (hasTown ? "" : cachedBuildings);
            var copy = new List<string[]>(messages);
            copy[0] = new[] { "system", messages[0][1] + "\n\n" + block };
            return copy;
        }

        /// <summary>The real names of the world around the player (cached until the player moves to another place).</summary>
        public static string Block()
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null)
                return "";
            var pixel = gps.CurrentMapPixel;
            string key = gps.CurrentRegionIndex + "|" + pixel.X + "|" + pixel.Y + "|" + (gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "");
            if (key == cacheKey)
                return cachedBlock;
            cacheKey = key;
            LoadNames();

            var sb = new StringBuilder();
            sb.Append("REAL WORLD - every place you name must be one of these real names (or a building of this town). ")
              .Append("Never invent a province, kingdom, city, town, village, dungeon, ruin, temple, tavern, shop or any other place. ")
              .Append("If you need a place that is not listed, speak of it vaguely (\"a cave in the hills\", \"a shop by the market\") without a name. ")
              .Append("Any meeting, hand-over or place to wait is INSIDE a real building of this town named in these instructions (a tavern, shop, guild or someone's house) - ")
              .Append("never a well, fountain, square, bridge, alley, gate or 'usual spot': the player cannot find those.\n");
            sb.Append("You are in the province of ").Append(gps.CurrentRegionName);
            if (gps.CurrentLocation.Loaded)
                sb.Append(", at ").Append(gps.CurrentLocation.Name);
            sb.Append(".\n");
            if (regionList.Count > 0)
                sb.Append("Provinces of the Iliac Bay: ").Append(string.Join(", ", regionList.ToArray())).Append(".\n");
            cachedHead = sb.ToString();
            sb.Length = 0;

            List<NpcWorldPlaces.Place> towns = NpcWorldPlaces.Nearest(false, MaxTowns);
            nearestTown = towns.Count > 0 ? towns[0].Name : null;
            if (towns.Count > 0)
                sb.Append("Towns and cities of ").Append(gps.CurrentRegionName).Append(" nearest first: ").Append(Names(towns)).Append(".\n");
            List<NpcWorldPlaces.Place> dungeons = NpcWorldPlaces.Nearest(true, MaxDungeons);
            nearestDungeon = dungeons.Count > 0 ? dungeons[0].Name : null;
            if (dungeons.Count > 0)
                sb.Append("Dungeons, ruins and graveyards nearby: ").Append(Names(dungeons)).Append(".\n");
            cachedOutside = sb.ToString();
            sb.Length = 0;
            if (gps.CurrentLocation.Loaded && !gm.PlayerEnterExit.IsPlayerInsideDungeon)
            {
                List<string> buildings = NpcTownGuide.PlaceNames(16);
                if (buildings.Count > 0)
                    sb.Append("Buildings of ").Append(gps.CurrentLocation.Name).Append(": ").Append(string.Join(", ", buildings.ToArray())).Append(".\n");
            }
            cachedBuildings = sb.ToString();
            cachedBlock = cachedHead + cachedOutside + cachedBuildings;
            return cachedBlock;
        }

        static string Names(List<NpcWorldPlaces.Place> places)
        {
            var parts = new List<string>();
            foreach (NpcWorldPlaces.Place p in places)
                parts.Add(p.Name + " (" + p.Kind + ", " + p.Way.Replace("to the ", "") + ")");
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>Every location and province name of the game, read once.</summary>
        static void LoadNames()
        {
            if (regions.Count > 0)
                return;
            try
            {
                MapsFile maps = DaggerfallUnity.Instance.ContentReader.MapFileReader;
                for (int i = 0; i < maps.RegionCount && i < MapsFile.RegionNames.Length; i++)
                {
                    DFRegion region = maps.GetRegion(i);
                    if (region.LocationCount == 0 || region.MapNames == null)
                        continue;
                    string name = MapsFile.RegionNames[i];
                    if (!regions.Contains(name.ToLowerInvariant()))
                    {
                        regions.Add(name.ToLowerInvariant());
                        regionList.Add(name);
                    }
                    foreach (string n in region.MapNames)
                        if (!string.IsNullOrEmpty(n))
                            allPlaces.Add(n.ToLowerInvariant());
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds real world: " + ex.Message);
            }
        }

        /// <summary>
        /// Swaps made-up places in an AI reply for real ones: an invented dungeon becomes the nearest real dungeon,
        /// an invented town the nearest real town, an invented province the one the player is in.
        /// </summary>
        public static string Fix(string text)
        {
            if (string.IsNullOrEmpty(text) || allPlaces.Count == 0)
                return text;
            string region = GameManager.Instance.PlayerGPS.CurrentRegionName;
            text = DungeonLike.Replace(text, m => Real(m.Value) || nearestDungeon == null ? m.Value : SameCase(m.Value, nearestDungeon));
            text = TownLike.Replace(text, m => Real(m.Groups[1].Value) || IsRegion(m.Groups[1].Value) || nearestTown == null
                ? m.Value : m.Value.Substring(0, m.Groups[1].Index - m.Index) + nearestTown);
            text = RegionLike.Replace(text, m => IsRegion(m.Groups[1].Value) || Real(m.Groups[1].Value) || string.IsNullOrEmpty(region)
                ? m.Value : m.Value.Substring(0, m.Groups[1].Index - m.Index) + region);
            // #region agent log
            Match spot = Regex.Match(text, @"\b(by|at|near|beside)\s+the\s+(old\s+|town\s+|stone\s+|usual\s+)?(well|fountain|statue|square|bridge|alley|gate|spot)\b", RegexOptions.IgnoreCase);
            if (spot.Success) NpcHandover.Dbg("H36", "invented meeting spot", "{\"spot\":" + NpcHandover.Q(spot.Value) + "}");
            // #endregion
            return text;
        }

        // Reason: mid-sentence "the Tomb of X" must not become "The Crypt of Y".
        static string SameCase(string original, string real)
        {
            if (original.StartsWith("the ") && real.StartsWith("The "))
                return "the " + real.Substring(4);
            return real;
        }

        static bool Real(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            if (allPlaces.Contains(n) || (n.StartsWith("the ") && allPlaces.Contains(n.Substring(4))) || allPlaces.Contains("the " + n))
                return true;
            // Reason: the town's own buildings are real too ("the Temple of Arkay" can be a real temple here).
            foreach (string b in NpcTownGuide.PlaceNames(40))
                if (b.ToLowerInvariant().StartsWith(n) || b.ToLowerInvariant().Contains(n.StartsWith("the ") ? n.Substring(4) : n))
                    return true;
            return IsDivineTemple(n);
        }

        static bool IsRegion(string name)
        {
            return regions.Contains(name.Trim().ToLowerInvariant());
        }

        // Reason: "Temple of Arkay" names the faith, not a made-up building.
        static readonly string[] Divines = { "akatosh", "arkay", "dibella", "julianos", "kynareth", "mara", "stendarr", "zenithar", "the nine", "the eight", "divines" };

        static bool IsDivineTemple(string lowerName)
        {
            if (!lowerName.Contains("temple") && !lowerName.Contains("shrine"))
                return false;
            foreach (string d in Divines)
                if (lowerName.EndsWith(d))
                    return true;
            return false;
        }

        public static void Reset()
        {
            cacheKey = null;
            cachedBlock = "";
        }
    }
}
