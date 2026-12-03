// NPC Minds - speaks a reply sentence by sentence while the model is still writing it. Each finished sentence is
// handed to the voice at once, so the next one is ready by the time the one before has been said.
// Reason: only the first sentence used to be spoken early; the rest waited for the whole reply (all its other
// fields) and then for the voice, so people stopped for a second or more after their first sentence.
using System.Text;

namespace NpcMinds
{
    public static class NpcEarlySpeech
    {
        // Reason: a very short piece sounds chopped, so a piece is a sentence (or several) of about this many characters.
        const int MinPiece = 28;
        const string StopEarly = "\u0001";

        /// <summary>Speaks every sentence that is finished and not yet spoken; spoken[0] holds what was handed over so far.</summary>
        public static void Consider(NpcProfile p, string content, string[] spoken)
        {
            if (p == null || spoken == null || spoken.Length == 0)
                return;
            bool closed;
            string say = ReadSay(content, out closed);
            if (string.IsNullOrEmpty(say))
                return;
            say = say.TrimStart();
            if (say.Length == 0 || say == "..." || NpcInCharacter.OutOfCharacter(say))
                return;
            NpcSession session = NpcSession.Current;
            if (session == null || session.Profile != p || !TalkWindowBridge.IsOpen || NpcListen.Listening)
                return;
            string done = spoken[0] ?? "";
            if (!say.StartsWith(done))
                return;
            int end = NextEnd(say, done.Length, closed);
            if (end <= done.Length)
                return;
            string piece = say.Substring(done.Length, end - done.Length).Trim();
            if (piece.Length < (done.Length == 0 ? 8 : 2))
                return;
            if ((spoken[0] ?? "") == StopEarly)
                return;
            // Reason: a sentence the record does not back is not spoken while the rest is still being written.
            if (!NpcTruthStrict.Keep(p, piece, piece))
            {
                NpcSelfCorrect.Cut(p, piece);
                spoken[0] = StopEarly;
                return;
            }
            // Reason: a known person must not start with "stranger"; that line is replaced when the reply is finished
            if (NpcClever.KnowsPlayer(p) && NpcClever.HasStranger(piece))
                return;
            // Reason: a child's answer is checked against the record when it is finished; nothing is said before that.
            if (NpcLifeStage.IsChild(p))
                return;
            spoken[0] = say.Substring(0, end);
            if (done.Length == 0)
                NpcVoice.Say(session, piece);
            else
                NpcVoice.SayMore(session, piece);
        }

        /// <summary>The rest of the reply is spoken after this prefix, without starting the line over.</summary>
        public static void Mark(NpcReply reply, string spoken)
        {
            if (reply == null || string.IsNullOrEmpty(spoken) || string.IsNullOrEmpty(reply.Say))
                return;
            if (spoken == StopEarly)
                return;
            if (reply.Say.StartsWith(spoken))
                reply.AlreadySaid = spoken;
            else if (reply.Say.StartsWith(spoken.TrimEnd()))
                reply.AlreadySaid = spoken.TrimEnd();
        }

        /// <summary>
        /// Where the next piece ends (index after its last character), or "from" when there is nothing to say yet:
        /// the last sentence end that is at least MinPiece characters on, or the end of the field once it is closed.
        /// </summary>
        static int NextEnd(string say, int from, bool closed)
        {
            int best = from;
            for (int i = from; i < say.Length; i++)
            {
                char c = say[i];
                if (c != '.' && c != '!' && c != '?')
                    continue;
                // Reason: "3.5" and "..." are not sentence ends; the next character must be a space (or the field's end).
                bool last = i + 1 == say.Length;
                if (last ? !closed : say[i + 1] != ' ')
                    continue;
                if (i + 1 - from >= MinPiece)
                    best = i + 1;
            }
            if (closed)
                return say.Length;
            return best;
        }

        /// <summary>The "say" field as far as it has arrived; closed when its last quote has.</summary>
        static string ReadSay(string content, out bool closed)
        {
            closed = false;
            if (string.IsNullOrEmpty(content))
                return null;
            int key = content.IndexOf("\"say\"");
            if (key < 0)
                return null;
            int colon = content.IndexOf(':', key + 5);
            if (colon < 0)
                return null;
            int quote = content.IndexOf('"', colon + 1);
            if (quote < 0)
                return null;
            var sb = new StringBuilder();
            for (int i = quote + 1; i < content.Length; i++)
            {
                char c = content[i];
                if (c == '\\')
                {
                    // Reason: half an escape at the end of what has arrived is read when the rest is here.
                    if (i + 1 >= content.Length)
                        break;
                    char n = content[i + 1];
                    if (n == 'u')
                    {
                        // Reason: a curly apostrophe written as \u2019 was read as "\2019"; the spoken opening then
                        // no longer matched the finished line and the whole line was said again from the start.
                        int code;
                        if (i + 5 >= content.Length)
                            break;
                        if (int.TryParse(content.Substring(i + 2, 4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out code))
                            sb.Append((char)code);
                        i += 5;
                        continue;
                    }
                    if (n == 'n' || n == 't' || n == 'r')
                        sb.Append(' ');
                    else
                        sb.Append(n);
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    closed = true;
                    break;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
