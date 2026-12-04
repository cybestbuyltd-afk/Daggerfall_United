// NPC Minds - keeps a profile's bio, personality, goal and secret real words, never a copied reply-format placeholder
using System;

namespace NpcMinds
{
    public static class NpcProfileTraits
    {
        // Reason: the reply format once read "personality":"short"; the AI copied the word and half a town was "short".
        static readonly string[] Placeholders =
        {
            "short", "short text", "2 sentence life story", "two sentence life story", "life story", "none", "n/a", "unknown", "...",
            "2-4 traits in your own words", "what you want most in life", "one thing you hide",
        };

        public static bool IsPlaceholder(string v)
        {
            string s = (v ?? "").Trim().Trim('"', '.', ' ').ToLowerInvariant();
            return s.Length < 3 || System.Array.IndexOf(Placeholders, s) >= 0;
        }

        /// <summary>The AI's value, or "" when it only echoed the format.</summary>
        public static string Real(string v)
        {
            return IsPlaceholder(v) ? "" : v;
        }

        /// <summary>Gives profiles saved with placeholder traits a seeded trait instead (stable per NPC).</summary>
        public static void Repair(NpcProfile p)
        {
            // Reason: L15 - the player's council record has no character, dream or secret; none is rolled for it.
            if (p == null || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return;
            if (IsPlaceholder(p.Personality) || IsPlaceholder(p.Goal) || IsPlaceholder(p.Secret))
                NpcCharacter.Apply(p, NpcSimStore.Life(p));
        }
    }
}
