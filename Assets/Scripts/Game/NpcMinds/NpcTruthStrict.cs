// NPC Minds - strict truth (setting "Strict truth", off by default). When on, nothing the AI says is made real:
// a sentence stands only if the game already holds it - the town's journal, real news, the speaker's memories or a
// real person's state. Made-up creatures, trips, treasure, troubles and events are cut before the player reads them
// (NpcRealNames cuts unknown people and places; NpcTruth drops claims and new town events).
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop;

namespace NpcMinds
{
    public static class NpcTruthStrict
    {
        static readonly Regex Self = new Regex(@"\b(i|we|my|me|i'm|i've|our)\b", RegexOptions.IgnoreCase);

        /// <summary>Prompt: the strict rule, sent instead of "whatever you tell becomes true".</summary>
        public static void Rule(StringBuilder sb)
        {
            sb.Append("STRICT TRUTH: tell as fact only what is in WHAT REALLY HAPPENED, your memories, your own life above and the people ")
              .Append("and places in your lists. Never invent an event, a person, a place, a creature you saw, a trip, treasure, a trouble or a task. ")
              .Append("If you do not know, say so plainly, or speak of your feelings, opinions and daily work. ")
              .Append("Anything else you say is cut before the stranger hears it. Leave sight, trip, town_event and claims empty.\n");
        }

        /// <summary>True when the sentence is backed by the world as it is; false cuts it.</summary>
        public static bool Keep(NpcProfile p, string s, string talk)
        {
            bool inDungeon = NpcTruth.InDungeon.IsMatch(s) || NpcWorldPlaces.ByName(s) != null;
            bool seen = NpcTruth.Seen.IsMatch(s);
            if (NpcTruth.NoSuchCreature.IsMatch(s) && (seen || inDungeon))
                return Cut(p, "no such creature", s);
            // Reason: "a rumor of treasure in the Convocation" contains "rumor", so it used to pass as no fact,
            // get spoken, and mark the dungeon. A treasure tale still has to already be in the world.
            if (NpcTruth.Rumour.IsMatch(s))
            {
                // Reason: imps were already recorded at Perynak Laboratory, so the place name alone
                // let a new treasure tale through. The hoard itself has to be on record.
                NpcWorldPlaces.Place hoard = NpcWorldPlaces.ByName(s) ?? NpcWorldPlaces.ByName(talk);
                if (hoard == null || !HoardKnown(p, hoard.Name))
                    return Cut(p, "treasure nobody knows of", s);
            }
            // Reason: "I hope", "if", "never" state no fact. Cutting them threw away a true caution.
            if (NpcTruth.NotFact.IsMatch(s))
                return true;
            MobileTypes type; string label; int count;
            if (NpcSightings.Creature(s, out type, out label, out count) && (seen || inDungeon) && !InRecord(p, Stem(LastWord(label))))
                return Cut(p, "creature nobody saw", s);
            if (NpcTruth.Trip.IsMatch(s) && Self.IsMatch(s))
            {
                NpcWorldPlaces.Place place = NpcWorldPlaces.ByName(s) ?? NpcWorldPlaces.ByName(talk);
                if (place == null || !p.Memories.Exists(m => m.Contains(place.Name)))
                    return Cut(p, "trip never made", s);
            }
            if (NpcTruth.Problem.IsMatch(s))
            {
                string stem = Stem(NpcTruth.Problem.Match(s).Value);
                NpcProfile who = NpcTruth.NamedIn(p, s) ?? (Self.IsMatch(s) ? p : null);
                if (who == null ? !InRecord(p, stem) : !Backed(p, who, stem))
                    return Cut(p, "trouble that is not real", s);
            }
            if (NpcTruth.Happened.IsMatch(s) && !NpcTruth.Recorded(p, s, false))
                return Cut(p, "event that never happened", s);
            // Reason: "she's at the Fighters Guild" while the finder knows she lives at her house (any NPC, any town).
            if (NpcPeopleFinder.FalseWhereabouts(p, s))
                return Cut(p, "wrong place for person", s);
            // Reason: denying the house the player stands in (any owner) - never leave that lie for the player to hear.
            if (NpcSurroundings.FalseHere(s))
                return Cut(p, "denies the house you stand in", s);
            return true;
        }

