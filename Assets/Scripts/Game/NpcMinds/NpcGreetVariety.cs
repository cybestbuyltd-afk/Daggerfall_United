// NPC Minds - a person does not begin every talk with the same story. The lines this person opened their last
// talks with are kept on their record (what was really said), and the next greeting is told not to open with
// the same subject, news or words again, and from which side to begin this time.
// Reason: the greeting is written from the same memories every time, so the most striking one ("I saw a
// tiger") was told again at every meeting.
using System.Text;

namespace NpcMinds
{
    public static class NpcGreetVariety
    {
        const int Kept = 4, ClipChars = 140;

        static readonly string[] Sides =
        {
            "Begin with what you are doing or thinking about right now, at this hour and in this place.",
            "Begin by asking the player about themselves or what they have done since you last spoke.",
            "Begin with a short plain hello, using the name or word you have for them, and let them speak.",
            "Begin with a short remark about yourself - how your day or your work is going - without retelling anything from those lines.",
            "Begin with a remark about the weather, the hour or the street around you.",
        };

        /// <summary>The greeting that was really said is remembered, the oldest dropped.</summary>
        public static void Said(NpcProfile p, string say)
        {
            if (p == null || string.IsNullOrEmpty(say))
                return;
            if (p.Openers == null)
                p.Openers = new System.Collections.Generic.List<string>();
            p.Openers.Add(NpcProfileStore.Clip(say.Replace("\"", "'"), ClipChars));
            NpcProfileStore.TrimList(p.Openers, Kept);
            NpcProfileStore.MarkDirty();
        }

        static readonly System.Text.RegularExpressions.Regex Named = new System.Text.RegularExpressions.Regex(
            @"\b[A-Z][a-z']+(?:\s+(?:(?:and|of|the)\s+)?[A-Z][a-z']+)+\b");

        // Reason: "do not repeat the subject" was not enough - three greetings in a row still named the same woman
        // and tavern. The people and places named in the earlier openers are listed by name.
        static string Names(NpcProfile p)
        {
            var seen = new System.Collections.Generic.List<string>();
            foreach (string line in p.Openers)
                foreach (System.Text.RegularExpressions.Match m in Named.Matches(line))
                    if (!seen.Contains(m.Value) && seen.Count < 6)
                        seen.Add(m.Value);
            return string.Join(", ", seen.ToArray());
        }

        /// <summary>What the greeting is told, or nothing for a person who has not opened a talk with the player yet.</summary>
        public static string Rule(NpcProfile p)
        {
            if (p == null || p.Openers == null || p.Openers.Count == 0)
                return "";
            var sb = new StringBuilder(" You opened your earlier talks with this player with these lines:");
            foreach (string line in p.Openers)
                sb.Append(" \"").Append(line).Append('"');
            sb.Append(". They have heard all of that. Do NOT open with the same subject, the same piece of news or the same words again - ")
              .Append("nobody tells the same listener the same story at every meeting. This overrides any instruction above to pick up where you left off. ")
              .Append("Tell news only if it happened after your last talk and is not in those lines. ");
            string names = Names(p);
            if (names.Length > 0)
                sb.Append("In this greeting do not mention ").Append(names).Append(" unless the player brings them up first. ");
            // Reason: a small model told only "be different" still picks its favourite memory; a named side to begin from moves it.
            int turn = (p.TimesMet < 0 ? 0 : p.TimesMet) + p.Openers.Count;
            sb.Append(Sides[turn % Sides.Length]);
            return sb.ToString();
        }
    }
}
