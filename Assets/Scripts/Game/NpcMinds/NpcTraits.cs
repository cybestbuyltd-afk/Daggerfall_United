// NPC Minds - character traits as numbers (courage, caution, ambition, generosity, honesty, empathy, patience,
// curiosity, sociability, loyalty). They start from the person's own personality words, their trade and a little
// chance, and change slowly with what happens to them: a deed that worked makes them bolder, a robbery warier, a
// betrayal less trusting. One ordinary day moves a trait by a point or two; a life event by up to six. They decide
// real choices (adventures, loans, votes, moving away, crime) and are told to the AI so they speak like it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTraits
    {
        public const int MaxStep = 6;

        public static void Seed(NpcProfile p, LifeState l)
        {
            var rng = new System.Random(p.Key.GetHashCode());
            l.Courage = Roll(rng); l.Caution = Roll(rng); l.Ambition = Roll(rng); l.Generosity = Roll(rng); l.Honesty = Roll(rng);
            l.Empathy = Roll(rng); l.Patience = Roll(rng); l.Curiosity = Roll(rng); l.Sociability = Roll(rng); l.Loyalty = Roll(rng);
            string t = ((p.Personality ?? "") + " " + (p.Goal ?? "")).ToLowerInvariant();
            if (Has(t, "brave", "bold", "fearless", "reckless", "hot-headed")) { l.Courage += 25; l.Caution -= 15; }
            if (Has(t, "cautious", "careful", "timid", "nervous", "fearful", "wary")) { l.Caution += 25; l.Courage -= 15; }
            if (Has(t, "ambitious", "greedy", "proud", "rich", "own shop", "business", "fortune")) l.Ambition += 25;
            if (Has(t, "generous", "kind", "warm", "charitable")) { l.Generosity += 20; l.Empathy += 15; }
            if (Has(t, "greedy", "miser", "stingy", "cold")) { l.Generosity -= 20; l.Empathy -= 10; }
            if (Has(t, "honest", "pious", "devout", "upright")) l.Honesty += 25;
            if (Has(t, "sly", "cunning", "liar", "shifty", "secretive", "thief")) l.Honesty -= 25;
            if (Has(t, "patient", "calm", "gentle")) l.Patience += 20;
            if (Has(t, "impatient", "hot-headed", "grumpy", "quick to anger")) l.Patience -= 20;
            if (Has(t, "curious", "scholar", "learn", "travel", "see the world")) l.Curiosity += 25;
            if (Has(t, "gossip", "cheerful", "friendly", "boastful", "storyteller")) l.Sociability += 25;
            if (Has(t, "shy", "quiet", "withdrawn", "gruff", "suspicious")) l.Sociability -= 20;
            if (Has(t, "loyal", "devoted", "faithful", "family")) l.Loyalty += 25;
            string job = p.Occupation ?? "";
            if (job == "guard" || job == "adventurer") l.Courage += 15;
            if (job == "thief") l.Honesty -= 20;
            if (job == "priest" || job == "healer") l.Empathy += 15;
            if (job == "merchant" || job == "banker") l.Ambition += 10;
            Clamp(l);
            // Reason: a person whose traits all sit in the middle still has no character. Push the two ends apart once.
            SpreadEnds(l, rng);
            Clamp(l);
            NpcAmbition.SeedDrive(p, l);
            NpcSimStore.MarkDirty();
        }

        /// <summary>
        /// How readily they trust people: their own nature, their trade and what already happened to them.
        /// Reason: fixes.md item 4 - trust was not a trait, so nobody was slow or quick to trust by character.
        /// </summary>
        public static void SeedTrust(NpcProfile p, LifeState l)
        {
            var rng = new System.Random((p.Key + "|trust").GetHashCode());
            int t = Roll(rng);
            string words = ((p.Personality ?? "") + " " + (p.Goal ?? "")).ToLowerInvariant();
            if (Has(words, "trusting", "warm", "friendly", "kind", "cheerful", "generous", "open-hearted", "gentle")) t += 15;
            if (Has(words, "suspicious", "wary", "shifty", "secretive", "cunning", "sly", "cold", "gruff", "nervous", "bitter", "cynical")) t -= 20;
            string job = p.Occupation ?? "";
            if (job == "guard" || job == "banker") t -= 8;
            if (job == "thief") t -= 12;
            if (job == "priest" || job == "healer") t += 8;
            if (job == "innkeeper") t += 6;
            // Reason: what the records already hold of their life - robbed on the road, shaken down by a bully.
            if (!string.IsNullOrEmpty(l.AvoidTown)) t -= 6;
            if (!string.IsNullOrEmpty(l.BulliedBy)) t -= 6;
            t += (50 - l.Caution) / 5 + (l.Sociability - 50) / 6;
            l.Trust = t < 5 ? 5 : t > 95 ? 95 : t;
            NpcSimStore.MarkDirty();
        }

        /// <summary>Somebody wronged them (robbed, bullied, cheated): warier, and slower to trust anybody.</summary>
        public static void Wronged(NpcProfile p, int caution, string lesson)
        {
            Shape(p, "caution", caution, lesson);
            Shape(p, "trust", -2, null);
        }

        /// <summary>Somebody stood by them when they needed it: more loyal, and a little readier to trust.</summary>
        public static void Helped(NpcProfile p)
        {
            Shape(p, "loyalty", 1, "");
            Shape(p, "trust", 1, null);
        }
        /// <summary>What happened shapes who they are - slowly, within MaxStep per event.</summary>
        public static void Shape(NpcProfile p, string trait, int delta, string lesson)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            delta = System.Math.Max(-MaxStep, System.Math.Min(MaxStep, delta));
            switch (trait)
            {
                case "courage": l.Courage += delta; break;
                case "caution": l.Caution += delta; break;
                case "ambition": l.Ambition += delta; break;
                case "generosity": l.Generosity += delta; break;
                case "honesty": l.Honesty += delta; break;
                case "empathy": l.Empathy += delta; break;
                case "patience": l.Patience += delta; break;
                case "curiosity": l.Curiosity += delta; break;
                case "sociability": l.Sociability += delta; break;
                case "loyalty": l.Loyalty += delta; break;
                case "trust": l.Trust = C((l.Trust < 0 ? 50 : l.Trust) + delta); break; // Reason: below zero means "not set yet".
            }
            Clamp(l);
            if (!string.IsNullOrEmpty(lesson))
            {
                NpcSimStore.Lesson(l, lesson);
                // Reason: one point from a civil word must not retitle the person mid-sentence.
                if (System.Math.Abs(delta) >= 4)
                    NpcCharacter.Refresh(p);
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>A deed they did came out: success breeds boldness, failure care - each person takes it their own way.</summary>
        public static void FromDeed(NpcProfile p, string goal, bool success)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (success)
            {
                Shape(p, "courage", 3, "doing something about it works: " + NpcProfileStore.Clip(goal, 70));
                Shape(p, "ambition", 1, null);
            }
            else if (l.Patience >= 50)
                Shape(p, "caution", 3, "prepare better next time: " + NpcProfileStore.Clip(goal, 70));
            else
                Shape(p, "courage", -2, "it went wrong: " + NpcProfileStore.Clip(goal, 70));
        }

        /// <summary>The most telling traits, in words ("very brave, cautious, honest").</summary>
        public static string Words(LifeState l, int max)
        {
            var all = new List<KeyValuePair<int, string>>
            {
                Pair(l.Courage, "brave", "timid"), Pair(l.Caution, "cautious", "reckless"), Pair(l.Ambition, "ambitious", "content"),
                Pair(l.Generosity, "generous", "stingy"), Pair(l.Honesty, "honest", "dishonest"), Pair(l.Empathy, "caring", "cold"),
                Pair(l.Patience, "patient", "short-tempered"), Pair(l.Curiosity, "curious", "set in their ways"),
                Pair(l.Sociability, "sociable", "solitary"), Pair(l.Loyalty, "loyal", "fickle"),
                Pair(l.Trust < 0 ? 50 : l.Trust, "trusting", "slow to trust"),
            };
            all.Sort((a, b) => b.Key.CompareTo(a.Key));
            var words = new List<string>();
            for (int i = 0; i < all.Count && words.Count < max; i++)
                if (all[i].Key >= 12)
                    words.Add((all[i].Key >= 28 ? "very " : "") + all[i].Value);
            return words.Count > 0 ? string.Join(", ", words.ToArray()) : "ordinary";
        }

        /// <summary>Prompt lines: who they are by nature, what they are doing now and what life taught them.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            sb.Append("Your nature (let it show in what you say and choose): ").Append(Words(l, 4)).Append(".\n");
            NpcAmbition.Describe(sb, p);
            if (l.Doing.Length > 0)
                sb.Append("Before the player came you were ").Append(l.Doing).Append(l.Why.Length > 0 ? " (" + l.Why + ")" : "").Append(".\n");
            if (l.Hunger >= 70)
                sb.Append("You are very hungry").Append(l.Food == 0 ? " and have no food at home" : "").Append(".\n");
            if (l.Energy <= 20)
                sb.Append("You are worn out and need sleep.\n");
            if (l.Lessons.Count > 0)
            {
                string last = l.Lessons[l.Lessons.Count - 1];
                sb.Append("Life taught you: ").Append(last.Substring(last.IndexOf('|') + 1)).Append(".\n");
            }
            NpcKnowHow.Describe(sb, l);
            NpcStance.Describe(sb, p);
        }

        static KeyValuePair<int, string> Pair(int v, string high, string low)
        {
            return v >= 50 ? new KeyValuePair<int, string>(v - 50, high) : new KeyValuePair<int, string>(50 - v, low);
        }

        static int Roll(System.Random rng)
        {
            // Reason: 35..65 left a whole town near "ordinary", so every voice came out the same.
            return 18 + rng.Next(65);
        }

        static bool Has(string text, params string[] words)
        {
            foreach (string w in words)
                if (text.Contains(w))
                    return true;
            return false;
        }

        static void Clamp(LifeState l)
        {
            l.Courage = C(l.Courage); l.Caution = C(l.Caution); l.Ambition = C(l.Ambition); l.Generosity = C(l.Generosity); l.Honesty = C(l.Honesty);
            l.Empathy = C(l.Empathy); l.Patience = C(l.Patience); l.Curiosity = C(l.Curiosity); l.Sociability = C(l.Sociability); l.Loyalty = C(l.Loyalty);
        }

        static int C(int v)
        {
            return v < 0 ? 0 : v > 100 ? 100 : v;
        }

        /// <summary>People saved when every trait sat near the middle get a real spread, once. Trust and lessons stay.</summary>
        public static void EnsureSpread(NpcProfile p, LifeState l)
        {
            if (p == null || l == null || l.Courage < 0 || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return;
            if (Span(l) >= 28)
                return;
            int trust = l.Trust;
            Seed(p, l);
            l.Trust = trust;
        }

        static int Span(LifeState l)
        {
            int lo = At(l, 0), hi = lo;
            for (int i = 1; i < 10; i++)
            {
                int v = At(l, i);
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            return hi - lo;
        }

        /// <summary>Two traits are pushed apart so the person is not "ordinary" at everything.</summary>
        static void SpreadEnds(LifeState l, System.Random rng)
        {
            if (Span(l) >= 36)
                return;
            int hi = rng.Next(10);
            int lo = (hi + 3 + rng.Next(7)) % 10;
            SetAt(l, hi, 78 + rng.Next(14));
            SetAt(l, lo, 8 + rng.Next(14));
        }

        static int At(LifeState l, int i)
        {
            switch (i)
            {
                case 0: return l.Courage;
                case 1: return l.Caution;
                case 2: return l.Ambition;
                case 3: return l.Generosity;
                case 4: return l.Honesty;
                case 5: return l.Empathy;
                case 6: return l.Patience;
                case 7: return l.Curiosity;
                case 8: return l.Sociability;
                default: return l.Loyalty;
            }
        }

        static void SetAt(LifeState l, int i, int v)
        {
            switch (i)
            {
                case 0: l.Courage = v; break;
                case 1: l.Caution = v; break;
                case 2: l.Ambition = v; break;
                case 3: l.Generosity = v; break;
                case 4: l.Honesty = v; break;
                case 5: l.Empathy = v; break;
                case 6: l.Patience = v; break;
                case 7: l.Curiosity = v; break;
                case 8: l.Sociability = v; break;
                default: l.Loyalty = v; break;
            }
        }

        /// <summary>T3.06 chord: Shape moves courage; IsBrave/IsHotHeaded read life traits.</summary>
        public static string Test(List<NpcProfile> folk)
        {
            string result = "traits ok=False";
            try
            {
                NpcProfile p = folk != null ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "guard") : null;
                if (p == null)
                {
                    result = "traits ok=False need folk";
                    return WriteTest(result);
                }
                LifeState l = NpcSimStore.Life(p);
                int wasC = l.Courage, wasPat = l.Patience, wasCat = l.Caution, wasSkill = p.Skill;
                string wasOcc = p.Occupation, wasPer = p.Personality;
                l.Courage = 55; l.Patience = 50; l.Caution = 50;
                p.Skill = 10; p.Occupation = "farmer"; p.Personality = "quiet";
                bool notYet = !NpcThreats.IsBrave(p);
                Shape(p, "courage", MaxStep, "stood my ground once");
                bool shaped = l.Courage == 55 + MaxStep;
                bool brave = NpcThreats.IsBrave(p);
                l.Patience = 40; l.Caution = 45;
                Shape(p, "patience", -MaxStep, null);
                Shape(p, "courage", MaxStep, null);
                Shape(p, "caution", -MaxStep, null);
                bool hot = NpcFeelings.IsHotHeaded(p);
                l.Courage = wasC; l.Patience = wasPat; l.Caution = wasCat;
                p.Skill = wasSkill; p.Occupation = wasOcc; p.Personality = wasPer;
                bool ok = notYet && shaped && brave && hot;
                result = "traits notYet=" + notYet + " shaped=" + shaped + " brave=" + brave + " hot=" + hot + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "traits ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteTest(result);
        }

        static string WriteTest(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "traits_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
