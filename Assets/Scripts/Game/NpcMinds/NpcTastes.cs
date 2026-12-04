// NPC Minds - a person's habit and tastes (Living World: NPC Foundry).
// The pack writes a character sheet for the strangers it places. Nobody is placed here; the town's own people
// get the sheet's harmless half: a habit, a taste, a dislike, the god they pray to and a thing they say.
// The words come from the pack's lists. Which kind of person someone is comes from their own traits, so it
// follows what life has made of them. The sheet's invented past, family and secret are not taken: a person's
// past here is what really happened to them.
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcTastes
    {
        public class Tastes
        {
            public string Kind = "steady", Habit = "", Like = "", Dislike = "", God = "", Saying = "";
        }

        /// <summary>The kind of person the pack's sayings are sorted by, read from this person's own traits.</summary>
        public static string Kind(NpcProfile p, LifeState l)
        {
            if (l == null || l.Courage < 0)
                return "steady";
            // Reason: the strongest lean wins, so a person who is both brave and curious is called by the stronger one.
            string kind = "steady";
            int best = 0;
            Lean(ref kind, ref best, "bold", l.Courage - 72);
            Lean(ref kind, ref best, "worrier", System.Math.Min(l.Caution - 70, 45 - l.Courage));
            Lean(ref kind, ref best, "striver", l.Ambition - 72);
            Lean(ref kind, ref best, "schemer", System.Math.Min(32 - l.Honesty, l.Ambition - 50));
            Lean(ref kind, ref best, "kindly", System.Math.Min(l.Empathy, l.Generosity) - 65);
            Lean(ref kind, ref best, "dreamer", System.Math.Min(l.Curiosity - 72, 55 - l.Ambition));
            Lean(ref kind, ref best, "gossip", System.Math.Min(l.Sociability - 72, l.Curiosity - 55));
            Lean(ref kind, ref best, "jester", System.Math.Min(l.Sociability - 68, l.Patience - 60));
            Lean(ref kind, ref best, "loner", 28 - l.Sociability);
            Lean(ref kind, ref best, "grump", System.Math.Min(30 - l.Patience, 45 - l.Empathy));
            Lean(ref kind, ref best, "devout", System.Math.Min(l.Loyalty - 75, l.Honesty - 65));
            return kind;
        }

        static void Lean(ref string kind, ref int best, string name, int by)
        {
            if (by > best)
            {
                best = by;
                kind = name;
            }
        }

        /// <summary>This person's manner. The same person always gets the same habit, tastes and god.</summary>
        public static Tastes Of(NpcProfile p)
        {
            if (p == null || string.IsNullOrEmpty(p.Key) || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return null;
            string[] habits = LivingNpcFoundry.Pool("Quirks"), likes = LivingNpcFoundry.Pool("Likes"), dislikes = LivingNpcFoundry.Pool("Dislikes");
            if (habits == null || likes == null || dislikes == null)
                return null;
            Tastes m = new Tastes();
            m.Kind = Kind(p, NpcSimStore.Life(p));
            string his = p.Gender == "Female" ? "her" : "his";
            m.Habit = Pick(habits, p.Key, "habit").Replace("{his}", his);
            m.Like = Pick(likes, p.Key, "like");
            m.Dislike = Pick(dislikes, p.Key, "dislike");
            m.God = Pick(LivingNpcFoundry.Gods((p.Race ?? "").Replace(" ", "")), p.Key, "god");
            m.Saying = Pick(LivingNpcFoundry.Sayings(m.Kind), p.Key, "saying").Replace("{deity}", m.God.Length > 0 ? m.God : "The Divines");
            return m;
        }

        static string Pick(string[] pool, string key, string salt)
        {
            if (pool == null || pool.Length == 0)
                return "";
            // Reason: string.GetHashCode may differ between builds; this one gives the same answer for ever.
            uint h = 2166136261;
            string text = key + "|" + salt;
            for (int i = 0; i < text.Length; i++)
                h = (h ^ text[i]) * 16777619;
            return pool[(int)(h % (uint)pool.Length)] ?? "";
        }

        /// <summary>Prompt: the person's own manner. Tastes only - nothing here is an event.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Tastes m = Of(p);
            if (m == null || NpcLifeStage.IsChild(p))
                return;
            sb.Append("Your small ways (how you are, not things that happened): people know you by a habit - ").Append(p.Gender == "Female" ? "she " : "he ").Append(m.Habit)
              .Append(". You are fond of ").Append(m.Like).Append(" and have no patience for ").Append(m.Dislike).Append(".");
            if (m.God.Length > 0)
                sb.Append(" You pray to ").Append(m.God).Append(".");
            if (m.Saying.Length > 0 && m.Saying != "...")
                sb.Append(" A thing you say now and then, when it fits: \"").Append(m.Saying).Append("\"");
            sb.Append(" Let these show rarely and lightly; never repeat them in every answer.\n");
        }

        /// <summary>Test: every grown person of the town has a manner, and the kinds follow their traits.</summary>
        public static string Test(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null || folk.Count == 0)
                return "ok=False no people";
            int grown = 0, full = 0;
            var kinds = new SortedDictionary<string, int>();
            var gods = new SortedDictionary<string, int>();
            string samples = "", prompt = "";
            foreach (NpcProfile p in folk)
            {
                if (p == null || NpcPlayerCouncil.IsPlayerKey(p.Key) || NpcLifeStage.IsChild(p))
                    continue;
                grown++;
                Tastes m = Of(p);
                if (m == null)
                    continue;
                if (m.Habit.Length > 0 && m.Like.Length > 0 && m.Dislike.Length > 0 && m.God.Length > 0 && m.Saying.Length > 0)
                    full++;
                kinds[m.Kind] = (kinds.ContainsKey(m.Kind) ? kinds[m.Kind] : 0) + 1;
                gods[m.God] = (gods.ContainsKey(m.God) ? gods[m.God] : 0) + 1;
                LifeState l = NpcSimStore.Life(p);
                if (m.Kind != "steady" && samples.Length < 420)
                    samples += (samples.Length > 0 ? " ; " : "") + p.Name + " (" + p.Race + ", courage " + l.Courage + " caution " + l.Caution + " ambition " + l.Ambition + " honesty " + l.Honesty +
                               " empathy " + l.Empathy + " patience " + l.Patience + " curiosity " + l.Curiosity + " sociability " + l.Sociability + " loyalty " + l.Loyalty + ") = " + m.Kind;
                if (prompt.Length == 0)
                {
                    StringBuilder sb = new StringBuilder();
                    Describe(sb, p);
                    prompt = p.Name + ": " + sb.ToString().Trim();
                }
            }
            string spread = "", worship = "";
            foreach (KeyValuePair<string, int> k in kinds)
                spread += (spread.Length > 0 ? ", " : "") + k.Key + " " + k.Value;
            foreach (KeyValuePair<string, int> g in gods)
                worship += (worship.Length > 0 ? ", " : "") + g.Key + " " + g.Value;
            return "ok=" + (grown > 0 && full == grown) + " grown=" + grown + " with habit, tastes, god and saying=" + full + " | kinds: " + spread + " | gods: " + worship + " | " + samples + " | prompt: " + prompt;
        }
    }
}
