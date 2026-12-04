// NPC Minds - a character is made for every person, not copied from one list of twelve.
// It is their traits, their trade and a manner that belongs to their name. A newborn starts
// between the parents and nearer the middle. Coming of age, and what life teaches, writes it again.
using System;

namespace NpcMinds
{
    public static class NpcCharacter
    {
        static readonly string[] Quirks =
        {
            "speaks in short sentences",
            "asks one question before agreeing",
            "laughs once, then is serious",
            "talks about the work in front of them",
            "admits when they do not know",
            "notices how the other person feels",
            "comes to the point",
            "takes a moment before answering",
        };

        /// <summary>A person just created. Their life record is read, then the words are written.</summary>
        public static void Form(NpcProfile p)
        {
            if (p == null)
                return;
            Apply(p, NpcSimStore.Life(p));
        }

        /// <summary>Called with the life record already in hand, so it does not ask for it again.</summary>
        public static void Apply(NpcProfile p, LifeState l)
        {
            if (p == null || l == null || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return;
            if (NpcLifeStage.IsChild(p))
            {
                Write(p, l);
                return;
            }
            TidyLife(p);
            bool stock = NpcProfileStore.IsStockPersonality(p.Personality) || NpcProfileTraits.IsPlaceholder(p.Personality);
            bool fresh = (l.Lessons == null || l.Lessons.Count == 0) && (p.Memories == null || p.Memories.Count == 0);
            // Reason: a shared label and no life behind it is not a character. The spread comes from this person's own key.
            if (stock && fresh)
            {
                string was = p.Personality;
                p.Personality = "";
                int trust = l.Trust;
                NpcTraits.Seed(p, l);
                l.Trust = trust;
                p.Personality = was;
            }
            // Reason: rewriting this sentence on every look swapped "slow to trust" for "ambitious"
            // in the middle of one talk, after a single point of trust.
            bool thin = !string.IsNullOrEmpty(p.Personality) && !Ours(p.Personality) &&
                        p.Personality.IndexOf('.') < 0 && p.Personality.IndexOf(" who ") < 0 && p.Personality.IndexOf(" since ") < 0;
            if (stock || string.IsNullOrEmpty(p.Personality) || thin)
                Write(p, l);
            if (NpcProfileStore.IsStockGoal(p.Goal) || NpcProfileTraits.IsPlaceholder(p.Goal) || string.IsNullOrEmpty(p.Goal))
                p.Goal = Aim(l, p);
            // Reason: the old list invented a theft or a flight that never happened.
            if (NpcProfileStore.IsStockSecret(p.Secret) || NpcProfileTraits.IsPlaceholder(p.Secret))
                p.Secret = "";
        }

        /// <summary>A lesson moved a trait. The words follow, when they are still the ones this system wrote.</summary>
        public static void Refresh(NpcProfile p)
        {
            if (p == null || (!Ours(p.Personality) && !NpcProfileStore.IsStockPersonality(p.Personality)))
                return;
            Write(p, NpcSimStore.Life(p));
        }

        /// <summary>A baby starts between the two parents, pulled back toward the middle. Nothing else is invented.</summary>
        public static void Inherit(NpcProfile child, NpcProfile mother, NpcProfile father)
        {
            if (child == null || mother == null || father == null)
                return;
            LifeState c = NpcSimStore.Life(child);
            LifeState m = NpcSimStore.Life(mother);
            LifeState f = NpcSimStore.Life(father);
            c.Courage = Blend(m.Courage, f.Courage);
            c.Caution = Blend(m.Caution, f.Caution);
            c.Ambition = Blend(m.Ambition, f.Ambition);
            c.Generosity = Blend(m.Generosity, f.Generosity);
            c.Honesty = Blend(m.Honesty, f.Honesty);
            c.Empathy = Blend(m.Empathy, f.Empathy);
            c.Patience = Blend(m.Patience, f.Patience);
            c.Curiosity = Blend(m.Curiosity, f.Curiosity);
            c.Sociability = Blend(m.Sociability, f.Sociability);
            c.Loyalty = Blend(m.Loyalty, f.Loyalty);
            c.Trust = Blend(m.Trust < 0 ? 50 : m.Trust, f.Trust < 0 ? 50 : f.Trust);
            child.Goal = "grow up and learn a trade";
            child.Secret = "";
            Write(child, c);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Coming of age: the trade they just took bends one trait, and the words are written again.</summary>
        public static void Grown(NpcProfile p)
        {
            if (p == null)
                return;
            string job = p.Occupation ?? "";
            if (job == "guard" || job == "adventurer")
                NpcTraits.Shape(p, "courage", 4, "came of age and took up " + job);
            else if (job == "merchant" || job == "banker")
                NpcTraits.Shape(p, "ambition", 4, "came of age and took up " + job);
            else if (job == "priest" || job == "healer")
                NpcTraits.Shape(p, "empathy", 4, "came of age and took up " + job);
            else if (job == "thief")
                NpcTraits.Shape(p, "caution", 4, "came of age and took up " + job);
            else
                NpcTraits.Shape(p, "patience", 2, "came of age and took up " + (job.Length > 0 ? job : "work"));
            Write(p, NpcSimStore.Life(p));
        }

        public static bool Owns(string s)
        {
            return Ours(s);
        }

        /// <summary>A dream that came true was written onto the character again and again. One line, and the verb in a sentence.</summary>
        static void TidyLife(NpcProfile p)
        {
            string s = p.Personality;
            if (string.IsNullOrEmpty(s) || s.IndexOf(" since ", System.StringComparison.OrdinalIgnoreCase) < 0)
                return;
            string cleaned = FoldSince(s);
            if (cleaned == s)
                return;
            p.Personality = NpcProfileStore.Clip(cleaned, 200);
            NpcProfileStore.MarkDirty();
        }

        static string FoldSince(string s)
        {
            string[] marks = { ", proud and generous since ", ", hardened and ruthless since " };
            int first = -1;
            string mark = null;
            for (int i = 0; i < marks.Length; i++)
            {
                int at = s.IndexOf(marks[i], System.StringComparison.OrdinalIgnoreCase);
                if (at >= 0 && (first < 0 || at < first)) { first = at; mark = marks[i]; }
            }
            if (first < 0)
                return s;
            string head = s.Substring(0, first).Trim().TrimEnd(',');
            string rest = s.Substring(first);
            var kept = new System.Collections.Generic.List<string>();
            while (rest.Length > 0)
            {
                string use = null;
                for (int i = 0; i < marks.Length; i++)
                    if (rest.StartsWith(marks[i], System.StringComparison.OrdinalIgnoreCase)) { use = marks[i]; break; }
                if (use == null)
                    break;
                rest = rest.Substring(use.Length);
                int cut = rest.Length;
                for (int i = 0; i < marks.Length; i++)
                {
                    int j = rest.IndexOf(marks[i], System.StringComparison.OrdinalIgnoreCase);
                    if (j >= 0 && j < cut) cut = j;
                }
                string tail = rest.Substring(0, cut).Trim().TrimEnd(',');
                rest = cut < rest.Length ? rest.Substring(cut) : "";
                if (tail.Length == 0)
                    continue;
                if (!tail.StartsWith("they ", System.StringComparison.OrdinalIgnoreCase))
                    tail = "they managed to " + tail;
                bool seen = false;
                for (int i = 0; i < kept.Count; i++)
                    if (string.Equals(kept[i], tail, System.StringComparison.OrdinalIgnoreCase)) seen = true;
                if (!seen)
                    kept.Add(tail);
            }
            return kept.Count == 0 ? head : head + mark + string.Join(", and since ", kept.ToArray());
        }

        static void Write(NpcProfile p, LifeState l)
        {
            string job = NpcLifeStage.IsChild(p) ? "child" : (string.IsNullOrEmpty(p.Occupation) ? "person" : p.Occupation);
            string nature = NpcTraits.Words(l, 3);
            int n = Math.Abs((p.Key ?? p.Name ?? "").GetHashCode()) % Quirks.Length;
            bool vowel = job.Length > 0 && "aeiouAEIOU".IndexOf(job[0]) >= 0;
            string next = (vowel ? "an " : "a ") + job + " who is " + nature + "; " + Quirks[n];
            if (next == p.Personality)
                return;
            string old = p.Personality ?? "";
            p.Personality = next;
            if (!string.IsNullOrEmpty(p.Bio) && old.Length > 0 && p.Bio.Contains("Known as " + old))
                p.Bio = p.Bio.Replace("Known as " + old, "Known as " + next);
            NpcProfileStore.MarkDirty();
        }

        static bool Ours(string s)
        {
            return !string.IsNullOrEmpty(s) && (s.StartsWith("a ") || s.StartsWith("an ")) && s.IndexOf(" who is ", StringComparison.Ordinal) > 0;
        }

        static int Blend(int a, int b)
        {
            if (a < 0) a = 50;
            if (b < 0) b = 50;
            int mid = (a + b) / 2;
            return (mid * 2 + 50) / 3;
        }

        static string Aim(LifeState l, NpcProfile p)
        {
            if (NpcLifeStage.IsChild(p))
                return "grow up and learn a trade";
            if (l.Ambition >= 62) return "be known for their work";
            if (l.Curiosity >= 62) return "learn something they do not yet know";
            if (l.Generosity >= 62) return NpcKinFacts.HasKin(p) ? "keep their household fed" : "not turn away someone in real need";
            if (l.Courage >= 62) return "not be the one who steps back";
            if (l.Caution >= 62) return "keep out of trouble they did not ask for";
            if (l.Loyalty >= 62) return "stand by the people who stand by them";
            return "get through the day and keep what is theirs";
        }
    }
}
