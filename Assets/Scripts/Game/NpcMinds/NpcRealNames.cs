// NPC Minds - every name an NPC says is a real one. Before a reply reaches the player each name in it is checked
// against the world: the towns and dungeons of the Iliac Bay, the factions (gods, guilds, nobles), the buildings of
// this town and the people the mod knows. A made-up place is swapped for a real one in the text itself; a made-up
// townsperson is made real (a profile with a home); a made-up noble, who cannot be made real, takes the sentence with them.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcRealNames
    {
        // Reason: case-sensitive on purpose - a capital after "from / in / near" names a place ("from Eastwick").
        // Reason: "to" and "of" only count after place words ("went to X", "the town of X") - "I spoke to Harlen" names a person.
        static readonly Regex PlaceRef = new Regex(
            @"\b(from|in|near|towards?|beyond|outside|past|(?:[Tt]own|[Vv]illage|[Cc]ity|[Hh]amlet|[Rr]uins|[Cc]astle|[Kk]eep|[Cc]aves?|[Cc]rypt|[Mm]ines?|[Tt]ower|[Ff]ort|[Ll]ands?|[Rr]ealm|[Kk]ingdom)\s+of|" +
            @"(?:go|goes|going|went|gone|travel\w*|journey\w*|road|way|ride|rode|sail\w*|headed|bound|moved|fled|came|come)\s+(?:to|for|from))\s+(the\s+)?" +
            @"((?:[A-Z][a-z'\-]+)(?:\s+(?:of\s+|the\s+)?[A-Z][a-z'\-]+)*)");

        static readonly HashSet<string> StartWords = new HashSet<string>
        {
            "Perhaps", "Maybe", "Ask", "Tell", "Visit", "Seek", "Find", "Beware", "Yes", "Well", "Indeed", "Aye", "Greetings",
            "Thank", "Thanks", "Speak", "Talk", "Some", "Many", "Most", "Every", "Each", "Few", "Rumor", "Rumour", "Rumors",
            "Rumours", "Word", "Folks", "People", "Old", "Young", "Little", "Poor", "Good", "Dear", "Brother", "Sister", "Father",
            "Mother", "Uncle", "Aunt", "Mister", "Only", "Even", "Still", "Then", "There", "Here", "When", "While", "After",
            "Before", "Since", "Ever", "Never", "Also", "Just", "Watch", "Mind", "Keep", "Stay", "Come", "Go", "Head", "Follow",
        };
        static readonly Regex FullName = new Regex(@"\b([A-Z][a-z]{2,})\s+([A-Z][a-z]{3,})\b");
        // Reason: overlapping pairs, so "Perhaps Harlen Dask" still yields "Harlen Dask" after the plain word is skipped.
        static readonly Regex NamePairs = new Regex(@"\b(?=([A-Z][a-z]{2,})\s+([A-Z][a-z]{3,})\b)");
        static readonly Regex DungeonWords = new Regex(
            @"\b(caves?|caverns?|crypts?|tombs?|mines?|ruins?|dungeons?|strongholds?|keeps?|castles?|towers?|nests?|graveyards?|cemetery|lairs?|dens?|forts?|fortress)\b",
            RegexOptions.IgnoreCase);

        static readonly HashSet<string> Titles = new HashSet<string>
        {
            "Lady", "Lord", "Sir", "King", "Queen", "Baron", "Baroness", "Count", "Countess", "Duke", "Duchess",
            "Prince", "Princess", "Emperor", "Empress", "Captain", "Master", "Mistress", "Archmage", "Lady's",
        };

        // Reason: words that are real in the Elder Scrolls but in no map or faction list - provinces, days, months, races, lore.
        static readonly string[] Lore =
        {
            "tamriel", "nirn", "iliac", "bay", "high", "rock", "hammerfell", "skyrim", "morrowind", "cyrodiil", "valenwood",
            "elsweyr", "summerset", "black", "marsh", "oblivion", "aetherius", "mundus", "empire", "imperial", "septim", "uriel",
            "tiber", "blades", "underking", "mantella", "numidium", "totem", "lysandus", "gothryd", "mynisera", "eadwyre",
            "breton", "bretons", "redguard", "redguards", "nord", "nords", "khajiit", "argonian", "argonians", "dunmer", "altmer",
            "bosmer", "orc", "orcs", "orsimer", "dark", "elf", "elves", "wood", "daedra", "daedric", "dwemer", "dwarven", "aedra",
            "morndas", "tirdas", "middas", "turdas", "fredas", "loredas", "sundas", "morning", "star", "sun's", "dawn", "first",
            "seed", "rain's", "hand", "second", "midyear", "height", "last", "hearthfire", "frostfall", "dusk", "evening",
            "guild", "guilds", "temple", "order", "brotherhood", "thieves", "mages", "fighters", "knights", "the", "of", "and",
        };

        static HashSet<string> world;

        /// <summary>"Giant Rats", "Grizzly Bear": a real Daggerfall creature, not a person or a place (the creature checks judge it).</summary>
        static bool IsCreature(string name)
        {
            MobileTypes type; string label; int count;
            return NpcSightings.Creature(name, out type, out label, out count);
        }

        /// <summary>The sentence with every name made real, or null when it names someone who cannot be made real.</summary>
        public static string Fix(NpcProfile p, string s)
        {
            if (string.IsNullOrEmpty(s) || p == null)
                return s;
            // Reason: the place in a guild task ("Go over to The Greencroft Residence") is the game's own word, not a made-up name.
            if (NpcOfficeQuests.Quotes(p, s))
                return s;
            HashSet<string> known = Known(p);
            foreach (Match m in PlaceRef.Matches(s))
            {
                string name = m.Groups[3].Value;
                // Reason: "in Perhaps"-style hits come from a capital after a comma or a quote - plain words, not places.
                if (name.Split(' ').Length == 1 && StartWords.Contains(name))
                    continue;
                if (IsKnown(name, known) || NpcMaterials.IsItemName(name) || IsCreature(name) || Sells(p, name) || FullName.IsMatch(name) && !DungeonWords.IsMatch(s))
                    continue;
                if (NpcMindsConfig.Settings.StrictTruth)
                    return null;
                string real = RealPlaceFor(s);
                if (real == null)
                    return null;
                s = s.Replace(name, real);
                AddWords(known, real);
            }
            foreach (Match m in NamePairs.Matches(s))
            {
                string first = m.Groups[1].Value, last = m.Groups[2].Value, full = first + " " + last;
                if (IsKnown(full, known))
                    continue;
                if (StartWords.Contains(first))
                    continue;
                // Reason: "Red Rose", "Root Tendrils", "Green Berries" are real things the NPC was told to ask for - not people.
                if (NpcMaterials.IsItemName(full) || IsCreature(full) || Sells(p, full))
                    continue;
                if (Titles.Contains(first))
                {
                    // Reason: a noble cannot be conjured up in town; one the world does not know was made up.
                    if (!known.Contains(last.ToLowerInvariant()))
                        return null;
                    continue;
                }
                if (known.Contains(first.ToLowerInvariant()) && known.Contains(last.ToLowerInvariant()))
                    continue;
                // Reason: "Harlen Garden" - one real word next to a made-up one is a place or a thing, not a new person to create.
                if (known.Contains(last.ToLowerInvariant()))
                    continue;
                // Strict truth: a person the world does not know is never created - the sentence naming them is cut.
                if (NpcMindsConfig.Settings.StrictTruth || NpcNamedPeople.Ensure(p.Region, p.Town, full, s) == null)
                    return null;
                AddWords(known, full);
            }
            return s;
        }

        /// <summary>A real place for a made-up one: the nearest real dungeon of the kind the sentence speaks of, else the nearest real town.</summary>
        static string RealPlaceFor(string s)
        {
            if (DungeonWords.IsMatch(s))
            {
                NpcWorldPlaces.Place d = NpcWorldPlaces.ByKind(s);
                if (d == null)
                {
                    List<NpcWorldPlaces.Place> any = NpcWorldPlaces.Nearest(true, 1);
                    d = any.Count > 0 ? any[0] : null;
                }
                return d != null ? d.Name : null;
            }
            List<NpcWorldPlaces.Place> towns = NpcWorldPlaces.Nearest(false, 1);
            return towns.Count > 0 ? towns[0].Name : null;
        }

        /// <summary>"Dwynnen Surcoat": part of the name of something this NPC really has for sale - an item, not a person.</summary>
        static bool Sells(NpcProfile p, string name)
        {
            string n = name.ToLowerInvariant();
            foreach (string g in p.Goods)
                if ((NpcGoods.NameOf(g) ?? "").ToLowerInvariant().Contains(n))
                    return true;
            return false;
        }

        static bool IsKnown(string phrase, HashSet<string> known)
        {
            foreach (string w in Words(phrase))
                if (!known.Contains(w))
                    return false;
            return true;
        }

        static HashSet<string> cachedKnown;
        static float cachedAt = -100f;
        static int cachedPeople = -1;
        static string cachedTown;

        // Reason: every sentence of every reply is checked; the word set (the whole Iliac Bay) is built once per few seconds,
        // and again at once when someone new is met or the player is in another town.
        static HashSet<string> Known(NpcProfile p)
        {
            GameManager g = GameManager.Instance;
            string town = g.PlayerGPS.CurrentLocation.Loaded ? g.PlayerGPS.CurrentLocation.Name : "";
            int people = NpcProfileStore.Count;
            if (cachedKnown != null && people == cachedPeople && town == cachedTown && Time.realtimeSinceStartup - cachedAt < 5f)
                return cachedKnown;
            cachedKnown = Build();
            cachedAt = Time.realtimeSinceStartup;
            cachedPeople = people;
            cachedTown = town;
            return cachedKnown;
        }

        static HashSet<string> Build()
        {
            var known = new HashSet<string>(World());
            foreach (NpcProfile o in NpcProfileStore.All())
                AddWords(known, o.Name);
            GameManager gm = GameManager.Instance;
            if (gm.PlayerEntity != null)
                AddWords(known, gm.PlayerEntity.Name);
            if (gm.PlayerGPS.CurrentLocation.Loaded)
            {
                AddWords(known, gm.PlayerGPS.CurrentLocation.Name);
                BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
                if (dir != null)
                    foreach (BuildingSummary b in dir.GetBuildingsOfType(DFLocation.BuildingTypes.AllValid))
                    {
                        try { AddWords(known, gm.TalkManager.GetBuildingNameForBuildingKey(b.buildingKey)); }
                        catch (System.Exception) { }
                    }
            }
            return known;
        }

        /// <summary>Every town, dungeon and region of the Iliac Bay and every faction - read once.</summary>
        static HashSet<string> World()
        {
            if (world != null)
                return world;
            var set = new HashSet<string>(Lore);
            try
            {
                MapsFile maps = DaggerfallUnity.Instance.ContentReader.MapFileReader;
                for (int i = 0; i < maps.RegionCount; i++)
                {
                    AddWords(set, maps.GetRegionName(i));
                    DFRegion region = maps.GetRegion(i);
                    if (region.MapNames != null)
                        foreach (string n in region.MapNames)
                            AddWords(set, n);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds names: " + ex.Message);
                return set;
            }
            GameManager gm = GameManager.Instance;
            // Reason: factions load with the character; until then the list is kept but not cached, so it is read again.
            if (gm.PlayerEntity == null || gm.PlayerEntity.FactionData == null || gm.PlayerEntity.FactionData.FactionDict == null ||
                gm.PlayerEntity.FactionData.FactionDict.Count == 0)
                return set;
            foreach (FactionFile.FactionData f in gm.PlayerEntity.FactionData.FactionDict.Values)
                AddWords(set, f.name);
            world = set;
            return world;
        }

        static IEnumerable<string> Words(string text)
        {
            foreach (string w in Regex.Split(text ?? "", @"[^A-Za-z']+"))
            {
                string l = w.Trim('\'').ToLowerInvariant();
                if (l.EndsWith("'s"))
                    l = l.Substring(0, l.Length - 2);
                if (l.Length >= 2)
                    yield return l;
            }
        }

        static void AddWords(HashSet<string> set, string text)
        {
            foreach (string w in Words(text))
                set.Add(w);
        }
    }
}
