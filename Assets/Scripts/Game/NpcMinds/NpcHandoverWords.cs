// NPC Minds - is the player's line handing something over? Only then does the game check the pack and tell the
// person the truth ("nothing changed hands"). Talking ABOUT bringing or giving is not a handover: who was to bring
// the herbs, what somebody promised, what will be brought later.
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcHandoverWords
    {
        // Reason: players type casually and misspell ("here a big diamond for you", "did you recived it"), so a clear
        // handover phrase is enough, and a looser giving word counts when the line also names a thing.
        static readonly Regex Hands = new Regex(
            @"\b(here'?s?\s+(is|are|it|a|an|the|my|your|some|you\s+go)|take\s+(it|this|these|them)|(a|my|as\s+a|your)\s+(gift|present)|gift(ed)?\s+(you|it|this|for)|i\s+(have\s+)?(brought|found|give|gave|hand(ed)?)\b|giving\s+you|hand(ing)?\s+(it|this|you|over))\b",
            RegexOptions.IgnoreCase);
        // Reason: "forget the herbs ... I will wait here" was taken as handing herbs over; "here" alone is a place.
        static readonly Regex Giving = new Regex(@"((^|[.!?;:]\s*)here\b|\bhere(?:'s|\s+(?:is|are|you\s+go|it\s+is|they\s+are))\b|\b(take|gift\w*|present|give|gave|giving|brought|bring|hand\w*|accept|yours|for\s+you)\b)", RegexOptions.IgnoreCase);
        // Reason: "give me my mace back", "sell it to me", "I need to take it back" ask FOR an item - never a handover.
        static readonly Regex AsksBack = new Regex(
            @"\b(back|return|sell|buy|purchase|give\s+me|hand\s+me|pass\s+me|can\s+i\s+(have|get)|let\s+me\s+have|i\s+(want|need)\s+(it|my|the))\b", RegexOptions.IgnoreCase);
        // Reason: "I can go and find one", "do you need me to get it", "I'm gonna bring it" offer to fetch something later - nothing is handed over.
        static readonly Regex WillFetch = new Regex(
            @"\b(i\s+(can|could|will|shall|am\s+going\s+to|am\s+gonna|gonna)|i'?ll|i'?m\s+(going\s+to|gonna)|let\s+me|(want|need|like)\s+me\s+to)\s+(go\s+(and\s+)?|come\s+and\s+)?(find|get|fetch|bring|buy|look|search|gather)\b", RegexOptions.IgnoreCase);
        static readonly Regex HereTake = new Regex(@"\b(here|take)\b", RegexOptions.IgnoreCase);
        static readonly Regex Money = new Regex(@"\b(\d+\s*)?(gold|coins?|septims?|drakes?)\b", RegexOptions.IgnoreCase);
        // Reason: "But you said you're gonna bring the herbs, not me" was read as the player handing herbs over: the
        // person answered "Your hands are empty. Do you take me for a fool?", grew angry and remembered a false claim.
        // When the one who brings or gives is "you" (the person spoken to), the player hands nothing.
        static readonly Regex TheyBring = new Regex(
            @"\b(you|she|he)(?:'re|'ll|'d|'ve)?\s+(?:(?:are|were|was|is|will|would|should|must|said|say|promised|told\s+me|have|had|going|gonna|to|that|you|you're|you'll|you'd)\s+){0,5}(bring\w*|brought|give|gave|giving|hand(ed|ing)?|fetch\w*|get|supply\w*|provid\w*)\b",
            RegexOptions.IgnoreCase);
        // Reason: "not me", "I didn't say I would bring anything" deny a handover - they are not one.
        static readonly Regex Denies = new Regex(
            @"\bnot\s+me\b|\bi\s+(?:didn'?t|did\s+not|never|won'?t|will\s+not|am\s+not|'m\s+not|don'?t|do\s+not|can'?t|cannot)\s+(?:\w+\s+){0,4}(say|said|promis\w*|bring|brought|give|gave|giving|hand\w*|going|gonna|have)\b",
            RegexOptions.IgnoreCase);

        /// <summary>
        /// True when the line hands something over now. clear = a plain handover phrase ("here, take my ...",
        /// "I brought ..."), not only a giving word near a thing.
        /// </summary>
        public static bool IsHandover(string line, out bool clear)
        {
            clear = false;
            if (string.IsNullOrEmpty(line))
                return false;
            bool here = HereTake.IsMatch(line);
            if (Money.IsMatch(line) || AsksBack.IsMatch(line) || WillFetch.IsMatch(line) || NpcHandover.NpcGives.IsMatch(line) || Denies.IsMatch(line))
                return false;
            // Reason: "you said bring herbs - here they are" still hands them over; without "here" or "take" it is talk about who brings.
            if (!here && TheyBring.IsMatch(line))
                return false;
            if (line.Trim().EndsWith("?") && !here)
                return false;
            bool loose = Giving.IsMatch(line) && NpcHandover.Thing.IsMatch(line);
            // Reason: "Here, take my iron mace" names the act as plainly as the fixed phrases do.
            clear = Hands.IsMatch(line) || (loose && here);
            return clear || loose;
        }

        /// <summary>Test help ("-talkshot"): how some lines are read.</summary>
        public static string Test()
        {
            string[] lines =
            {
                "But you said you're gonna bring the herbs, not me.",
                "What are you talking about? I didn't say anything. You just said you're gonna bring the help. So I didn't say I'm gonna bring anything.",
                "You were going to bring the herbs tonight.",
                "I never said I would bring herbs.",
                "Here, take my iron mace.",
                "I brought the herbs you asked for.",
                "You said bring herbs - here they are.",
                "I give you this amulet as a gift.",
            };
            var sb = new System.Text.StringBuilder();
            foreach (string line in lines)
            {
                bool clear;
                bool hands = IsHandover(line, out clear);
                sb.Append("\n  ").Append(hands ? (clear ? "HANDOVER (plain)" : "HANDOVER (loose)") : "talk only").Append(": ").Append(line);
            }
            return sb.ToString();
        }
    }
}
