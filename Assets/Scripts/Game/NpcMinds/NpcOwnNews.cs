// NPC Minds - every NPC has news of their own, not only what the town repeats. Every few days each one comes by
// something first-hand: treasure a traveller spoke of, creatures they saw go into a real dungeon, a beast near town.
// It becomes real only when they tell it to the player - nothing happens before the player has heard of it.
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop;

namespace NpcMinds
{
    public static class NpcOwnNews
    {
        const int KeepDays = 5;
        const int NearDungeons = 6;

        static readonly string[] NearTown = { "a grizzly bear", "giant bats", "rats", "a sabertooth tiger", "giant spiders" };

        /// <summary>Prompt: this NPC's own true news, and how to share it apart from gossip.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Ensure(p);
            if (string.IsNullOrEmpty(p.OwnNews))
                return;
            sb.Append("YOUR OWN NEWS (first-hand, and true): ").Append(p.OwnNews).Append('\n');
            sb.Append("When asked for news or rumors, tell your own news first, in your own words. You may add at most one thing ")
              .Append("you heard from someone else, and then say who told you. Never only repeat what the rest of the town says.\n");
            // Reason: she told of treasure, then said she did not know where it was (user, Dec 4). The place is already known.
            sb.Append("You know where this is. If they ask where, name this place, what kind of place it is, and which way from town. ")
              .Append("Never say you do not know where it is.\n");
        }

        const string Mem = "I told where: ";

