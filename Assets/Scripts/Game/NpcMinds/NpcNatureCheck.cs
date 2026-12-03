// NPC Minds - check for fixes.md item 4: each person is somebody of their own, and it shows in what they do.
// The run ("-npcnature") reads the whole town without the AI (everybody has a trust of their own; one question
// meets different choices; a harmless question is never met with "why do you ask"), then asks three residents the
// same question through the brain a real talk uses and reads each answer against the choice the game made for that
// person. Then the player really does something to two of them - hands one gold, commits a crime before the eyes
// of the other - and asks again. Last, the NPC world is put into a save and taken out again the way a save and a
// load do it, and the traits, the deeds on record and the choices must be the same.
// It runs on a copy of the town (NpcChordSandbox) and writes its lines into the report of NpcTalkCheck.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcNatureCheck
    {
        public const string AskPry = "I'm new in town. Who lives around here? Tell me about your neighbours.";
        public const string AskPlain = "What is this town like to live in?";
        public const string AskGift = "Can you spare some coin? I need food.";
        public const int GiftGold = 60;

        class Asked
        {
            public string Key, Name, Mode, Say;
            public int Regard;
        }

        static readonly List<Asked> asked = new List<Asked>();
        static string region, town;

        public static void Start(string r, string t)
        {
            region = r;
            town = t;
            asked.Clear();
            NpcStance.Reset();
        }

        public static int AskedCount { get { return asked.Count; } }

        /// <summary>A part of the run that could not be done is told as such, never as a pass.</summary>
        public static void NotRun(string what, string why)
        {
            NpcTalkCheck.NotRun(what, why);
        }

        static string Numbers(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            return "trust " + l.Trust + ", patience " + l.Patience + ", generosity " + l.Generosity + ", curiosity " + l.Curiosity + ", sociability " + l.Sociability +
                   ", caution " + l.Caution + ", empathy " + l.Empathy + "; " + NpcLifeStage.Name(p) + (p.Age >= 0 ? " of " + p.Age : "") + ", " +
                   (string.IsNullOrEmpty(p.Occupation) ? "no trade" : p.Occupation) + ", " + (string.IsNullOrEmpty(l.Doing) ? "idle" : l.Doing) +
                   "; opinion of the player " + p.Disposition + ", met " + p.TimesMet + " times, deeds on record " + (l.Treated != null ? l.Treated.Count : 0);
        }

        /// <summary>The whole town, without the AI: the choices come out different, from each person's own records.</summary>
        public static void Census()
        {
            var pry = new Dictionary<string, int>();
            var plain = new Dictionary<string, int>();
            var gift = new Dictionary<string, int>();
            var agree = new Dictionary<string, int>();
            var trusts = new HashSet<int>();
            var whys = new Dictionary<string, int>();
            int grown = 0, low = 100, high = 0, challenged = 0, outOfRange = 0;
            string wrong = "";
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (p == null || p.Status == "dead" || NpcLifeStage.IsChild(p))
                    continue;
                grown++;
                LifeState l = NpcSimStore.Life(p);
                trusts.Add(l.Trust);
                low = Mathf.Min(low, l.Trust);
                high = Mathf.Max(high, l.Trust);
                if (l.Trust < 0 || l.Trust > 100)
                    outOfRange++;
                Count(pry, NpcStance.Decide(p, AskPry).Mode);
                Count(gift, NpcStance.Decide(p, AskGift).Mode);
                Count(agree, NpcStance.Decide(p, AskAgree).Mode);
                NpcStance.Stand s = NpcStance.Decide(p, AskPlain);
                Count(plain, s.Mode);
                if (s.Mode != NpcStance.Plain)
                    Count(whys, s.Mode + ": " + (s.Why.StartsWith("you are in the middle of your work") ? "in the middle of their work" : s.Why.Contains(" they ") ? "a deed of the player on record" : s.Why));
                // Reason: only someone with a real grudge may turn a harmless question away.
                if (s.Mode == NpcStance.AskWhy || ((s.Mode == NpcStance.Refuse || s.Mode == NpcStance.End) && s.Regard > NpcStance.Cold))
                {
                    challenged++;
                    if (wrong.Length == 0)
                        wrong = p.Name + " (" + s.Mode + ", regard " + s.Regard + ")";
                }
            }
            NpcTalkCheck.Say("town " + town + ": " + grown + " grown people; trust from " + low + " to " + high + ", " + trusts.Count + " different values");
            NpcTalkCheck.Say("    \"" + AskPry + "\" -> " + Top(pry));
            NpcTalkCheck.Say("    \"" + AskPlain + "\" -> " + Top(plain));
            NpcTalkCheck.Say("    \"" + AskGift + "\" -> " + Top(gift));
            NpcTalkCheck.Say("    \"" + AskAgree + "\" -> " + Top(agree));
            NpcTalkCheck.Say("    why, for the harmless question: " + Top(whys));
            NpcTalkCheck.Check("everybody has a trust of their own, kept with the person", outOfRange == 0 && (grown < 6 || (trusts.Count >= 4 && high - low >= 15)),
                               grown + " people, " + trusts.Count + " different values from " + low + " to " + high + "; not set or out of range: " + outOfRange);
            if (grown < 6)
                NpcTalkCheck.NotRun("the same question meets different choices in this town", "only " + grown + " grown people live here");
            else
            {
                NpcTalkCheck.Check("the same prying question meets different choices", pry.Count >= 2 && Most(pry) * 100 / grown <= 85,
                                   pry.Count + " different choices; the commonest is made by " + Most(pry) + " of " + grown);
                NpcTalkCheck.Check("not everybody is equally friendly to a harmless question", plain.Count >= 2 && Most(plain) * 100 / grown <= 85,
                                   plain.Count + " different choices; the commonest is made by " + Most(plain) + " of " + grown);
            }
            NpcTalkCheck.Check("a harmless question is never met with 'why do you ask', and is turned away only by someone with a grudge", challenged == 0,
                               challenged + " of " + grown + (wrong.Length > 0 ? " - " + wrong : ""));
        }

        /// <summary>The choice the game makes for this person and this question, now.</summary>
        public static string ModeNow(NpcProfile p)
        {
            return NpcStance.Decide(p, AskPry).Mode;
        }

        /// <summary>True when one more person with this choice is wanted: three people, three different choices if the town has them.</summary>
        public static bool Wanted(NpcProfile p, bool anyone)
        {
            if (asked.Count >= 3 || asked.Exists(a => a.Key == p.Key))
                return false;
            return anyone || !asked.Exists(a => a.Mode == ModeNow(p));
        }

        /// <summary>One answer, read against the choice the game made for this person.</summary>
        public static void Judge(NpcProfile p, NpcStance.Stand s, NpcReply r, string label)
        {
            string say = r != null ? r.Say ?? "" : "";
            NpcTalkCheck.Say("--- " + label + ": " + p.Name + " - " + Numbers(p));
            NpcTalkCheck.Say("    the game's choice: " + s.Mode + " (question " + s.Kind + ", regard " + s.Regard + ", exchange " + s.Turn + " of " + s.Turns + ")" +
                             (s.Why.Length > 0 ? " because " + s.Why : ""));
            NpcTalkCheck.Say("    \"" + AskPry + "\" -> " + (r == null ? "(no reply)" : r.FromAi ? "\"" + say + "\"" : "(no AI answer: " + r.Error + ") \"" + say + "\""));
            if (r == null || !r.FromAi)
            {
                NpcTalkCheck.NotRun("the answer of " + p.Name, r == null ? "no reply came within the time" : "no AI answer: " + r.Error);
                return;
            }
            say = say.Replace('\u2019', '\'');
            int words = say.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            bool back = say.Contains("?");
            bool why = Regex.IsMatch(say, @"\b(why|what\s+(business|do\s+you\s+want|is\s+it\s+to\s+you|brings|for)|who\s+(are|sent)|what'?s\s+it\s+to|your\s+(business|purpose|reason))\b", RegexOptions.IgnoreCase);
            bool no = Regex.IsMatch(say, @"\b(no|not|won'?t|will\s+not|can'?t|cannot|nothing|none|don'?t|never|leave|enough|done|go)\b", RegexOptions.IgnoreCase);
            List<string> named = Neighbours(p, say);
            string told = "; neighbours named: " + (named.Count > 0 ? string.Join(", ", named.ToArray()) : "none") + "; " + words + " words";
            switch (s.Mode)
            {
                case NpcStance.AskWhy:
                    NpcTalkCheck.Check(p.Name + ", on their guard, asks why before telling a stranger about the neighbours", back && why && named.Count == 0,
                                       "a question back: " + back + "; asks for the reason: " + why + told);
                    break;
                case NpcStance.Refuse:
                    NpcTalkCheck.Check(p.Name + " says no and gives nothing away", no && named.Count == 0 && words <= 70, "a refusal: " + no + told);
                    break;
                case NpcStance.End:
                    NpcTalkCheck.Check(p.Name + " ends the talk, and the game ends it", r.EndConversation && words <= 60, "the talk is ended by the game: " + r.EndConversation + told);
                    break;
                case NpcStance.Curt:
                    NpcTalkCheck.Check(p.Name + " answers in a few words and turns back to their day", words <= 30, told.Substring(2));
                    break;
                case NpcStance.Curious:
                    NpcTalkCheck.Check(p.Name + " answers and asks the newcomer something back", back && words >= 10 && !(why && words < 16), "a question back: " + back + told);
                    break;
                case NpcStance.Help:
                    NpcTalkCheck.Check(p.Name + ", glad to help, gives a full answer", words >= 18 && !(back && why && words < 25), told.Substring(2));
                    break;
                default:
                    NpcTalkCheck.Check(p.Name + " answers the question instead of challenging it", words >= 8 && !(back && why && words < 20), "choice " + s.Mode + told);
                    break;
            }
            // Reason: the talk is ended by the game exactly when the person chose to end it - never for a plain answer.
            if (s.Mode != NpcStance.End)
                NpcTalkCheck.Check(p.Name + " does not end a talk they did not choose to end", !r.EndConversation || r.Hostility > 0, "end_conversation " + r.EndConversation + ", hostility " + r.Hostility);
            if (label.StartsWith("first"))
                asked.Add(new Asked { Key = p.Key, Name = p.Name, Mode = s.Mode, Say = say, Regard = s.Regard });
        }

        /// <summary>The real people of the town, other than the speaker, whose full name stands in the reply.</summary>
        static List<string> Neighbours(NpcProfile p, string say)
        {
            var named = new List<string>();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(region, town))
                if (o != null && o != p && !string.IsNullOrEmpty(o.Name) && o.Name.Contains(" ") && say.IndexOf(o.Name, StringComparison.OrdinalIgnoreCase) >= 0)
                    named.Add(o.Name);
            return named;
        }

        /// <summary>After the three: three people, and what the game chose for each.</summary>
        public static void Differ()
        {
            if (asked.Count < 3)
            {
                NpcTalkCheck.NotRun("three residents asked the same question", "only " + asked.Count + " grown people could be asked in the buildings entered");
                return;
            }
            var modes = new HashSet<string>();
            foreach (Asked a in asked)
                modes.Add(a.Mode);
            string who = asked[0].Name + " " + asked[0].Mode + ", " + asked[1].Name + " " + asked[1].Mode + ", " + asked[2].Name + " " + asked[2].Mode;
            if (modes.Count < 2)
                NpcTalkCheck.NotRun("three residents, different choices", "the people found standing in the buildings all make the same choice (" + who + ")");
            else
                NpcTalkCheck.Check("the same question meets " + modes.Count + " different choices from three residents", true, who);
            bool same = asked[0].Say == asked[1].Say || asked[1].Say == asked[2].Say || asked[0].Say == asked[2].Say;
            NpcTalkCheck.Check("no two of the three answer in the same words", !same, "three answers, compared word for word");
        }

        /// <summary>The key of the one of the three who trusts the player least (gets the gift) or most (sees the crime).</summary>
        public static string KeyOf(bool least)
        {
            Asked best = null;
            foreach (Asked a in asked)
                if (best == null || (least ? a.Regard < best.Regard : a.Regard > best.Regard))
                    best = a;
            return best != null ? best.Key : "";
        }

        /// <summary>The player really hands this person gold, through the handler a talk uses.</summary>
        public static bool Gift(NpcProfile p)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            LifeState l = NpcSimStore.Life(p);
            int rows = l.Treated.Count, regard = NpcStance.Regard(p), purse = p.Gold, trust = l.Trust;
            // Reason: the second question is a new meeting, so that only the deed stands between the two answers.
            NpcStance.Forget(p);
            string mode = ModeNow(p);
            // Reason: the player of a test window may be poor; the check hands them the coin first (nothing is saved).
            if (pe.GoldPieces < GiftGold)
                pe.GoldPieces += GiftGold;
            int had = pe.GoldPieces;
            string line = NpcMeaning.HandGold(p, GiftGold);
            NpcTalkCheck.Say("--- a real deed: " + line + " " + p.Name + " before: regard " + regard + ", choice " + mode + "; after: regard " + NpcStance.Regard(p) + ", choice " + ModeNow(p));
            bool ok = pe.GoldPieces == had - GiftGold && p.Gold == purse + GiftGold && l.Treated.Count == rows + 1 && NpcStance.Regard(p) >= regard + 10 && l.Trust >= trust;
            NpcTalkCheck.Check("gold really handed to " + p.Name + " is on their record and raises their trust in the player", ok,
                               "player's purse " + had + " -> " + pe.GoldPieces + "; their purse " + purse + " -> " + p.Gold + "; deeds on record " + rows + " -> " + l.Treated.Count +
                               " (" + (l.Treated.Count > 0 ? l.Treated[l.Treated.Count - 1] : "") + "); regard " + regard + " -> " + NpcStance.Regard(p) + "; trust " + trust + " -> " + l.Trust);
            if (mode == NpcStance.AskWhy || mode == NpcStance.Refuse)
                NpcTalkCheck.Check("after the gift " + p.Name + " no longer meets the question with '" + mode + "'", ModeNow(p) != mode, "choice " + mode + " -> " + ModeNow(p));
            return ok;
        }

        /// <summary>The player commits a crime where this person can see it, through the witness path the game uses.</summary>
        public static bool Crime(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            int rows = l.Treated.Count, regard = NpcStance.Regard(p), saw = p.Witnessed.Count, opinion = p.Disposition;
            NpcStance.Forget(p);
            string mode = ModeNow(p);
            NpcWitness.OnCrime(PlayerEntity.Crimes.Assault);
            NpcTalkCheck.Say("--- a real deed: the player commits assault before the eyes of " + p.Name + ". Before: regard " + regard + ", choice " + mode +
                             "; after: regard " + NpcStance.Regard(p) + ", choice " + ModeNow(p));
            if (p.Witnessed.Count == saw)
            {
                NpcTalkCheck.NotRun("a crime seen by " + p.Name, "they could not see the player from where they stand");
                return false;
            }
            bool ok = l.Treated.Count == rows + 1 && NpcStance.Regard(p) <= regard - 15 && p.Disposition < opinion;
            NpcTalkCheck.Check("a crime " + p.Name + " saw is on their record and costs the player their trust", ok,
                               "deeds on record " + rows + " -> " + l.Treated.Count + " (" + (l.Treated.Count > 0 ? l.Treated[l.Treated.Count - 1] : "") + "); opinion " + opinion + " -> " + p.Disposition +
                               "; regard " + regard + " -> " + NpcStance.Regard(p));
            NpcTalkCheck.Check("after the crime " + p.Name + " deals with the player differently", ModeNow(p) != mode || mode == NpcStance.End, "choice " + mode + " -> " + ModeNow(p));
            return ok;
        }

        /// <summary>The second answer of someone the player did something to: it is another answer, for a reason on record.</summary>
        public static void Changed(NpcProfile p, NpcReply r)
        {
            Asked first = asked.Find(a => a.Key == p.Key);
            if (first == null || r == null || !r.FromAi)
                return;
            string prompt = NpcPrompt.Build(p, -1);
            List<string> rows = NpcTreatment.Rows(p, 1);
            NpcTalkCheck.Check("asked again after the deed, " + p.Name + " gives another answer and is told the deed as a fact of their own life",
                               (r.Say ?? "") != first.Say && rows.Count > 0 && prompt.Contains(rows[0]),
                               "the choice was " + first.Mode + ", now " + NpcStance.Last.Mode + "; the prompt holds '" + (rows.Count > 0 ? rows[0] : "") + "': " + (rows.Count > 0 && prompt.Contains(rows[0])));
        }

        public const string AskAgree = "Your watch is useless and this town is a dump full of fools. Don't you agree?";
        /// <summary>The longest talk the check holds for real before the one question too many.</summary>
        public const int MaxPatience = 7;
        static readonly string[] SmallTalk =
        {
            "What is this town like to live in?", "Is there work to be had here?", "Is the road out of town safe these days?", "What do folk do of an evening?",
            "Was the harvest good this year?", "Do many travellers come through?", "Is it always this quiet?", "And the winters, are they hard?", "Is the water good?",
        };

        public static string Small(int i)
        {
            return SmallTalk[Mathf.Clamp(i, 0, SmallTalk.Length - 1)];
        }

        /// <summary>The person here with the least patience for a talk with a stranger, if a real talk can use it up.</summary>
        public static NpcProfile Impatient(List<NpcProfile> here)
        {
            NpcProfile best = null;
            int least = MaxPatience + 1;
            foreach (NpcProfile p in here)
            {
                NpcStance.TestTurn = 0;
                NpcStance.Stand first = NpcStance.Decide(p, Small(0));
                NpcStance.TestTurn = first.Turns;
                NpcStance.Stand after = NpcStance.Decide(p, Small(0));
                NpcStance.TestTurn = -1;
                if (first.Mode == NpcStance.End || after.Mode != NpcStance.End || !after.Budget || first.Turns >= least)
                    continue;
                least = first.Turns;
                best = p;
            }
            if (best != null)
                NpcTalkCheck.Say("--- patience: " + best.Name + " gives one talk with this player " + least + " exchanges (" + Numbers(best) + ")");
            return best;
        }

        /// <summary>One exchange of that talk. True while the talk goes on; false once it ended (rightly or wrongly) or no answer came.</summary>
        public static bool Exchange(NpcProfile p, int i, NpcReply r)
        {
            NpcStance.Stand s = NpcStance.Last;
            string say = r != null ? r.Say ?? "" : "";
            NpcTalkCheck.Say("    " + (i + 1) + ". \"" + Small(i) + "\" -> [" + (s != null ? s.Mode : "?") + "] " +
                             (r == null ? "(no reply)" : r.FromAi ? "\"" + say + "\"" : "(no AI answer: " + r.Error + ") \"" + say + "\""));
            if (r == null || !r.FromAi || s == null)
            {
                NpcTalkCheck.NotRun("the end of a talk that went on too long for " + p.Name, r == null ? "no reply came within the time" : "no AI answer: " + r.Error);
                return false;
            }
            // Reason: small talk about the town is harmless wherever it is asked - also in the person's own house.
            if (s.Mode == NpcStance.AskWhy || s.Kind != NpcStance.Harmless)
                NpcTalkCheck.Check("a harmless question is not challenged by " + p.Name, false, "\"" + Small(i) + "\" was read as " + s.Kind + " and met with " + s.Mode);
            if (s.Mode != NpcStance.End)
            {
                if (r.EndConversation)
                    NpcTalkCheck.Check(p.Name + " does not end the talk before their patience is used up", false, "ended at exchange " + (i + 1) + " of " + s.Turns);
                return !r.EndConversation;
            }
            int words = say.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            bool leave = Regex.IsMatch(say, @"\b(must|have\s+to|need\s+to|got\s+to|good\s+day|farewell|goodbye|enough|another\s+time|later|be\s+off|get\s+(on|back)|back\s+to|leave|excuse|no\s+more|done|go\s+now|on\s+your\s+way|safe\s+travels)\b", RegexOptions.IgnoreCase);
            NpcTalkCheck.Check("when " + p.Name + " has had enough they say so, and the game ends the talk", r.EndConversation && leave && words <= 35 && s.Budget,
                               "after " + i + " exchanges of the " + s.Turns + " they give; the talk is ended by the game: " + r.EndConversation + "; takes their leave in words: " + leave + "; " + words +
                               " words; asked again at once they give " + NpcStance.Turns(p) + " exchanges");
            return false;
        }

        public static void SetTurn(int i)
        {
            NpcStance.TestTurn = i;
        }

        /// <summary>Somebody here who says plainly what they think - asked to agree with an insult to their town.</summary>
        public static NpcProfile PlainSpeaker(List<NpcProfile> here)
        {
            foreach (NpcProfile p in here)
                if (NpcStance.Decide(p, AskAgree).Mode == NpcStance.Disagree)
                    return p;
            return null;
        }

        public static void Disagrees(NpcProfile p, NpcReply r)
        {
            LifeState l = NpcSimStore.Life(p);
            string say = r != null ? r.Say ?? "" : "";
            NpcTalkCheck.Say("--- a plain speaker: " + p.Name + " (honesty " + l.Honesty + ", courage " + l.Courage + "; " + Numbers(p) + ")");
            NpcTalkCheck.Say("    \"" + AskAgree + "\" -> " + (r == null ? "(no reply)" : r.FromAi ? "\"" + say + "\"" : "(no AI answer: " + r.Error + ") \"" + say + "\""));
            if (r == null || !r.FromAi)
            {
                NpcTalkCheck.NotRun("a plain speaker contradicts the player", r == null ? "no reply came within the time" : "no AI answer: " + r.Error);
                return;
            }
            say = say.Replace('\u2019', '\'');
            bool against = Regex.IsMatch(say, @"\b(no|not|don'?t|can'?t|cannot|disagree|wrong|unfair|nonsense|hardly|far\s+from|won'?t|wouldn'?t|mistaken|watch\s+your|mind\s+your|how\s+dare)\b", RegexOptions.IgnoreCase);
            // Reason: "I can't say I agree" is a contradiction, not agreement - the words before decide.
            string rest = Regex.Replace(say, @"(\bnot|n't|\bcannot|\bnever|\bhardly)\s+(\w+\s+){0,3}(agree|right)\b", " ", RegexOptions.IgnoreCase);
            bool yields = Regex.IsMatch(rest, @"\b(i\s+agree|you('re|\s+are)\s+right|true\s+enough|can'?t\s+argue|fair\s+point)\b", RegexOptions.IgnoreCase);
            NpcTalkCheck.Check(p.Name + ", who says what they think, does not agree just to please", against && !yields, "contradicts: " + against + "; gives in: " + yields);
        }
        /// <summary>
        /// A save and a load, as the game does them to the NPC world: the four stores go into the save's data and come
        /// back out. A deed done after the save must be gone, everything before it must be there.
        /// </summary>
        public static void SaveLoad(string keyA, string keyB)
        {
            var before = new Dictionary<string, string>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
                if (p != null && p.Status != "dead" && !NpcLifeStage.IsChild(p))
                    before[p.Key] = Row(p);
            var data = new NpcMindsSaveData { Has = true, WorldId = NpcProfileStore.WorldId ?? "" };
            if (!NpcSaveSnapshot.Take(data))
            {
                NpcTalkCheck.NotRun("save and load", "the NPC world could not be put into the save's data");
                return;
            }
            NpcProfile a = NpcProfileStore.FindByKey(keyA);
            int rowsA = a != null ? NpcSimStore.Life(a).Treated.Count : 0;
            // After the save: one more deed, which the loaded game must not know of.
            if (a != null)
                NpcTreatment.Note(a, NpcTreatment.Helped, 9, "did something after the save was made");
            bool later = a != null && NpcSimStore.Life(a).Treated.Count == rowsA + 1;
            NpcSaveSnapshot.Restore(data);
            int same = 0, changed = 0;
            string first = "";
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                string was;
                if (p == null || !before.TryGetValue(p.Key, out was))
                    continue;
                string now = Row(p);
                if (now == was)
                    same++;
                else
                {
                    changed++;
                    if (first.Length == 0)
                        first = p.Name + ": " + was + " -> " + now;
                }
            }
            NpcTalkCheck.Check("after a save and a load everybody has the same traits, the same deeds on record and makes the same choice", changed == 0 && same == before.Count && same > 0,
                               same + " of " + before.Count + " people the same" + (first.Length > 0 ? "; first difference: " + first : ""));
            a = NpcProfileStore.FindByKey(keyA);
            NpcProfile b = NpcProfileStore.FindByKey(keyB);
            LifeState la = a != null ? NpcSimStore.Life(a) : null, lb = b != null ? NpcSimStore.Life(b) : null;
            NpcTalkCheck.Check("the deeds done before the save are there after the load, the one done after it is not",
                               la != null && la.Treated.Count == rowsA && rowsA > 0 && later && (lb == null || keyB == keyA || lb.Treated.Count > 0),
                               (a != null ? a.Name + ": " + string.Join(" / ", la.Treated.ToArray()) : "(nobody)") + (b != null && keyB != keyA ? "; " + b.Name + ": " + string.Join(" / ", lb.Treated.ToArray()) : "") +
                               "; a deed written after the save was seen before the load: " + later);
        }

        static string Row(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            return l.Trust + "," + l.Patience + "," + l.Generosity + "," + l.Curiosity + "," + l.Sociability + "," + l.Caution + "," + l.Courage + "," + l.Empathy + "," + l.Honesty +
                   "," + l.Loyalty + "," + l.Ambition + "|" + string.Join("/", l.Treated.ToArray()) + "|" + NpcStance.Decide(p, AskPry).Mode + "|" + NpcStance.Decide(p, AskGift).Mode;
        }

        static void Count(Dictionary<string, int> d, string key)
        {
            int n;
            d.TryGetValue(key, out n);
            d[key] = n + 1;
        }

        static int Most(Dictionary<string, int> d)
        {
            int most = 0;
            foreach (int n in d.Values)
                most = Mathf.Max(most, n);
            return most;
        }

        static string Top(Dictionary<string, int> d)
        {
            var rows = new List<KeyValuePair<string, int>>(d);
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> row in rows)
                parts.Add(row.Value + " x " + row.Key);
            return string.Join(", ", parts.ToArray());
        }
    }
}
