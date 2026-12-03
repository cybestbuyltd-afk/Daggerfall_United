// NPC Minds - how the player has really treated one person (fixes.md item 4).
// Every row is a deed the game itself carried out or recorded: gold really handed over, a promise really kept or
// broken, a crime the person really saw, a threat really made. Kind words alone write no row - they only move
// the opinion, as before. The rows are kept in the person's LifeState, so they are saved with the game and a
// loaded save brings back exactly what had happened by then. NpcStance reads them to decide how the person
// deals with the player; the prompt lists them so the person can say why.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTreatment
    {
        public const string Gift = "gift", Helped = "helped", KeptWord = "kept_word", Fought = "fought_beside", Deal = "fair_deal";
        public const string BrokeWord = "broke_word", Lied = "lied", Blackmail = "blackmail", SawCrime = "saw_crime", Threat = "threat", Insult = "insult";
        public const int MaxRows = 14, MaxWeight = 30, MaxSum = 60;
        /// <summary>A deed counts in full for a month, half for half a year, a quarter after that.</summary>
        public const int FreshDays = 30, OldDays = 180;

        /// <summary>One real deed of the player toward this person. `what` completes "they ..." ("gave you 50 gold").</summary>
        public static void Note(NpcProfile p, string kind, int weight, string what)
        {
            if (p == null || weight == 0 || string.IsNullOrEmpty(kind))
                return;
            try
            {
                LifeState l = NpcSimStore.Life(p);
                if (l.Treated == null)
                    l.Treated = new List<string>();
                int today = NpcProfileStore.CurrentDay();
                weight = Mathf.Clamp(weight, -MaxWeight, MaxWeight);
                what = NpcProfileStore.Clip((what ?? "").Replace('|', '/'), 90);
                bool merged = false;
                for (int i = 0; i < l.Treated.Count && !merged; i++)
                {
                    int day, was;
                    string k, text;
                    // Reason: three coins handed over in one day are one kindness, a bigger one - not three rows.
                    if (Read(l.Treated[i], out day, out k, out was, out text) && day == today && k == kind)
                    {
                        l.Treated[i] = today + "|" + kind + "|" + Mathf.Clamp(was + weight, -MaxWeight, MaxWeight) + "|" + what;
                        merged = true;
                    }
                }
                if (!merged)
                    l.Treated.Add(today + "|" + kind + "|" + weight + "|" + what);
                while (l.Treated.Count > MaxRows)
                    l.Treated.RemoveAt(0);
                // Reason: being treated well or badly by a stranger also moves how readily they trust anybody, a little.
                NpcTraits.Shape(p, "trust", weight >= 10 ? 2 : weight > 0 ? 1 : weight <= -15 ? -3 : -2, null);
                NpcSimStore.MarkDirty();
                Debug.Log("NPC Minds treatment: " + p.Name + " - the player " + what + " (" + kind + ", " + (weight > 0 ? "+" : "") + weight + ").");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds treatment: " + ex.Message);
            }
        }

        /// <summary>Gold the player really handed over: how much it means goes by the size of the gift.</summary>
        public static void GaveGold(NpcProfile p, int amount)
        {
            if (amount > 0)
                Note(p, Gift, Mathf.Min(18, 3 + amount / 5), "gave you " + amount + " gold");
        }

        /// <summary>What all the deeds on record weigh today (-60..60); old ones count less, grave ones fade slower.</summary>
        public static int Sum(NpcProfile p)
        {
            if (p == null)
                return 0;
            LifeState l = NpcSimStore.Life(p);
            if (l.Treated == null || l.Treated.Count == 0)
                return 0;
            int today = NpcProfileStore.CurrentDay(), sum = 0;
            foreach (string row in l.Treated)
            {
                int day, w;
                string kind, text;
                if (!Read(row, out day, out kind, out w, out text))
                    continue;
                int age = today - day;
                bool grave = kind == Threat || kind == Blackmail || kind == SawCrime;
                if (age > OldDays)
                    w = grave ? w / 2 : w / 4;
                else if (age > FreshDays && !grave)
                    w /= 2;
                sum += w;
            }
            return Mathf.Clamp(sum, -MaxSum, MaxSum);
        }

        /// <summary>The deeds on record, newest first, in words the person can use ("3 days ago they gave you 50 gold").</summary>
        public static List<string> Rows(NpcProfile p, int max)
        {
            var rows = new List<string>();
            if (p == null)
                return rows;
            LifeState l = NpcSimStore.Life(p);
            if (l.Treated == null)
                return rows;
            int today = NpcProfileStore.CurrentDay();
            for (int i = l.Treated.Count - 1; i >= 0 && rows.Count < max; i--)
            {
                int day, w;
                string kind, text;
                if (Read(l.Treated[i], out day, out kind, out w, out text) && text.Length > 0)
                    rows.Add(When(today - day) + " they " + text);
            }
            return rows;
        }

        /// <summary>The heaviest deed on record with this sign (+1 good, -1 bad), in words, or "".</summary>
        public static string Heaviest(NpcProfile p, int sign)
        {
            LifeState l = NpcSimStore.Life(p);
            if (l.Treated == null)
                return "";
            int today = NpcProfileStore.CurrentDay(), best = 0;
            string found = "";
            foreach (string row in l.Treated)
            {
                int day, w;
                string kind, text;
                if (Read(row, out day, out kind, out w, out text) && w * sign > best && text.Length > 0)
                {
                    best = w * sign;
                    found = When(today - day) + " they " + text;
                }
            }
            return found;
        }

        /// <summary>The prompt lines: what the player really did to or for this person.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            List<string> rows = Rows(p, 5);
            if (rows.Count == 0)
                return;
            sb.Append("What the player has really done to you or for you (your own life, not hearsay - it decides how far you trust them): ")
              .Append(string.Join("; ", rows.ToArray())).Append(".\n");
        }

        static string When(int age)
        {
            return age <= 0 ? "today" : age == 1 ? "yesterday" : age + " days ago";
        }

        /// <summary>Reads "day|kind|weight|what". False for a row that cannot be read (it is then ignored).</summary>
        public static bool Read(string row, out int day, out string kind, out int weight, out string what)
        {
            day = 0; weight = 0; kind = ""; what = "";
            if (string.IsNullOrEmpty(row))
                return false;
            string[] part = row.Split(new[] { '|' }, 4);
            if (part.Length < 4 || !int.TryParse(part[0], out day) || !int.TryParse(part[2], out weight))
                return false;
            kind = part[1];
            what = part[3];
            return true;
        }
    }
}
