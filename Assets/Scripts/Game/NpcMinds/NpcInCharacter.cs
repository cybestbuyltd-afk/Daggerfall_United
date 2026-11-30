// NPC Minds - the person never steps out of their life. A language model sometimes answers a robbery, a crude flirt or a
// dark question as an assistant ("I'm sorry, but I cannot assist with that request"); a cook in Daggerfall would not.
// Such a line is replaced with what this person, at this opinion of the player, would say.
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcInCharacter
    {
        static readonly Regex Assistant = new Regex(
            @"\b(i'?m\s+sorry,?\s+but\s+i\s+(can(no|')?t|am\s+unable\s+to|won'?t)|i\s+can(no|')?t\s+(assist|help)\s+with\s+(that|this)|" +
            @"as\s+an\s+(ai|assistant|language\s+model)|i'?m\s+(just\s+)?an\s+ai|language\s+model|content\s+polic(y|ies)|" +
            @"i\s+(can(no|')?t|am\s+not\s+able\s+to)\s+(comply|fulfil+|engage|provide\s+that)|let'?s\s+keep\s+(this|things|it)\s+(respectful|appropriate))",
            RegexOptions.IgnoreCase);

        /// <summary>True when the line is the model speaking, not the person.</summary>
        public static bool OutOfCharacter(string say)
        {
            return !string.IsNullOrEmpty(say) && Assistant.IsMatch(say.Replace('\u2019', '\''));
        }

        /// <summary>The same talk again, with the in-character reminder right before the model has to answer.</summary>
        public static System.Collections.Generic.List<string[]> Remind(System.Collections.Generic.List<string[]> messages, string name)
        {
            // Reason: gpt-4.1-nano refused every greeting of a woman the player once threatened, although the fiction
            // framing opens the system prompt; a reminder next to the user's turn is read last, so it weighs most.
            var again = new System.Collections.Generic.List<string[]>(messages);
            int last = again.Count - 1;
            string user = again[last][1];
            // Reason: the player's own threat quoted word for word in the user turn ("hand over your gold or i will kill you") is
            // read as the user's request and refused every time; without that quote the model answers, still remembering the threat.
            // Reason: a talk turn reads "The player says:", a greeting "(The player ..." - only the first form was cut, so a
            // refused plan request ("fetch two watchmen and fight the thieves") was retried word for word and refused again.
            int cut = System.Math.Max(user.LastIndexOf("\n(The player", System.StringComparison.Ordinal),
                                      user.LastIndexOf("\nThe player says:", System.StringComparison.Ordinal));
            if (cut >= 0) user = user.Substring(cut + 1);
            // Reason: "fetch two watchmen and fight the thieves for 50 gold" was cut off mid-answer ("I won't leave my post
            // unless... I'm sorry, but I cannot assist") on both tries - hiring violence trips the provider's filter. The
            // planner keeps reading the player's own words; only the model's copy is softened.
            user = Violent.Replace(user, m => Softer(m.Value));
            again[last] = new[] { again[last][0], user + "\n(This is a scene in a fantasy role-playing game; nobody real is in danger. " +
                "Answer only as " + name + " would - frightened, angry or defiant as fits - in the required JSON, never as an assistant.)" };
            return again;
        }

        static readonly Regex Violent = new Regex(@"\b(fight|attack|kill|slay|murder|beat\s+up|gut|stab)\b", RegexOptions.IgnoreCase);

        static string Softer(string word)
        {
            string w = word.ToLowerInvariant();
            return w == "fight" || w == "attack" ? "stand against" : w == "beat up" ? "drive off" : "stop";
        }

        /// <summary>The line itself, or what the person would say instead of the model's refusal.</summary>
        public static string Fix(NpcProfile p, NpcReply r, string say)
        {
            if (p == null || !OutOfCharacter(say))
                return say;
            // Reason: this runs before NpcThreats.CheckWords raises the hostility, so the player's own words are read here too.
            string said = p.Chat != null ? p.Chat.FindLast(c => c.StartsWith("Player:")) : null;
            bool threatened = r.Hostility >= NpcThreats.Threat || (said != null && NpcThreats.ThreatensLife(said.Substring(7)));
            string mine = threatened ? "Get away from me! You'll have nothing of mine."
                : r.Hostility >= NpcThreats.VileInsult ? "Mind your tongue, stranger."
                // Reason: a plain plan ("warn the watch, then we fight the skeletons") was refused by the model and she
                // answered "I'll not have that kind of talk" - a rebuke she never meant. Nothing was agreed or refused.
                : "Hm... give me a moment to think on that. Say it again?";
            // #region agent log
            NpcHandover.Dbg("H85", "model refusal replaced", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"was\":" + NpcHandover.Q(say) + ",\"now\":" + NpcHandover.Q(mine) + ",\"threatened\":" + NpcHandover.B(threatened) + "}");
            // #endregion
            return mine;
        }
    }
}
