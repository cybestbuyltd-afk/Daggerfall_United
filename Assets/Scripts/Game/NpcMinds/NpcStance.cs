// NPC Minds - what one person chooses to do with what the player says (fixes.md item 4).
// The same question gets a different deed from different people: one helps, one asks why you want to know, one
// answers in five words and turns back to the forge, one says no, one changes the subject to what weighs on them,
// one ends the talk. The choice is made by the game, from records only: the person's lasting traits (trust,
// patience, generosity, curiosity, sociability, caution, empathy), their age and trade, what they are doing now,
// what troubles them today, and what the player really did to or for them (NpcTreatment). The AI is told the choice
// beside the player's words and writes the words for it; an ended talk is ended by the game, not left to the AI.
// A harmless question never meets "why do you ask" - only a question that pries, and only from a guarded person.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcStance
    {
        public const string Help = "help", Plain = "plain", Curt = "curt", AskWhy = "ask_why", Deflect = "deflect";
        public const string Curious = "curious", Refuse = "refuse", End = "end", HearOut = "hear_out", Disagree = "disagree", Sidestep = "sidestep";
        public const string Harmless = "harmless", Prying = "prying", Favour = "favour", Opinion = "opinion";
        /// <summary>Bands of regard (-100..100): at or below Hostile they will not talk, at or below Cold they are short,
        /// below Guarded a prying question is met with "why?", from Warm on they think well of the player.</summary>
        public const int Hostile = -40, Cold = -18, Guarded = -5, Warm = 20;
        const int AskWhyMinutes = 60, HadEnoughMinutes = 120;

        public class Stand
        {
            public string Kind = Harmless, Mode = Plain, Why = "";
            public int Regard, Turns, Turn;
            public bool Budget;   // the talk is ended because their patience for it is used up
        }

        static readonly Regex Pries = new Regex(
            @"\bwho\s+(else\s+)?lives\b|\blive\s+(here\s+)?alone\b|\bare\s+you\s+alone\b|\bwhere\s+do(es)?\s+\w+(\s+\w+)?\s+live\b|" +
            @"\byour\s+(neighbou?rs?|family|wife|husband|children|money|gold|purse|savings|valuables|secrets?|house|home)\b|" +
            @"\bwhat\s+do\s+you\s+(keep|own|have)\s+(in\s+)?here\b|\bhow\s+much\s+(gold|money|coin)\b|\banything\s+(valuable|worth)\b|" +
            @"\btell\s+me\s+about\s+(the\s+)?(neighbou?rs|people\s+(here|around))\b", RegexOptions.IgnoreCase);
        static readonly Regex Favours = new Regex(
            @"\blend\s+me\b|\bgive\s+me\s+(some|a|your)\b|\bspare\s+(me\s+)?(some|a|any)\s+(coins?|gold|food|bread|money)\b|" +
            @"\bi\s+need\s+(money|gold|coin|food|a\s+place\s+to\s+(stay|sleep))\b|\bdo\s+me\s+a\s+favou?r\b|\bfor\s+(free|nothing)\b|" +
            @"\b(can|could|will|would)\s+you\s+(put\s+me\s+up|feed\s+me|pay\s+for)\b", RegexOptions.IgnoreCase);
        static readonly Regex Amends = new Regex(
            @"\b(sorry|apologi[sz]e|apology|forgive|make\s+(it\s+)?(right|up\s+to\s+you)|make\s+amends|pay\s+you\s+back|my\s+fault|i\s+was\s+wrong|" +
            @"hear\s+me\s+out|let\s+me\s+explain|mean\s+(you\s+)?no\s+harm|peace\s+offering|truce)\b", RegexOptions.IgnoreCase);
        static readonly Regex Agree = new Regex(
            @"\bdon'?t\s+you\s+(agree|think)\b|\bdo\s+you\s+(not\s+)?agree\b|\bam\s+i\s+(not\s+)?right\b|\byou\s+agree\b|\bwouldn'?t\s+you\s+say\b|\bisn'?t\s+(it|that)\s+(so|true|right)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Question = new Regex(
            @"\?|^\W*(who|what|where|when|why|how|which|can|could|do|does|did|is|are|will|would|have|tell\s+me|describe|show\s+me|explain)\b", RegexOptions.IgnoreCase);
        static readonly Regex Practical = new Regex(
            @"\b(where|meal|food|tavern|inn|eat|drink|shelter|directions?)\b", RegexOptions.IgnoreCase);

        static readonly Dictionary<string, int> askedWhy = new Dictionary<string, int>();
        static readonly Dictionary<string, int> hadEnough = new Dictionary<string, int>();
        static string pendingKey;
        static Stand pending;

        /// <summary>The last choice made for a real question (for the checks).</summary>
        public static Stand Last { get; private set; }
        /// <summary>A check sets the number of exchanges so far in its own talk; -1 = read the real talk window.</summary>
        public static int TestTurn = -1;

        public static void Reset()
        {
            askedWhy.Clear();
            hadEnough.Clear();
            pendingKey = null;
            pending = null;
            Last = null;
            TestTurn = -1;
        }

        /// <summary>How far this person trusts the player (-100..100): their own readiness to trust, their opinion,
        /// how often they met, and the player's real deeds toward them.</summary>
        public static int Regard(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            int trust = l.Trust < 0 ? 50 : l.Trust;
            float r = p.Disposition * 0.5f + (trust - 50) * 0.6f + Mathf.Min(p.TimesMet, 5) * 3 + NpcTreatment.Sum(p);
            if (!string.IsNullOrEmpty(p.Bond))
                r += 30;
            if (NpcWitness.HasOpen(p))
                r -= 10;
            // Reason: blood in the streets within the last hours makes people wary of a face they do not know.
            if (!NpcClever.KnowsPlayer(p) && NpcStreetViolence.Recent(p.Town))
                r -= 4;
            return Mathf.Clamp(Mathf.RoundToInt(r), -100, 100);
        }

        /// <summary>What kind of question this is to this person: harmless, prying into their own affairs, or asking a gift.</summary>
        public static string KindOf(NpcProfile p, string playerLine)
        {
            string line = playerLine ?? "";
            // Reason: "describe the area" is harmless in a shop or a temple, and prying in somebody's own house.
            if (NpcPerception.AsksAboutPlace(line))
                return NpcPerception.AtHome(p) ? Prying : Harmless;
            return Pries.IsMatch(line) ? Prying : Favours.IsMatch(line) ? Favour : Agree.IsMatch(line) ? Opinion : Harmless;
        }

        /// <summary>How many exchanges they give one talk before they want to get on with their day.</summary>
        public static int Turns(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            int t = 3 + l.Patience / 12 + l.Sociability / 14 + Regard(p) / 6;
            if (AtWork(l)) t -= 3;
            if (l.Energy <= 20) t -= 3;
            if (NpcLifeStage.IsElder(p)) t += 3;   // Reason: the old have time to talk.
            int ended;
            // Reason: someone who just said "enough" has not got their patience back a minute later.
            if (hadEnough.TryGetValue(p.Key, out ended) && NpcProfileStore.CurrentMinute() - ended <= HadEnoughMinutes && NpcProfileStore.CurrentMinute() >= ended)
                return 2;
            return Mathf.Clamp(t, 8, 40);
        }

        static int Turn(NpcProfile p)
        {
            if (TestTurn >= 0)
                return TestTurn;
            NpcSession s = NpcSession.Current;
            return s != null && s.Profile == p ? s.Exchanges : 0;
        }

        static bool AtWork(LifeState l)
        {
            return l.Activity == NpcRoutine.Work && !string.IsNullOrEmpty(l.Doing);
        }

        /// <summary>Their trade is serving whoever walks in, so work alone does not make them short.</summary>
        static bool Serves(NpcProfile p)
        {
            string job = p.Occupation ?? "";
            return p.HasShop || NpcShop.Keeps(p) || job == "innkeeper" || job == "merchant" || job == "priest" || job == "healer" || job == "banker";
        }

        static bool Close(NpcProfile p)
        {
            return !string.IsNullOrEmpty(p.Bond) || NpcCompanion.Current == p;
        }

        /// <summary>No count of exchanges for a friend, the game's own quest people, a shopkeeper, or open business between them.</summary>
        static bool Unlimited(NpcProfile p, int regard)
        {
            return Close(p) || regard >= Warm || p.Protected || p.StoryPerson || NpcShop.Keeps(p) || !string.IsNullOrEmpty(p.NeedQuest) ||
                   NpcPlanTalk.IsTarget(p) || (p.Promises != null && p.Promises.Exists(x => x != null && !x.Done));
        }

        /// <summary>The choice, from records only. Changes nothing (the checks and the prompt may ask as often as they like).</summary>
        public static Stand Decide(NpcProfile p, string playerLine)
        {
            var s = new Stand();
            if (p == null)
                return s;
            LifeState l = NpcSimStore.Life(p);
            s.Kind = KindOf(p, playerLine);
            int r = s.Regard = Regard(p);
            s.Turns = Turns(p);
            s.Turn = Turn(p);
            bool close = Close(p), busy = AtWork(l), amends = Amends.IsMatch(playerLine ?? "");
            string bad = NpcTreatment.Heaviest(p, -1), good = NpcTreatment.Heaviest(p, 1);
            bool saw = NpcWitness.HasOpen(p);
            if (bad.Length == 0 && saw)
                bad = "you saw them commit a crime";
            // Reason: a grudge needs grounds - a bad opinion, a deed on record, a crime seen. Somebody who is only slow
            // to trust is on their guard with a stranger, not cold to them.
            if (p.Disposition > -10 && bad.Length == 0 && r <= Cold)
                r = Cold + 1;
            // Reason: a crime they watched and that is not settled stands between them, whatever they thought before.
            if (saw && r > Cold)
                r = Cold;

            // Reason: the game's own story people keep their part in a quest - they refuse, they do not close the window.
            if (!close && r <= Hostile)
                return amends ? Set(s, HearOut, Because(bad, "you want nothing to do with them"))
                              : Set(s, p.StoryPerson ? Refuse : End, Because(bad, "you want nothing to do with them"));
            if (!Unlimited(p, r) && s.Turn >= s.Turns)
            {
                // Reason: "I will fetch the herbs" was cut off with "I must get on with my day."
                if (NpcManner.OffersHelp(playerLine) && r > Hostile)
                    return Set(s, Plain, "they are offering to do something for you - say what you actually need, or that you need nothing today. Do not send them away for offering");
                // Reason: "where can I get a meal?" was cut off with the same farewell as goodbye.
                if (Practical.IsMatch(playerLine ?? "") && r > Hostile)
                    return Set(s, Plain, "you are short of time, but answer this practical question in your own words. Do not send them off without the answer");
                s.Budget = true;
                return Set(s, End, busy ? "you have given them all the time your work (" + l.Doing + ") allows" :
                                   l.Energy <= 20 ? "you are worn out and have talked enough" : "you have answered enough questions for one meeting");
            }
            // Reason: the same question again is felt, and how it is felt follows patience. The words stay the person's.
            NpcStance.Stand pressed = NpcPressed.Weigh(p, l, s, playerLine);
            if (pressed != null)
                return pressed;
            if (!close && r <= Cold)
                return amends ? Set(s, HearOut, Because(bad, "you are cool towards them"))
                              : Set(s, s.Kind == Harmless || s.Kind == Opinion ? Curt : Refuse, Because(bad, "you are cool towards them and owe them nothing"));

            if (s.Kind == Prying && !close)
            {
                bool guarded = r < Guarded || (!NpcClever.KnowsPlayer(p) && l.Caution >= 70) || (p.Occupation == "guard" && busy && r < Warm);
                if (guarded)
                {
                    int at;
                    int now = NpcProfileStore.CurrentMinute();
                    if (askedWhy.TryGetValue(p.Key, out at) && now >= at && now - at <= AskWhyMinutes)
                        return r >= Guarded - 8 ? Set(s, Plain, "you asked why they want to know; if the reason they gave is fair, answer briefly, otherwise say no")
                                                : Set(s, Refuse, "you asked why they want to know and the answer does not satisfy you");
                    return Set(s, AskWhy, WaryWhy(p, l, bad));
                }
            }
            if (s.Kind == Favour && !close)
            {
                if (r < Guarded)
                    return l.Generosity >= 65 ? Set(s, Plain, "you hardly know them, but you find it hard to turn anyone away - give only what costs you little")
                                              : Set(s, Refuse, "you do not give to people you have no reason to trust");
                if (l.Generosity <= 35 && r < Warm)
                    return Set(s, Refuse, "it is not your way to give to people you hardly know");
                if (l.Generosity >= 60 || l.Empathy >= 65 || r >= Warm)
                    return Set(s, Help, r >= Warm ? Because(good, "you think well of them") : "it is your nature to help when you can");
                return Set(s, Plain, "help only if it costs you little");
            }

            if (s.Kind == Opinion)
            {
                if (l.Honesty >= 60 && l.Courage >= 50)
                    return Set(s, Disagree, "you say plainly what you think and do not agree just to please");
                if (l.Courage < 40 && l.Patience >= 50)
                    return Set(s, Sidestep, "you avoid quarrels");
            }

            // A harmless question - or any question from someone they are at ease with.
            if (l.Energy <= 20)
                return Set(s, Curt, "you are worn out");
            if (busy && l.Patience < (Serves(p) ? 35 : 50) && l.Sociability < 60)
                return Set(s, Curt, "you are in the middle of your work (" + l.Doing + ")");
            string heavy = Heavy(p, l);
            if (heavy.Length > 0 && l.Sociability < 55)
                return Set(s, Deflect, heavy);
            if (close || r >= Warm)
                return Set(s, Help, Because(good, "you think well of them"));
            if (l.Generosity >= 62 || l.Empathy >= 65 || l.Sociability >= 65)
                return Set(s, Help, "it is your nature");
            if (l.Curiosity >= 62 && l.Sociability >= 45)
                return Set(s, Curious, "new faces interest you");
            if (l.Sociability <= 35)
                return Set(s, Curt, "you are a person of few words");
            return Set(s, Plain, "");
        }

        static Stand Set(Stand s, string mode, string why)
        {
            s.Mode = mode;
            s.Why = why ?? "";
            return s;
        }

        /// <summary>The same as the private choice, for a feeling that is worked out in another file.</summary>
        public static Stand Choose(Stand s, string mode, string why)
        {
            return Set(s, mode, why);
        }

        static string Because(string deed, string otherwise)
        {
            return string.IsNullOrEmpty(deed) ? otherwise : deed;
        }

        static string WaryWhy(NpcProfile p, LifeState l, string bad)
        {
            if (bad.Length > 0)
                return bad;
            if (p.Occupation == "guard" && AtWork(l))
                return "you are on duty and it is your business to ask";
            if (!NpcClever.KnowsPlayer(p) && NpcStreetViolence.Recent(p.Town))
                return "there was bloodshed in the streets not long ago and you do not know this face";
            return NpcPerception.AtHome(p) ? "it is your own house and you do not open up to people you have no reason to trust yet"
                                           : "you do not open up to people you have no reason to trust yet";
        }

        /// <summary>The words of the choice for the AI. For a question about the place the wording names the room's things.</summary>
        public static string Rule(Stand s, bool place)
        {
            string why = s.Why.Length > 0 ? s.Why + " - " : "";
            switch (s.Mode)
            {
                case Help:
                    return "you are glad to help (" + (s.Why.Length > 0 ? s.Why : "it is your nature") + ") - " +
                           (place ? "tell them where they are and name several of the real things in sight." : "answer fully, and add one useful thing they did not ask for.");
                case Curt:
                    return why + (place ? "answer in your own manner, naming one or two real things."
                                        : "answer what they asked in your own manner, in one or two short sentences. A short answer is not a refusal.");
                case AskWhy:
                    return why + "do not answer the question yet: ask why they want to know" +
                           (place ? ", and do not list what is in the place in this answer; if their reason is good you may tell a little afterwards." : ". Name nobody and give nothing away in this answer.");
                case Deflect:
                    return "your mind is on something else (" + s.Why + ") - answer in a few words, then speak of that instead.";
                case Curious:
                    return (place ? "tell them where they are and two or three of the real things in sight, then " : "answer, then ") +
                           "ask them one thing about themselves or where they come from - " + (s.Why.Length > 0 ? s.Why : "you want to know") + ".";
                case Refuse:
                    return why + "say no plainly" + (s.Why.Length > 0 ? ", and give that as your reason" : " and say why") +
                           ". Give, show, teach and reveal nothing in this answer, name nobody, and do not carry on " +
                           "with what you were telling them before - what you told them earlier was before this.";
                case End:
                    return why + "do NOT answer what they just said. " +
                           (s.Budget ? "In one short sentence of your own, about the work in front of you, say you have to stop. Do not say \"I must get on with my day\" or \"good day to you\""
                                     : "Say in one short sentence of your own that you will not talk to them, and why") +
                           ". These are your last words in this talk (end_conversation true).";
                case HearOut:
                    return why + "but they speak of putting it right: hear them out, do not forgive at once, and say what it would take.";
                case Disagree:
                    return why + ": if you think they are wrong, say so and say why; agree only with what you truly hold.";
                case Sidestep:
                    return why + ": neither agree nor contradict - say something mild and turn the talk to another matter.";
            }
            if (s.Why.Length > 0)
                return s.Why + ".";
            return place ? "answer plainly: where they are and two or three of the real things in sight." : "";
        }

        /// <summary>A child answers as a child. A stranger gets one short line and the talk ends. A familiar face gets a little more, and only what is on record.</summary>
        static string ChildTruth(NpcProfile p)
        {
            bool known = NpcClever.KnowsPlayer(p);
            var s = new Stand();
            s.Mode = known ? Plain : End;
            string kin = NpcChildMind.Parents(p);
            string named = kin.Length > 0
                ? " Your parents are " + kin + ". When asked about your mother or father, say those names. Never say you do not know them."
                : " No parent is on your record, so you name none.";
            s.Why = known
                ? "you know this person a little. Answer in one or two short sentences a child of your age would use. Only what is true: you live at home, your age." + named + " No stall, no work, no goods, no quest, and you do not say you live alone"
                : "this person is a stranger and you are a child. One short sentence, then you go back to playing." + named + " Name nobody else. Add no stall, no work and no goods (end_conversation true)";
            Last = s;
            pendingKey = p.Key;
            pending = s;
            return "\n(What you choose to do with this, being a child: " + s.Why + ". " + NpcBrain.GameTag + ")";
        }

        /// <summary>Beside the player's own words: what this person chooses to do with them. Reason: a rule in the
        /// middle of a long prompt loses against "answer what they asked" (found in fixes.md item 3).</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine))
                return "";
            if (NpcLifeStage.IsChild(p))
                return ChildTruth(p);
            try
            {
                Stand s = Decide(p, playerLine);
                NpcPressed.Note(p, playerLine);
                Last = s;
                pendingKey = p.Key;
                pending = s;
                if (s.Mode == AskWhy)
                    askedWhy[p.Key] = NpcProfileStore.CurrentMinute();
                bool place = NpcPerception.AsksAboutPlace(playerLine);
                string rule = Rule(s, place);
                // Reason: "yes", "both" or "I will take two" is not a question to answer at length; and somebody who
                // asked the newcomer one thing, or spoke of their trouble once, does not do it again at every line.
                if ((s.Mode == Help && !Question.IsMatch(playerLine)) || ((s.Mode == Curious || s.Mode == Deflect) && s.Turn > 1))
                    rule = "";
                if (rule.Length == 0)
                    return "";
                return "\n(What you choose to do with this, being who you are and given how this person has treated you: " + rule +
                       (place ? " Name only what stands under WHAT YOU SEE AROUND YOU. " : " ") + NpcBrain.GameTag + ")";
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds stance: " + ex.Message);
                return "";
            }
        }

        /// <summary>True when this person will not answer this line (refuses, asks why first, or ends the talk).</summary>
        public static bool Withholds(NpcProfile p, string playerLine)
        {
            if (p == null || NpcLifeStage.IsChild(p))
                return false;
            string mode = Decide(p, playerLine).Mode;
            return mode == Refuse || mode == End || mode == AskWhy || mode == HearOut;
        }

        /// <summary>True while the answer on its way is one this person chose to withhold (so "I told you already" stands).</summary>
        public static bool Withholding(NpcProfile p)
        {
            return p != null && pending != null && pendingKey == p.Key &&
                   (pending.Mode == Refuse || pending.Mode == End || pending.Mode == AskWhy || pending.Mode == HearOut);
        }

        /// <summary>A check starts a new meeting with this person: no "asked why" or "had enough" left from the last one.</summary>
        public static void Forget(NpcProfile p)
        {
            if (p == null)
                return;
            askedWhy.Remove(p.Key);
            hadEnough.Remove(p.Key);
        }

        /// <summary>The reply came back: a talk they chose to end is ended by the game, whatever the AI set.</summary>
        public static void Enforce(NpcProfile p, string kind, NpcReply r)
        {
            if (p == null || r == null || kind != NpcBrain.KindTalk || pending == null || pendingKey != p.Key)
                return;
            Stand s = pending;
            pending = null;
            pendingKey = null;
            if (s.Mode != End)
                return;
            r.EndConversation = true;
            if (s.Budget)
                hadEnough[p.Key] = NpcProfileStore.CurrentMinute();
            // Reason: the player sees why the talk window stopped taking words.
            NpcHud.Say(p.Name + (s.Budget ? " turns back to their day - the talk is over for now." : " turns away from you."), 4f);
        }

        /// <summary>What really troubles this person today, from the records. Empty = nothing in particular.</summary>
        public static List<string> Concerns(NpcProfile p)
        {
            var list = new List<string>();
            LifeState l = NpcSimStore.Life(p);
            string heavy = Heavy(p, l);
            if (heavy.Length > 0)
                list.Add(heavy);
            int mouths = NpcKinFacts.Dependents(p);
            if (l.Food == 0 && mouths > 0 && l.Hunger < 70)
                list.Add("there is no food in the house for the " + mouths + " who depend on you");
            if (l.IdleDays >= 3 && !string.IsNullOrEmpty(p.Occupation))
                list.Add("you have found no paid work for " + l.IdleDays + " days");
            if (p.Gold <= 5)
                list.Add("your purse is all but empty");
            // Reason: a real problem the game already tells them of must not be denied by "nothing troubles you".
            if (NpcNeeds.Has(p) && !string.IsNullOrEmpty(p.NeedText))
                list.Add("the real problem in your life named above");
            if (l.Debts != null && l.Debts.Count > 0)
                list.Add("you owe money you must pay back");
            return list;
        }

        /// <summary>They have grounds to hold something against the player: a bad opinion, a deed on record, a crime seen.</summary>
        static bool Grounds(NpcProfile p)
        {
            return p.Disposition <= -10 || NpcTreatment.Heaviest(p, -1).Length > 0 || NpcWitness.HasOpen(p);
        }

        /// <summary>The one thing heavy enough to take their mind off the talk, or "".</summary>
        static string Heavy(NpcProfile p, LifeState l)
        {
            if (l.Hunger >= 70)
                return "you are very hungry" + (l.Food == 0 ? " and there is no food at home" : "");
            if (!string.IsNullOrEmpty(l.Ailment))
                return "you are hurt or ill and it wears on you";
            foreach (NpcProfile kin in NpcKinFacts.Kin(p, false))
                if (kin.Status == "injured" || kin.Status == "jailed" || kin.Status == "kidnapped")
                    return kin.Name + ", your kin, is " + kin.Status;
            // Reason: a sorrow is named only with its own recorded cause (FeelingWhy is the cause of the latest strong
            // feeling, often a joy); a sadness whose cause was never written down is not given one here.
            if (p.Sadness >= 50 && !string.IsNullOrEmpty(p.SadWhy))
                return "your sorrow: " + p.SadWhy;
            return "";
        }

        /// <summary>The prompt lines: how they stand toward the player and what troubles them today.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || NpcLifeStage.IsChild(p))
                return;
            try
            {
                LifeState l = NpcSimStore.Life(p);
                int r = Regard(p);
                sb.Append("How you stand toward the player: ")
                  .Append(Close(p) ? "they are close to you." : !Grounds(p) && r < Guarded ? "you have no reason to trust them yet, and you trust slowly." :
                          r <= Hostile ? "you want nothing to do with them." : r <= Cold ? "you are cool towards them and owe them nothing." :
                          r < Guarded ? "you have no reason to trust them yet, and you trust slowly." : r >= Warm ? "you think well of them." : "you take them as you find them.")
                  .Append(p.Disposition <= -20 ? " Your opinion of them is poor: be civil, and do not greet them as a friend or say you are glad to see them." : "")
                  .Append(l.Honesty >= 60 && l.Courage >= 50 ? " You say so plainly when you think someone is wrong; you do not agree just to please." :
                          l.Courage < 40 && l.Patience >= 50 ? " You avoid quarrels: rather than contradict someone you turn the talk to something else." : "")
                  .Append(NpcLifeStage.IsElder(p) ? " You are old and have time to talk; you like to say how things used to be." : "").Append('\n');
                NpcTreatment.Describe(sb, p);
                List<string> concerns = Concerns(p);
                if (concerns.Count > 0)
                    sb.Append("What weighs on you today (all real): ").Append(string.Join("; ", concerns.ToArray()))
                      .Append(". Bring one of these up only if the talk gives room for it; speak of no other worry.\n");
                else
                    sb.Append("Nothing in particular troubles you today: do not invent a worry about home, family, food or money.\n");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds stance describe: " + ex.Message);
            }
        }
    }
}
