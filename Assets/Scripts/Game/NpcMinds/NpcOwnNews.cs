// NPC Minds - every NPC has news of their own, not only what the town repeats. Every few days each one comes by
// something first-hand: treasure a traveller spoke of, creatures they saw go into a real dungeon, a beast near town.
// It becomes real only when they tell it to the player - nothing happens before the player has heard of it.
using System.Text;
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