        static readonly Regex AsksNews = new Regex(@"\b(rumou?rs?|news|gossip|heard|happen(ed|ing)?|going on)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// After cuts: when most of the reply was cut, what is left no longer makes sense on its own ("makes me wonder if I
        /// should look myself"), so it gives way to something real - a recent happening in town when news was asked for.
        /// </summary>
        public static string Mend(NpcProfile p, string say, int cuts)
        {
            if (p == null || cuts <= 0)
                return say;
            int left = string.IsNullOrEmpty(say) ? 0 : Regex.Split(say.Trim(), @"(?<=[.!?])\s+").Length;
            if (left > cuts)
                return say;
            string asked = "";
            for (int i = p.Chat.Count - 1; i >= 0 && asked.Length == 0; i--)
                if (p.Chat[i].StartsWith("Player:"))
                    asked = p.Chat[i];
            string real = AsksNews.IsMatch(asked) ? NpcBrain.RealRumor(p, new System.Random(System.Environment.TickCount)) : "";
            string mended = real.Length > 0 ? "I'll not repeat idle tales I can't swear to. But folk here say this: " + NpcTownJournal.ToYou(real)
                : AsksNews.IsMatch(asked) ? "Truth be told, I have heard nothing I could swear to lately."
                : left > 0 ? say : "I cannot say anything for certain about that.";
            // #region agent log
            NpcHandover.Dbg("H9", "strict mend", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"cuts\":" + cuts + ",\"left\":" + NpcHandover.Q(say) + ",\"now\":" + NpcHandover.Q(mended) + "}");
            // #endregion
            return mended;
        }

        /// <summary>Free AI text (letters, street chatter): only its true sentences, or "" when none are left.</summary>
        public static string Filter(NpcProfile p, string text)
        {
            if (string.IsNullOrEmpty(text) || p == null)
                return text;
            var kept = new System.Collections.Generic.List<string>();
            foreach (string s in Regex.Split(text, @"(?<=[.!?])\s+"))
            {
                if (s.Trim().Length == 0)
                    continue;
                string real = NpcRealNames.Fix(p, s);
                if (real != null && Keep(p, real, text))
                    kept.Add(real.Trim());
            }
            return string.Join(" ", kept.ToArray());
        }

        /// <summary>True when this place already has treasure in the journal, the news, or the speaker's own memories.</summary>
        public static bool HoardKnown(NpcProfile p, string place)
        {
            if (p == null || string.IsNullOrEmpty(place))
                return false;
            string n = place.ToLowerInvariant();
            if (n.StartsWith("the "))
                n = n.Substring(4);
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (town != null && town.Journal.Exists(e => !NpcTruth.IsReport(e) && HoardLine(e, n)))
                return true;
            foreach (string news in NpcWorldStore.NewsFor(p.Region, p.Town, 10))
                if (HoardLine(news, n))
                    return true;
            if (!string.IsNullOrEmpty(p.OwnNews) && HoardLine(p.OwnNews, n))
                return true;
            return p.Memories != null && p.Memories.Exists(m => !NpcTruth.IsToldMemory(m) && HoardLine(m, n));
        }

        static bool HoardLine(string line, string place)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            string l = line.ToLowerInvariant();
            return l.Contains(place) && (l.Contains("treasure") || l.Contains("hoard") || l.Contains("riches") || l.Contains("hidden gold"));
        }

        /// <summary>The town's journal, real news or the speaker's memories mention this.</summary>
        static bool InRecord(NpcProfile p, string word)
        {
            if (string.IsNullOrEmpty(word))
                return false;
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (town != null && town.Journal.Exists(e => !NpcTruth.IsReport(e) && e.ToLowerInvariant().Contains(word)))
                return true;
            foreach (string n in NpcWorldStore.NewsFor(p.Region, p.Town, 10))
                if (n.ToLowerInvariant().Contains(word))
                    return true;
            // Reason: their own news is game-made and turns real when told (NpcOwnNews) - the treasure tale it gave was cut as made up.
            if (!string.IsNullOrEmpty(p.OwnNews) && p.OwnNews.ToLowerInvariant().Contains(word))
            {
                // #region agent log
                NpcHandover.Dbg("H86", "own news backs the sentence", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"word\":" + NpcHandover.Q(word) + "}");
                // #endregion
                return true;
            }
            // Reason: a quest giver naming the foe and the house of the game's own task they gave states a fact.
            return NpcOfficeQuests.Backs(p, word) || p.Memories.Exists(m => !NpcTruth.IsToldMemory(m) && m.ToLowerInvariant().Contains(word));
        }

        /// <summary>The person's own life (memories, goal, secret, bio) or the town's record of them holds this trouble.</summary>
        static bool Backed(NpcProfile speaker, NpcProfile who, string stem)
        {
            // Reason: what others told about them, or a "(told by X)" journal line, is a report and never backs a claim (T1.20).
            if (who.Memories.Exists(m => !NpcTruth.IsToldMemory(m) && m.ToLowerInvariant().Contains(stem)))
                return true;
            foreach (string f in new[] { who.Goal, who.Secret, who.Bio })
                if (!string.IsNullOrEmpty(f) && f.ToLowerInvariant().Contains(stem))
                    return true;
            TownState town = NpcWorldStore.Town(speaker.Region, speaker.Town);
            return town != null && town.Journal.Exists(e => !NpcTruth.IsReport(e) && e.Contains(who.Name) && e.ToLowerInvariant().Contains(stem));
        }

        static string LastWord(string label)
        {
            if (string.IsNullOrEmpty(label))
                return "";
            string[] w = label.Split(' ');
            return w[w.Length - 1];
        }

        static string Stem(string word)
        {
            string w = (word ?? "").ToLowerInvariant().Trim();
            return w.Length > 5 ? w.Substring(0, 5) : w;
        }

        static bool Cut(NpcProfile p, string why, string s)
        {
            // #region agent log
            NpcHandover.Dbg("H9", "strict cut", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"why\":" + NpcHandover.Q(why) + ",\"sentence\":" + NpcHandover.Q(s) + "}");
            // #endregion
            return false;
        }
    }
}
