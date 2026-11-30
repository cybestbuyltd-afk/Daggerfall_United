// NPC Minds - real places beyond the town walls. NPCs get the true dungeons, graveyards and towns nearest to the
// player (name, kind, direction, distance) so they never make one up, and pointing one out marks it on the travel map.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcWorldPlaces
    {
        const int MaxDungeons = 6;
        const int MaxTowns = 4;

        public class Place
        {
            public string Name;
            public string Kind;
            public string Way;
            public int Distance;   // in map squares
        }

        static readonly List<Place> lastPlaces = new List<Place>();

        static readonly Regex AsksWay = new Regex(
            @"\b(mark|map|where\s+(is|are|can|do|would)|way\s+to|how\s+do\s+i\s+(get|find)|show\s+me\s+(the\s+way|where|how\s+to\s+(get|find))|take\s+me|lead\s+me|direct\s+me)\b",
            RegexOptions.IgnoreCase);

        /// <summary>The nearest real places of the current region, dungeons first, nearest first.</summary>
        public static List<Place> Nearest(bool dungeons, int max)
        {
            var found = new List<Place>();
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null)
                return found;
            DFRegion region = gps.CurrentRegion;
            if (region.MapTable == null || region.MapNames == null)
                return found;
            var here = gps.CurrentMapPixel;
            string current = gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            int count = Mathf.Min(region.MapTable.Length, region.MapNames.Length);
            for (int i = 0; i < count; i++)
            {
                DFRegion.RegionMapTable m = region.MapTable[i];
                string kind = dungeons ? DungeonKind(m) : TownKind(m.LocationType);
                if (kind == null || region.MapNames[i] == current)
                    continue;
                var at = MapsFile.LongitudeLatitudeToMapPixel(m.Longitude, m.Latitude);
                int dx = at.X - here.X, dy = here.Y - at.Y;   // map Y grows southward
                var p = new Place();
                p.Name = region.MapNames[i];
                p.Kind = kind;
                p.Distance = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                p.Way = Compass(dx, dy);
                found.Add(p);
            }
            found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (found.Count > max)
                found.RemoveRange(max, found.Count - max);
            return found;
        }

        /// <summary>Names of the nearest dungeons, for prompts that only need names.</summary>
        public static List<string> NearestDungeonNames(int max)
        {
            var names = new List<string>();
            foreach (Place p in Nearest(true, max))
                names.Add(p.Name);
            return names;
        }

        /// <summary>Prompt lines: the real places around, and how to point one out.</summary>
        public const string Header = "Real places outside this town";

        public static void Describe(StringBuilder sb)
        {
            lastPlaces.Clear();
            lastPlaces.AddRange(Nearest(true, MaxDungeons));
            lastPlaces.AddRange(Nearest(false, MaxTowns));
            if (lastPlaces.Count == 0)
                return;
            sb.Append(Header).Append(" (nearest first - these are the ONLY dungeons, ruins and towns you know of; never invent another name):\n");
            foreach (Place p in lastPlaces)
                sb.Append("- ").Append(p.Name).Append(" (").Append(p.Kind).Append(", ").Append(Far(p.Distance)).Append(' ').Append(p.Way).Append(")\n");
            sb.Append("When you point the player to one of them, use its exact name and true direction, and set show_way to that exact name: it gets marked on their travel map.\n");
        }

        /// <summary>Marks the outside place the NPC named on the travel map. Returns a line for the player, or empty.</summary>
        public static string Apply(NpcProfile p, NpcReply r, string playerLine)
        {
            Place place = Named(r.ShowWay);
            bool asks = !string.IsNullOrEmpty(playerLine) &&
                        (NpcMeaning.Judged ? NpcMeaning.Now.Player == NpcMeaning.AskWay : AsksWay.IsMatch(playerLine));
            // Reason: told of wolves at the farms, the AI set show_way to Eastwick - a town nobody asked about or named -
            // and it was marked on the map. A place is marked only when asked for or pointed out in the NPC's words.
            if (place != null && !asks && Named(r.Say) != place)
            {
                // #region agent log
                NpcHandover.Dbg("H143", "unasked show_way dropped", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"place\":" + NpcHandover.Q(place.Name) + "}");
                // #endregion
                place = null;
            }
            // #region agent log
            if (place == null && !string.IsNullOrEmpty(playerLine))
                NpcHandover.Dbg("H49", "world way asked", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"meant\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                    ",\"asks\":" + NpcHandover.B(asks) + "}");
            // #endregion
            if (place == null && asks)
            {
                string recent = "";
                if (p.Chat != null && p.Chat.Count > 2)
                {
                    int from = Mathf.Max(0, p.Chat.Count - 6);
                    recent = string.Join(" ", p.Chat.GetRange(from, p.Chat.Count - from).ToArray());
                }
                place = Named(r.Say) ?? Named(playerLine) ?? Named(recent);
                // Reason: "the mines", "the caves" are no names - the nearest real place of that kind is meant.
                if (place == null && WorkWords.IsMatch(playerLine))
                    place = NpcWorkplace.Of(p);
                if (place == null)
                    place = ByKind(playerLine) ?? ByKind(r.Say) ?? ByKind(recent);
            }
            return place != null ? Mark(p, place) : "";
        }

        static readonly Regex WorkWords = new Regex(@"\b(where\s+you\s+work|your\s+(work|mine|job|workplace))\b", RegexOptions.IgnoreCase);

        // Reason: plain pairs (word pattern, place kinds) - the kinds are DFU's own dungeon type names, lower case.
        static readonly string[][] Kinds =
        {
            new[] { @"\bmin(e|es|ing)\b", "mine" },
            new[] { @"\b(caves?|caverns?)\b", "natural cave", "volcanic caves" },
            new[] { @"\b(crypts?|tombs?|catacombs?)\b", "crypt" },
            new[] { @"\b(graveyards?|cemetery|cemeteries)\b", "cemetery", "graveyard" },
            new[] { @"\b(ruins?|ruined\s+castle)\b", "ruined castle", "desecrated temple" },
            new[] { @"\bprisons?\b", "prison" },
            new[] { @"\b(covens?|witch(es)?)\b", "coven", "witches' coven" },
            new[] { @"\b(strongholds?|forts?|fortress(es)?)\b", "orc stronghold", "human stronghold", "giant stronghold", "barbarian stronghold" },
            new[] { @"\bvampires?\b", "vampire haunt" },
            new[] { @"\b(lab|laborator(y|ies))\b", "laboratory" },
            new[] { @"\bnests?\b", "harpy nest", "spider nest", "scorpion nest" },
            new[] { @"\b(dragons?|den)\b", "dragon's den" },
        };

        /// <summary>The nearest real place of the kind the text speaks of ("the mines" - the nearest mine), or null.</summary>
        public static Place ByKind(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            foreach (string[] k in Kinds)
                if (Regex.IsMatch(text, k[0], RegexOptions.IgnoreCase))
                {
                    var kinds = new string[k.Length - 1];
                    System.Array.Copy(k, 1, kinds, 0, kinds.Length);
                    Place found = NearestOfKind(kinds);
                    if (found != null)
                        return found;
                }
            return null;
        }

        /// <summary>The nearest real dungeon of one of these kinds in the region, or null.</summary>
        public static Place NearestOfKind(params string[] kinds)
        {
            foreach (Place p in Nearest(true, int.MaxValue))
                if (System.Array.IndexOf(kinds, p.Kind) >= 0)
                    return p;
            return null;
        }

        /// <summary>The real dungeon of this region the text names (any distance), or null.</summary>
        public static Place ByName(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            string t = text.ToLowerInvariant();
            foreach (Place place in Nearest(true, int.MaxValue))
            {
                string n = place.Name.ToLowerInvariant();
                if (t.Contains(n.StartsWith("the ") ? n.Substring(4) : n))
                    return place;
            }
            return null;
        }

        /// <summary>"X is not in town - it is a ..." when the text names a real dungeon of the region, else null.</summary>
        public static string OutsideTown(string text, string town)
        {
            Place place = ByName(text);
            return place == null ? null : place.Name + " is not in " + town + " - it is a " + place.Kind + ", " + Far(place.Distance) + " " + place.Way + ".";
        }

        /// <summary>The NPC said they would mark a place: a real dungeon of the region they named gets marked, else the player hears nothing was.</summary>
        public static string ClaimedMark(NpcProfile p, string say)
        {
            // Reason: "I'll mark Privateer's Hold" was answered with "named no real place" though the hold is real.
            Place place = ByName(say);
            // #region agent log
            NpcHandover.Dbg("H70", "claimed mark", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"place\":" + NpcHandover.Q(place != null ? place.Name : null) + "}");
            // #endregion
            return place != null ? Mark(p, place) : "(Nothing was marked on your map - " + p.Name + " named no real place.)";
        }

        public static string MarkFor(NpcProfile p, Place place)
        {
            return place != null ? Mark(p, place) : "";
        }

        static Place Named(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            string t = text.ToLowerInvariant();
            Place best = null;
            int bestAt = int.MaxValue;
            foreach (Place place in lastPlaces)
            {
                string n = place.Name.ToLowerInvariant();
                int at = t.IndexOf(n.StartsWith("the ") ? n.Substring(4) : n, System.StringComparison.Ordinal);
                if (at < 0 && t.Trim().Length >= 4 && n.Contains(t.Trim()))
                    at = 0;
                if (at >= 0 && at < bestAt)
                {
                    bestAt = at;
                    best = place;
                }
            }
            return best;
        }

        static string Mark(NpcProfile p, Place place)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            try
            {
                gps.DiscoverLocation(gps.CurrentRegionName, place.Name);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds world places: " + ex.Message);
                return "";
            }
            string where = place.Name + " (" + place.Kind + ", " + Far(place.Distance) + " " + place.Way + ")";
            NpcNotes.Add("Directions", place.Name, p.Name + " pointed you to " + where + ".");
            return "(" + where + " is now marked on your travel map.)";
        }

        static string DungeonKind(DFRegion.RegionMapTable m)
        {
            switch (m.LocationType)
            {
                case DFRegion.LocationTypes.DungeonLabyrinth:
                case DFRegion.LocationTypes.DungeonKeep:
                case DFRegion.LocationTypes.DungeonRuin:
                    int t = (int)m.DungeonType;
                    return t >= 0 && t < DFRegion.DungeonTypeNames.Length ? DFRegion.DungeonTypeNames[t].ToLowerInvariant() : "dungeon";
                case DFRegion.LocationTypes.Graveyard:
                    return "graveyard";
                case DFRegion.LocationTypes.Coven:
                    return "witches' coven";
                default:
                    return null;
            }
        }

        static string TownKind(DFRegion.LocationTypes t)
        {
            switch (t)
            {
                case DFRegion.LocationTypes.TownCity: return "city";
                case DFRegion.LocationTypes.TownHamlet: return "town";
                case DFRegion.LocationTypes.TownVillage: return "village";
                default: return null;
            }
        }

        public static string Far(int squares)
        {
            if (squares <= 1) return "just outside town";
            if (squares <= 4) return "a short ride";
            if (squares <= 10) return "a day or two away";
            return "a long journey";
        }

        static string Compass(int dx, int dy)
        {
            if (dx == 0 && dy == 0)
                return "close by";
            float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
            if (angle < 0) angle += 360f;
            string[] dirs = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return "to the " + dirs[Mathf.RoundToInt(angle / 45f) % 8];
        }

        public static void Reset()
        {
            lastPlaces.Clear();
        }
    }
}
