// NPC Minds - people the stories name. The AI invents names as it talks ("my rival is Dunywyr Masterton"); townsfolk
// then gossip about someone nobody could ever meet, and everyone sends the player to a different made-up place.
// A full name that the town really talks about becomes a real townsperson with a real house, found and marked like
// anyone else. This also picks the right person from what the player typed: full name, surname, first name or a typo
// ("dunuwur"), preferring the one the town's stories are about.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcNamedPeople
    {
        static readonly Regex FullName = new Regex(@"\b([A-Z][a-z]{2,})\s+([A-Z][a-z]{3,})\b");

        static readonly HashSet<string> NotFirst = new HashSet<string>
        {
            "The", "Temple", "Mages", "Fighters", "Lord", "Lady", "King", "Queen", "Sir", "Day", "Dark", "Thieves",
            "Order", "House", "Guild", "Saint", "Night", "Daggerfall", "Wayrest", "Sentinel", "Bay", "Iliac",
        };

        /// <summary>The townsperson the text is about (not the speaker); a story-named person is made real first.</summary>
        public static NpcProfile Resolve(NpcProfile speaker, string text)
        {
            if (speaker == null || string.IsNullOrEmpty(text))
                return null;
            string lore = Lore(speaker.Region, speaker.Town);
            var words = new List<string>();
            foreach (Match m in Regex.Matches(text.ToLowerInvariant(), @"[a-z]{4,}"))
                words.Add(m.Value);

            NpcProfile best = null;
            int bestScore = 0;
            var known = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(speaker.Region, speaker.Town))
            {
                if (string.IsNullOrEmpty(p.Name) || p.Key.Contains("|past"))
                    continue;
                known.Add(p.Name.ToLowerInvariant());
                if (p.Key == speaker.Key)
                    continue;
                int score = Score(p.Name, text, words, lore);
                // Reason: "barbara" scores equal for Barbara (no house) and Barborya (has one); prefer who can be found,
                // and when the player is already inside a house, prefer that house's residents over everyone else.
                if (score > 0)
                {
                    if (p.HomeKey != 0)
                        score += 15;
                    int here = BuildingHere();
                    if (here != 0 && p.HomeKey == here)
                        score += 40;
                }
                if (score > bestScore || (score == bestScore && score > 0 && Prefer(p, best)))
                {
                    best = p;
                    bestScore = score;
                }
            }
            // Reason: someone only the stories know (a rival, a suspect) is matched too, and becomes a real person.
            string bestStory = null;
            foreach (string name in StoryNames(lore, speaker.Town, speaker.Region))
            {
                if (known.Contains(name.ToLowerInvariant()) || name == speaker.Name)
                    continue;
                int score = Score(name, text, words, lore);
                if (score > bestScore)
                {
                    bestStory = name;
                    bestScore = score;
                }
            }
            if (bestStory != null)
                return Ensure(speaker.Region, speaker.Town, bestStory, lore);
            return best;
        }

        /// <summary>Gives a story-named person a real profile in town (street folk with a house of their own).</summary>
        public static NpcProfile Ensure(string region, string town, string name, string lore)
        {
            if (string.IsNullOrEmpty(name) || !FullName.IsMatch(name) || NotFirst.Contains(name.Split(' ')[0]))
                return null;
            NpcProfile have = NpcProfileStore.FindByName(region, town, name);
            if (have != null)
                return have;
            var target = new NpcTarget
            {
                Key = region + "|" + town + "|street|" + name, Name = name, Race = "Breton", Gender = GenderIn(lore ?? "", name),
                Role = "Commoner", Place = town, Town = town, Region = region,
            };
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            p.Status = "home";
            NpcProfileStore.AddMemory(p, "People in " + town + " talk about me.");
            NpcRomance.EnsureHome(p);
            NpcProfileStore.MarkDirty();
            return p;
        }

        /// <summary>True when the town's own talk (relations, claims, gossip) names this person.</summary>
        public static bool TownTalksOf(string region, string town, string name)
        {
            return !string.IsNullOrEmpty(name) && Lore(region, town, false).IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Everything the town says: relations, claims, gossip and plans - where story names come from.</summary>
        static string Lore(string region, string town, bool withPlans = true)
        {
            var sb = new StringBuilder();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                foreach (string r in p.Relations)
                    sb.Append(r).Append(". ");
                if (!string.IsNullOrEmpty(p.NeedFoe))
                    sb.Append(p.NeedFoe).Append(". ");
            }
            TownState t = NpcWorldStore.Town(region, town);
            if (t != null)
            {
                foreach (TalkTopic topic in t.Talk)
                    sb.Append(topic.Claim).Append(". ");
                // Reason: "Dunywyr Greenham says: ..." is who spoke, not who the town talks about; only what was said counts.
                foreach (string g in t.Gossip)
                {
                    int colon = g.IndexOf(": ", System.StringComparison.Ordinal);
                    int said = colon >= 0 ? g.IndexOf(':', colon + 1) : -1;
                    sb.Append(said >= 0 ? g.Substring(said + 1) : g).Append(". ");
                }
            }
            if (withPlans)
                foreach (ActivePlan plan in NpcPlan.All)
                    sb.Append(plan.Goal).Append(". ");
            return sb.ToString();
        }

        static List<string> StoryNames(string lore, string town, string region)
        {
            var found = new List<string>();
            foreach (Match m in FullName.Matches(lore))
            {
                string name = m.Groups[1].Value + " " + m.Groups[2].Value;
                if (NotFirst.Contains(m.Groups[1].Value) || name == town || name == region || town.Contains(m.Groups[1].Value) || found.Contains(name))
                    continue;
                found.Add(name);
            }
            return found;
        }

        /// <summary>How well the typed text names this person; 0 = not at all.</summary>
        static int Score(string name, string text, List<string> words, string lore)
        {
            string n = name.ToLowerInvariant();
            string[] parts = n.Split(' ');
            int score = 0;
            if (text.ToLowerInvariant().Contains(n))
                score = 100;
            else
            {
                string first = parts[0], last = parts.Length > 1 ? parts[parts.Length - 1] : "";
                foreach (string w in words)
                {
                    if (last.Length >= 4 && w == last) score = System.Math.Max(score, 70);
                    else if (first.Length >= 4 && w == first) score = System.Math.Max(score, 50);
                    else if (last.Length >= 5 && Near(w, last)) score = System.Math.Max(score, 45);
                    else if (first.Length >= 5 && Near(w, first)) score = System.Math.Max(score, 35);
                }
            }
            // Reason: "Dunywyr" fits Dunywyr Greenham the cook and Dunywyr Masterton the rival - the town talks of the rival.
            if (score > 0)
                score += System.Math.Min(30, 10 * Regex.Matches(lore, Regex.Escape(name)).Count);
            return score;
        }

        /// <summary>True when a is a better "who to find" than b (known house beats homeless twin).</summary>
        static bool Prefer(NpcProfile a, NpcProfile b)
        {
            if (a == null)
                return false;
            if (b == null)
                return true;
            if (a.HomeKey != 0 && b.HomeKey == 0)
                return true;
            if (a.HomeKey == 0 && b.HomeKey != 0)
                return false;
            return false;
        }

        /// <summary>Building key the player stands in, or 0 outdoors.</summary>
        static int BuildingHere()
        {
            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            return pee != null && pee.IsPlayerInsideBuilding ? pee.BuildingDiscoveryData.buildingKey : 0;
        }

        /// <summary>A typo of the name: one letter off for short names, two for longer ones.</summary>
        static bool Near(string a, string b)
        {
            if (System.Math.Abs(a.Length - b.Length) > 2)
                return false;
            int max = b.Length >= 6 ? 2 : 1;
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = System.Math.Min(System.Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length] <= max;
        }

        /// <summary>"he"/"his" or "she"/"her" near the name in what the town says; male when unknown.</summary>
        static string GenderIn(string lore, string name)
        {
            int she = 0, he = 0;
            foreach (string sentence in lore.Split('.', '!', '?'))
            {
                if (!sentence.Contains(name))
                    continue;
                she += Regex.Matches(sentence, @"\b(she|her|hers|herself)\b", RegexOptions.IgnoreCase).Count;
                he += Regex.Matches(sentence, @"\b(he|him|his|himself)\b", RegexOptions.IgnoreCase).Count;
            }
            return she > he ? "Female" : "Male";
        }
    }
}
