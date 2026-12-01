// NPC Minds - small grammar helpers for lines people read: "an alchemist" (not "a alchemist"), and a life goal
// worded for the sentence it stands in. Reason: a goal is stored once ("be known for skill at my trade", "open their
// own shop") but is used both in the town's journal ("X gave up on trying to ...") and in the person's own memory
// ("I gave up my dream to ..."), so one of the two always read wrong.
using System;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcWords
    {
        /// <summary>The word with its article: "an adventurer", "a weaver".</summary>
        public static string A(string word)
        {
            if (string.IsNullOrEmpty(word))
                return "a " + (word ?? "");
            return ("aeiouAEIOU".IndexOf(word[0]) >= 0 ? "an " : "a ") + word;
        }

        static string Bare(string goal)
        {
            string s = (goal ?? "").Trim();
            // Reason: every sentence that uses a goal already ends in "to" ("trying to", "managed to").
            return s.StartsWith("to ", StringComparison.OrdinalIgnoreCase) ? s.Substring(3) : s;
        }

        /// <summary>A goal as the town tells it: "be known for skill at their trade".</summary>
        public static string Third(string goal)
        {
            string s = Bare(goal);
            if (s.Length == 0)
                return s;
            s = Regex.Replace(s, @"\bmyself\b", "themself");
            s = Regex.Replace(s, @"\bmy\b", "their");
            s = Regex.Replace(s, @"\bmine\b", "theirs");
            s = Regex.Replace(s, @"\bme\b", "them");
            s = Regex.Replace(s, @"\bI am\b", "they are");
            s = Regex.Replace(s, @"\bI\b", "they");
            return s;
        }

        /// <summary>A goal as the person tells it: "open my own shop". Only the game's own stock goals are reworded -
        /// in a goal the AI wrote, "their" may well mean other people.</summary>
        public static string First(string goal)
        {
            string s = Bare(goal);
            if (s.Length == 0 || Array.IndexOf(NpcProfileStore.Goals, goal) < 0)
                return s;
            s = Regex.Replace(s, @"\bthemsel(f|ves)\b", "myself");
            s = Regex.Replace(s, @"\btheir\b", "my");
            s = Regex.Replace(s, @"\bthem\b", "me");
            return s;
        }
    }
}
