// NPC Minds - claims about a shared past ("you told me the other day...", "don't you remember me?"). Only what the
// NPC's own memories and talk hold really happened; a stranger who invents a past is told plainly they are not recalled.
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcPastCheck
    {
        static readonly Regex Claim = new Regex(
            @"\b(remember\s+me|you\s+(told|asked|said|promised|wanted|needed|gave|owe)\b|we\s+(met|talked|spoke|agreed)|last\s+time|the\s+other\s+day|you\s+know\s+me|we'?ve\s+met)",
            RegexOptions.IgnoreCase);

        /// <summary>"Did you give me the potion?": what this NPC really gave the stranger, from the game's own notes, or "".</summary>
        public static string GaveTruth(NpcProfile p, string playerLine)
        {
            if (p == null || p.Chat == null || string.IsNullOrEmpty(playerLine) || !NpcHandover.NpcGives.IsMatch(playerLine))
                return "";
            string mark = p.Name + " really gave the stranger ";
            var given = new System.Collections.Generic.List<string>();
            foreach (string c in p.Chat)
            {
                int at = c.IndexOf(mark, System.StringComparison.Ordinal);
                if (at >= 0)
                    given.Add(c.Substring(at + mark.Length).TrimEnd('.'));
            }
            return given.Count > 0
                ? "\n(The truth the game knows: you really gave the stranger " + string.Join(", ", given.ToArray()) + " - it is in their pack now, not yours. " + NpcBrain.GameTag + ")"
                : "\n(The truth the game knows: you have given the stranger NOTHING yet. Say so honestly. " + NpcBrain.GameTag + ")";
        }

        /// <summary>A truth line when the player claims a shared past, or "".</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || !Claim.IsMatch(playerLine))
                return "";
            // Reason: "(later)" marks a talk that ended and resumed - before that line, every chat is from this meeting.
            bool metBefore = (p.Memories != null && p.Memories.Count > 0) || (p.Chat != null && p.Chat.Exists(c => c.StartsWith("(later)")));
            if (!metBefore)
                return "\n(The truth the game knows: you have NEVER met or spoken with this stranger before today. Whatever past they claim " +
                       "did not happen - say plainly and politely that you do not recall them or it; never play along. " + NpcBrain.GameTag + ")";
            return "\n(The truth the game knows: only what your memories and earlier talk above say really happened. If they claim something " +
                   "not there, say you do not recall it; never play along. " + NpcBrain.GameTag + ")";
        }
    }
}
