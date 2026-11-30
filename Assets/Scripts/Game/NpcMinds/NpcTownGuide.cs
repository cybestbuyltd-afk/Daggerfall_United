// NPC Minds - real directions: the NPC knows the actual taverns, temples, guilds and shops of this town,
// with their true names and compass direction from where you stand, and can mark one on your map.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTownGuide
    {
        const int MaxPlaces = 14;

        // Building type and how many of that kind to list (nearest-first is not known, so the first ones found)
        static readonly DFLocation.BuildingTypes[] Kinds =
        {
            DFLocation.BuildingTypes.Tavern, DFLocation.BuildingTypes.Temple, DFLocation.BuildingTypes.GuildHall,
            DFLocation.BuildingTypes.Bank, DFLocation.BuildingTypes.Alchemist, DFLocation.BuildingTypes.Armorer,
            DFLocation.BuildingTypes.WeaponSmith, DFLocation.BuildingTypes.GeneralStore, DFLocation.BuildingTypes.ClothingStore,
            DFLocation.BuildingTypes.Bookseller, DFLocation.BuildingTypes.GemStore, DFLocation.BuildingTypes.PawnShop,
            DFLocation.BuildingTypes.Library, DFLocation.BuildingTypes.Palace,
        };
        static readonly int[] PerKind = { 2, 2, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };

        static readonly List<KeyValuePair<string, int>> lastPlaces = new List<KeyValuePair<string, int>>();
        static readonly List<KeyValuePair<string, int>> lastTaverns = new List<KeyValuePair<string, int>>();

        /// <summary>The tavern from the last list whose name appears in the text (what the NPC or player said), or 0.</summary>
        public static int TavernNamed(string text, out string name)
        {
            name = null;
            if (string.IsNullOrEmpty(text))
                return 0;
            string t = text.ToLowerInvariant();
            foreach (KeyValuePair<string, int> place in lastTaverns)
                if (t.Contains(place.Key.ToLowerInvariant()))
                {
                    name = place.Key;
                    return place.Value;
                }
            return 0;
        }

        /// <summary>
        /// The real building in the current town named in the text ("The Toad and Goat"), or else the first of the kind
        /// it mentions ("the tavern", "the temple"). Returns its building key, or 0.
        /// </summary>
        public static int FindPlace(string text, out string name)
        {
            return FindPlace(text, out name, true);
        }

        /// <summary>As FindPlace; without kindToo only a building named by its own name counts, not "the tavern".</summary>
        static int FindPlace(string text, out string name, bool kindToo)
        {
            name = null;
            if (string.IsNullOrEmpty(text) || !GameManager.Instance.PlayerGPS.CurrentLocation.Loaded)
                return 0;
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return 0;
            string t = text.ToLowerInvariant();
            int firstOfKind = 0, best = 0, bestAt = int.MaxValue, loose = 0;
            string firstName = null, looseName = null;
            // Reason: "meet at the Toad and Goat after the Fighters Guild" means the place named first.
            for (int k = 0; k < Kinds.Length; k++)
            {
                bool kindNamed = t.Contains(KindWord(Kinds[k])) || (Kinds[k] == DFLocation.BuildingTypes.Tavern && (t.Contains(" inn") || t.Contains("tavern")));
                foreach (BuildingSummary b in dir.GetBuildingsOfType(Kinds[k]))
                {
                    string n, way;
                    if (!Lookup(b.buildingKey, out n, out way))
                        continue;
                    string ln = n.ToLowerInvariant();
                    int at = t.IndexOf(ln.StartsWith("the ") ? ln.Substring(4) : ln, System.StringComparison.Ordinal);
                    if (at >= 0 && at < bestAt)
                    {
                        bestAt = at;
                        best = b.buildingKey;
                        name = n;
                    }
                    else if (at < 0 && loose == 0 && Loosely(ln, t))
                    {
                        loose = b.buildingKey;
                        looseName = n;
                    }
                    if (kindNamed && firstOfKind == 0)
                    {
                        firstOfKind = b.buildingKey;
                        firstName = n;
                    }
                }
            }
            if (best != 0)
                return best;
            if (loose != 0)
            {
                name = looseName;
                return loose;
            }
            name = kindToo ? firstName : null;
            return kindToo ? firstOfKind : 0;
        }

        /// <summary>Every main word of the name is in the text, give or take an ending ("fighter guild" = The Fighters Guild).</summary>
        static bool Loosely(string lowerName, string text)
        {
            int words = 0;
            foreach (string w in lowerName.Split(' ', '\''))
            {
                if (w.Length < 4 || w == "the" || w == "and")
                    continue;
                if (!text.Contains(w.Length >= 6 ? w.Substring(0, w.Length - 1) : w))
                    return false;
                words++;
            }
            return words >= 2;
        }

        /// <summary>Real places of the current town for the story director ("The Toad and Goat (tavern)").</summary>
        public static List<string> PlaceNames(int max)
        {
            var result = new List<string>();
            if (!GameManager.Instance.PlayerGPS.CurrentLocation.Loaded)
                return result;
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return result;
            for (int k = 0; k < Kinds.Length && result.Count < max; k++)
            {
                int taken = 0;
                foreach (BuildingSummary b in dir.GetBuildingsOfType(Kinds[k]))
                {
                    string n, way;
                    if (taken >= PerKind[k] || result.Count >= max || !Lookup(b.buildingKey, out n, out way))
                        continue;
                    result.Add(n + " (" + KindWord(Kinds[k]) + ")");
                    taken++;
                }
            }
            return result;
        }

        /// <summary>Prompt lines listing real places of the town the player stands in.</summary>
        public const string Header = "you know well (true names";

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            lastPlaces.Clear();
            lastTaverns.Clear();
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerGPS.CurrentLocation.Name != p.Town || gm.PlayerEnterExit.IsPlayerInsideDungeon)
                return;
            BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return;
            var lines = new List<string>();
            for (int k = 0; k < Kinds.Length && lines.Count < MaxPlaces; k++)
            {
                int taken = 0;
                foreach (BuildingSummary b in dir.GetBuildingsOfType(Kinds[k]))
                {
                    if (taken >= PerKind[k] || lines.Count >= MaxPlaces)
                        break;
                    string name, way;
                    if (!Lookup(b.buildingKey, out name, out way))
                        continue;
                    lastPlaces.Add(new KeyValuePair<string, int>(name, b.buildingKey));
                    if (Kinds[k] == DFLocation.BuildingTypes.Tavern)
                        lastTaverns.Add(new KeyValuePair<string, int>(name, b.buildingKey));
                    lines.Add(name + " (" + KindWord(Kinds[k]) + ", " + way + ")");
                    taken++;
                }
            }
            if (lines.Count == 0)
                return;
            sb.Append("Places in ").Append(p.Town).Append(' ').Append(Header).Append("; direction from where you both stand):\n");
            foreach (string l in lines)
                sb.Append("- ").Append(l).Append('\n');
            sb.Append("When the player asks the way, use these real names and directions (never invent a place), and set show_way to the exact name: you CAN mark it on their map, and a guide marker shows them the way.\n");
            sb.Append("This town has no guard tower, watch house or barracks to visit: the city watch patrols the streets. Never send the player to find the guards in a building. To tell the watch about someone, say you (or they) will tell the next patrol.\n");
        }

        // Reason: "mark it on my map" often follows a reply that named the place without setting show_way.
        static readonly System.Text.RegularExpressions.Regex AsksWay = new System.Text.RegularExpressions.Regex(
            @"\b(mark|map|where\s+(is|are|can|do|would)|way\s+to|how\s+do\s+i\s+(get|find)|show\s+me\s+(the\s+way|where|how\s+to\s+(get|find))|take\s+me|lead\s+me)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex FollowUp = new System.Text.RegularExpressions.Regex(
            @"\b(mark|map|show\s+me|take\s+me|lead\s+me|(get|find)\s+(it|there))\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Marks a town building the NPC named while claiming to mark the map (temple, guild, tavern…).</summary>
        public static string ClaimedMark(string say)
        {
            string name;
            int key = FindPlace(say, out name);
            // #region agent log
            NpcHandover.Dbg("H187", "town claimed mark", "{\"place\":" + NpcHandover.Q(name) + ",\"key\":" + key + "}");
            // #endregion
            return key != 0 ? Mark(key, name) : "";
        }

        /// <summary>Marks the place the NPC pointed out and starts the guide marker. Returns a line for the player, or empty.</summary>
        public static string Apply(NpcProfile p, NpcReply r, string playerLine)
        {
            if (!string.IsNullOrEmpty(r.ShowWay))
            {
                string wanted = r.ShowWay.Trim().ToLowerInvariant();
                foreach (KeyValuePair<string, int> place in lastPlaces)
                {
                    string n = place.Key.ToLowerInvariant();
                    if (n == wanted || n.Contains(wanted) || wanted.Contains(n))
                        return Mark(place.Value, place.Key);
                }
            }
            if (string.IsNullOrEmpty(playerLine))
                return "";
            bool asks = NpcMeaning.Judged ? NpcMeaning.Now.Player == NpcMeaning.AskWay : AsksWay.IsMatch(playerLine);
            // #region agent log
            NpcHandover.Dbg("H49", "town way asked", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"meant\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                ",\"asks\":" + NpcHandover.B(asks) + "}");
            // #endregion
            // Reason: "a drink at the tavern at noon" is judged ask_way too - the meeting or outing marks that place itself,
            // and a second "is marked on your map" line came before it.
            if (!asks || r.Action == NpcPartnerBody.GoTavern || r.Action == NpcPartnerBody.GoHome ||
                r.Action == NpcDates.MeetTavern || r.Action == NpcDates.MeetHome)
                return "";
            string name;
            // Reason: the building the player asked for comes first - the reply may name another one in passing.
            int key = FindPlace(playerLine, out name);
            if (key == 0)
                key = FindPlace(r.Say, out name);
            if (key == 0)
                key = FindPlace(playerLine, out name);
            // Reason: a place from earlier talk only for a follow-up like "mark it on my map" - never for a new question.
            if (key == 0 && p.Chat != null && p.Chat.Count > 2 && FollowUp.IsMatch(playerLine))
            {
                int from = Mathf.Max(0, p.Chat.Count - 6);
                key = FindPlace(string.Join(" ", p.Chat.GetRange(from, p.Chat.Count - 2 - from).ToArray()), out name);
            }
            return key != 0 ? Mark(key, name) : "";
        }

        /// <summary>
        /// For the AI: the true way to a real building the player names, or to the kind they ask the way to ("where is the
        /// tavern"), so it never guesses. Empty when none comes up.
        /// </summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (string.IsNullOrEmpty(playerLine) || GameManager.Instance.PlayerEnterExit.IsPlayerInsideDungeon)
                return "";
            // Reason: a real name is a fact whatever the phrasing; only the bare kind ("the temple") needs the asking words.
            string name, n, way;
            int key = FindPlace(playerLine, out name, AsksWay.IsMatch(playerLine));
            if (key == 0 || !Lookup(key, out n, out way))
                return "";
            return "\n(The truth the game knows: " + n + " is " + way + " of here. You know this town - if they want the way there, tell them in your own words " +
                   "and set show_way to \"" + n + "\": it gets marked on their map. Never say you do not know it.)";
        }

        static string Mark(int key, string name)
        {
            NpcWaypoint.Set(key, name);
            return "(" + name + " is marked on your map - follow the marker.)";
        }

        static bool Lookup(int key, out string name, out string way)
        {
            name = way = null;
            try
            {
                TalkManager tm = GameManager.Instance.TalkManager;
                name = tm.GetBuildingNameForBuildingKey(key);
                way = tm.GetBuildingCompassDirection(key);
            }
            catch (System.Exception)
            {
                // Reason: the vanilla building list can lag a moment behind a town change; skip until it catches up.
                return false;
            }
            if (string.IsNullOrEmpty(name))
                return false;
            if (string.IsNullOrEmpty(way))
                way = "nearby";
            else if (way != TextManager.Instance.GetLocalizedText("thisPlace"))
                way = "to the " + way;
            return true;
        }

        /// <summary>The kind of a building of the current town ("tavern", "temple"), or "" - lets a habit find the same kind of place elsewhere.</summary>
        public static string KindOf(int buildingKey)
        {
            BuildingSummary b;
            BuildingDirectory dir = buildingKey != 0 ? GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory() : null;
            return dir != null && dir.GetBuildingSummary(buildingKey, out b) ? KindWord(b.BuildingType) : "";
        }

        static string KindWord(DFLocation.BuildingTypes t)
        {
            switch (t)
            {
                case DFLocation.BuildingTypes.GuildHall: return "guild hall";
                case DFLocation.BuildingTypes.WeaponSmith: return "weaponsmith";
                case DFLocation.BuildingTypes.GeneralStore: return "general store";
                case DFLocation.BuildingTypes.ClothingStore: return "clothier";
                case DFLocation.BuildingTypes.GemStore: return "jeweller";
                case DFLocation.BuildingTypes.PawnShop: return "pawnshop";
                default: return t.ToString().ToLowerInvariant();
            }
        }
    }
}