        static readonly Regex WhereWord = new Regex(@"\bwhere\b", RegexOptions.IgnoreCase);
        static readonly Regex VagueWhere = new Regex(
            @"\bwhere\b(.{0,30}\b(it|that|this|they|them|there)\b|.{0,30}\b(say|said|tell|told|mention\w*))|^\s*where\s*\??\s*$",
            RegexOptions.IgnoreCase);
        static readonly Regex Deny = new Regex(
            @"\b(do not know|don't know|dont know|not sure|no idea|cannot say|can't say|never heard|have not heard|haven't heard)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex FoeWord = new Regex(@"\b(bandits?|creatures?|orcs?|skeletons?|rats?|spiders?|giants?)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// The place this person already knows. A "where is it?" after treasure talk, or a reply that
        /// names the treasure and then denies the place, is replaced with that place. The line is remembered.
        /// </summary>
        public static string Pin(NpcProfile p, string say)
        {
            if (p == null || string.IsNullOrEmpty(say))
                return say;
            string asked = Last(p, "Player: ");
            string previous = Last(p, (p.Name ?? "") + ": ");
            string known = Known(p, asked);
            if (known.Length == 0)
                return say;
            bool follow = WhereWord.IsMatch(asked) && (About(p, asked) || About(p, previous) || VagueWhere.IsMatch(asked));
            if ((follow || (Deny.IsMatch(say) && (About(p, say) || About(p, asked)))) && !HasPlace(known, say))
            {
                Remember(p, known);
                return known;
            }
            // Reason: "there is treasure out there" with no place is the line they then cannot locate.
            if (About(p, say) && !HasPlace(known, say) && !Deny.IsMatch(say))
            {
                Remember(p, known);
                return say.Trim().TrimEnd('.', ' ') + ". " + known;
            }
            return say;
        }

        /// <summary>The picture test: a denial after treasure talk comes back as the same place, and an inn question does not.</summary>
        public static string Check()
        {
            NpcProfile p = new NpcProfile();
            p.Name = "Tester";
            p.Town = "Gothway Garden";
            p.OwnNewsKind = "treasure";
            p.OwnNewsPlace = "Privateer's Hold";
            p.OwnNews = "treasure in Privateer's Hold";
            p.Chat = new System.Collections.Generic.List<string>();
            p.Memories = new System.Collections.Generic.List<string>();
            p.Chat.Add("Tester: There is treasure to be had out there.");
            p.Chat.Add("Player: where is it?");
            string denied = Pin(p, "I don't know where it is.");
            string remembered = "";
            foreach (string m in p.Memories)
                if (m.StartsWith(Mem))
                    remembered = m;
            p.OwnNewsPlace = "";
            p.OwnNewsKind = "";
            p.Chat.Add("Player: where did you say it was?");
            string again = Pin(p, "I cannot say anything for certain about that.");
            p.Chat.Clear();
            p.Chat.Add("Player: where is the inn?");
            string inn = Pin(p, "The inn is down the street.");
            bool ok = denied.Contains("Privateer's Hold") && again.Contains("Privateer's Hold") && inn == "The inn is down the street." && remembered.Contains("Privateer's Hold");
            return "ok=" + ok + " denied=" + denied + " again=" + again + " inn=" + inn;
        }

        static string Known(NpcProfile p, string asked)
        {
            bool wantTreasure = NpcTruth.Rumour.IsMatch(asked ?? "");
            if (p.Memories != null)
                for (int i = p.Memories.Count - 1; i >= 0; i--)
                    if (p.Memories[i].StartsWith(Mem))
                    {
                        string line = p.Memories[i].Substring(Mem.Length);
                        if (!wantTreasure || NpcTruth.Rumour.IsMatch(line))
                            return line;
                    }
            return Speak(p);
        }

        static string Speak(NpcProfile p)
        {
            if (string.IsNullOrEmpty(p.OwnNewsPlace))
                return "";
            if (p.OwnNewsKind == "sight")
                return "I saw " + p.OwnNewsPlace + " out in the wilds beyond " + (string.IsNullOrEmpty(p.Town) ? "town" : p.Town) + ", and they are still about.";
            NpcWorldPlaces.Place d = NpcWorldPlaces.ByName(p.OwnNewsPlace);
            string where = p.OwnNewsPlace;
            if (d != null)
                where = d.Name + ", a " + d.Kind + ", " + NpcWorldPlaces.Far(d.Distance) + " " + d.Way;
            if (p.OwnNewsKind == "foes")
                return "I saw them going into " + where + ".";
            return "The treasure I know of lies in " + where + ".";
        }

        static bool About(NpcProfile p, string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            if (NpcTruth.Rumour.IsMatch(text))
                return true;
            if (!string.IsNullOrEmpty(p.OwnNewsPlace) && text.ToLowerInvariant().Contains(p.OwnNewsPlace.ToLowerInvariant()))
                return true;
            return p.OwnNewsKind == "foes" && FoeWord.IsMatch(text);
        }

        static bool HasPlace(string known, string say)
        {
            string place = PlaceOf(known);
            return place.Length > 2 && say.ToLowerInvariant().Contains(place.ToLowerInvariant());
        }

        static string PlaceOf(string known)
        {
            int a = known.IndexOf("lies in ");
            if (a >= 0)
                a += 8;
            else
            {
                a = known.IndexOf("going into ");
                if (a >= 0)
                    a += 11;
            }
            if (a < 0)
                return "";
            int b = known.IndexOf(',', a);
            if (b < 0)
                b = known.IndexOf('.', a);
            return b < 0 ? "" : known.Substring(a, b - a).Trim();
        }

        static void Remember(NpcProfile p, string known)
        {
            string line = Mem + known;
            if (p.Memories != null)
                foreach (string m in p.Memories)
                    if (m.StartsWith(Mem) && m.Contains(PlaceOf(known)))
                        return;
            NpcProfileStore.AddMemory(p, line);
        }

        static string Last(NpcProfile p, string prefix)
        {
            if (p.Chat == null || string.IsNullOrEmpty(prefix))
                return "";
            for (int i = p.Chat.Count - 1; i >= 0; i--)
                if (p.Chat[i].StartsWith(prefix))
                    return p.Chat[i].Substring(prefix.Length);
            return "";
        }

        /// <summary>After a reply: if the NPC told their news, it becomes real now. Returns a line for the player, or empty.</summary>
        public static string Told(NpcProfile p, string said)
        {
            if (p == null || p.OwnNewsTold || string.IsNullOrEmpty(p.OwnNews) || string.IsNullOrEmpty(said))
                return "";
            string lower = said.ToLowerInvariant();
            string key = p.OwnNewsPlace.ToLowerInvariant();
            if (key.StartsWith("the ")) key = key.Substring(4);
            if (key.StartsWith("a ")) key = key.Substring(2);
            if (key.Length == 0 || !lower.Contains(key))
                return "";
            p.OwnNewsTold = true;
            if (p.OwnNewsKind == "sight")
                return NpcSightings.Request(p, p.OwnNewsPlace);
            NpcWorldPlaces.Place d = NpcWorldPlaces.ByName(p.OwnNewsPlace);
            if (d == null)
                return "";
            NpcLeads.Add(p, d, p.OwnNewsKind == "treasure" ? NpcLeads.Treasure : NpcLeads.Foes, (MobileTypes)System.Math.Max(0, p.OwnNewsType), p.OwnNewsCount);
            return NpcWorldPlaces.MarkFor(p, d);
        }

        static void Ensure(NpcProfile p)
        {
            int today = NpcWorldStore.Today();
            if (!string.IsNullOrEmpty(p.OwnNews) && p.OwnNewsDay >= 0 && today - p.OwnNewsDay < KeepDays)
                return;
            if (string.IsNullOrEmpty(p.Town) || p.Status == "dead")
                return;
            // Reason: seeded by who and when - the same NPC tells the same news all day, a different one next time.
            var rng = new System.Random(Hash(p.Key) ^ (today / KeepDays));
            var dungeons = NpcWorldPlaces.Nearest(true, NearDungeons);
            int roll = rng.Next(100);
            p.OwnNewsTold = false;
            p.OwnNewsType = -1;
            p.OwnNewsCount = 0;
            if (dungeons.Count > 0 && roll < 40)
            {
                NpcWorldPlaces.Place d = dungeons[rng.Next(dungeons.Count)];
                p.OwnNewsKind = "treasure";
                p.OwnNewsPlace = d.Name;
                p.OwnNews = "a traveller who stopped by told you that treasure lies deep inside " + Where(d) + ".";
            }
            else if (dungeons.Count > 0 && roll < 75)
            {
                NpcWorldPlaces.Place d = dungeons[rng.Next(dungeons.Count)];
                MobileTypes type; string label; int count;
                NpcLeads.FoesFor(d.Kind, out type, out label, out count);
                p.OwnNewsKind = "foes";
                p.OwnNewsPlace = d.Name;
                p.OwnNewsType = (int)type;
                p.OwnNewsCount = count;
                p.OwnNews = "you saw " + label + " going into " + Where(d) + ".";
            }
            else
            {
                string beast = NearTown[rng.Next(NearTown.Length)];
                p.OwnNewsKind = "sight";
                p.OwnNewsPlace = beast;
                p.OwnNews = "you saw " + beast + " out in the wilds beyond " + p.Town + " - they are still about, outside the town.";
            }
            p.OwnNewsDay = today;
            NpcProfileStore.MarkDirty();
        }

        static string Where(NpcWorldPlaces.Place d)
        {
            return d.Name + " (" + d.Kind + ", " + NpcWorldPlaces.Far(d.Distance) + " " + d.Way + ")";
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char c in s ?? "")
                h = h * 31 + c;
            return h;
        }
    }
}
