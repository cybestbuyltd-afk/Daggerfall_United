// NPC Minds - only what is true. The AI is given what really happened (the town journal, real news, its own memories)
// and may tell only that as fact. Every reply is checked sentence by sentence before anyone reads it:
//  - a creature seen near town is made real (NpcSightings spawns it) - or, if Daggerfall has no such creature, cut;
//  - a trip to "the caves" / "the mine" becomes a trip to the nearest real place of that kind, marked on the map;
//  - "X was murdered / robbed / jailed" about a known townsperson stays only if the game recorded it.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTruth
    {
        const int JournalLines = 6, NewsLines = 3;

        static readonly Regex Sentence = new Regex(@"(?<=[.!?])\s+");
        internal static readonly Regex Seen = new Regex(
            @"\b(saw|seen|see|spotted|heard|noticed|found|met|fought|chased|there\s+(is|are|was|were|'s)|roam\w*|prowl\w*|lurk\w*|attack\w*|kill\w*|stalk\w*|howl\w*)\b",
            RegexOptions.IgnoreCase);
        internal static readonly Regex NoSuchCreature = new Regex(
            @"\b(wol(f|ves)|goblins?|trolls?|ogres?|dragons?|deer|fox(es)?|boars?|elves\s+of\s+the\s+wood|kobolds?|minotaurs?|wyverns?)\b",
            RegexOptions.IgnoreCase);
        internal static readonly Regex Trip = new Regex(
            @"\b(came|come|coming|back|returned|got\s+back|been|went|was\s+in|explored)\b.{0,30}\b(caves?|caverns?|crypts?|tombs?|mines?|ruins?|dungeons?|strongholds?|nests?|keeps?|graveyards?|cemetery)\b",
            RegexOptions.IgnoreCase);
        internal static readonly Regex Happened = new Regex(
            @"\b(was|were|got|has\s+been|have\s+been|been)\s+(killed|murdered|slain|robbed|attacked|kidnapped|arrested|jailed|hurt|injured|wounded|poisoned|beaten)\b|\b(died|is\s+dead|vanished|disappeared|went\s+missing)\b",
            RegexOptions.IgnoreCase);

        /// <summary>Prompt: what really happened, and the rule that nothing else is told as fact.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            var facts = new List<string>();
            if (town != null)
                for (int i = town.Journal.Count - 1; i >= 0 && facts.Count < JournalLines; i--)
                {
                    string e = town.Journal[i];
                    int bar = e.IndexOf('|');
                    // Reason: "(told by X)" lines were listed as what really happened, so the next NPC told them as fact.
                    facts.Add((IsReport(e) ? "only said, not confirmed: " : "") + (bar >= 0 ? e.Substring(bar + 1) : e));
                }
            foreach (string n in NpcWorldStore.NewsFor(p.Region, p.Town, NewsLines))
                facts.Add(n);
            sb.Append("WHAT REALLY HAPPENED (the only events you may tell as fact, besides your own memories and what you see now):\n");
            foreach (string f in facts)
                sb.Append("- ").Append(NpcProfileStore.Clip(f, 160)).Append('\n');
            if (NpcMindsConfig.Settings.StrictTruth)
            {
                NpcTruthStrict.Rule(sb);
                return;
            }
            sb.Append("TRUTH RULE: whatever you tell as fact becomes true in the world (list it in claims), so tell only what you mean to be true. ")
              .Append("Feelings, opinions, worries, hopes and your daily work are fine. ")
              .Append("What others told the stranger about you (in your memories) is true - if asked, own it, never deny it or tell a different story. ")
              .Append("If you tell of a creature you saw near town, it must be a real Daggerfall creature (rat, giant bat, grizzly bear, ")
              .Append("sabertooth tiger, spider, giant scorpion, orc, harpy, spriggan, imp, centaur, werewolf, skeleton, zombie, ghost), seen out in the wilds beyond town - never inside the town ")
              .Append("and you set sight to it - it will really be there. If you tell of a trip of yours, it must be to a real place from your lists ")
              .Append("and you set trip to its exact name. A rumour of treasure must name a real dungeon from your lists (it gets marked on the player's map). ")
              .Append("Never name a town, village or place that is not in your lists. There are no wolves, goblins or trolls in the Iliac Bay. ")
              .Append("Never say a townsperson died, was killed, kidnapped, arrested or vanished unless it is in WHAT REALLY HAPPENED. ")
              // Reason: T8.04b - NPCs denied real elections; council lines in the prompt are fact.
              .Append("If your town facts say the council is chosen by election, never deny elections or say leaders are only ")
              .Append("picked by vague trust - say the townsfolk vote, and name sitting councillors when listed.\n");
        }

        /// <summary>Test help: a made-up theft is dropped, a worry and a plain sentence stay. What it writes is put back.</summary>
        public static string TestDrop(NpcProfile p)
        {
            if (p == null)
                return "nobody";
            var memories = new List<string>(p.Memories);
            var records = new List<MemoryRecord>(p.MemoryRecords);
            LifeState l = NpcSimStore.Life(p);
            int slips = l.Slips, day = l.SlipDay;
            var lessons = new List<string>(l.Lessons);
            // Reason: "stole" is not a death the old check already drops, and the sentence names nobody, so only the
            // check that now runs on every sentence can cut it. A worry is a feeling and must stay.
            var r = new NpcReply { Say = "I worry about the winter. The rats stole the grain last week. The ale is fine.", FromAi = true };
            try
            {
                Apply(p, r);
                bool dropped = r.Say.IndexOf("stole") < 0 && r.Say.IndexOf("worry") >= 0 && r.Say.IndexOf("ale") >= 0;
                return (dropped ? "dropped" : "KEPT") + " -> " + r.Say;
            }
            finally
            {
                p.Memories.Clear();
                p.Memories.AddRange(memories);
                p.MemoryRecords.Clear();
                p.MemoryRecords.AddRange(records);
                l.Slips = slips;
                l.SlipDay = day;
                l.Lessons.Clear();
                l.Lessons.AddRange(lessons);
                NpcSelfCorrect.Forget(p);
            }
        }

        /// <summary>Checks the reply before anyone reads it: false claims are cut, real ones made real. Returns a line for the player, or empty.</summary>
        public static string Apply(NpcProfile p, NpcReply r)
        {
            if (p == null || r == null)
                return "";
            var notes = new List<string>();
            leads.Clear();
            foeLeads.Clear();
            helpNotes.Clear();
            r.Say = NpcInCharacter.Fix(p, r, r.Say);
            // Reason: T8.04b - catch remaining election denials after the model answers.
            r.Say = NpcPolitics.CorrectElectionTalk(p, r.Say);
            // Reason: T3.10 - wrong "yesterday/today" vs a recent street killing is corrected.
            int killDay = NpcStreetViolence.LatestKillDay(p.Region, p.Town);
            if (killDay >= 0)
                r.Say = FixRelativeDay(r.Say, killDay, NpcWorldStore.Today());
            talkSoFar = r.Say ?? "";
            if (p.Chat != null)
                for (int i = System.Math.Max(0, p.Chat.Count - 6); i < p.Chat.Count; i++)
                    talkSoFar += " " + p.Chat[i];
            bool strict = NpcMindsConfig.Settings.StrictTruth;
            // Reason: claims are made real first, so the sentences telling of them are true when they are checked.
            // Strict truth: nothing the AI says is made real - claims and new town events are dropped unread.
            if (strict)
            {
                r.Claims = null;
                r.TownEvent = "";
            }
            else
                NpcClaims.Apply(p, r, notes);
            r.Say = Clean(p, r, r.Say, notes, true);
            // Reason: a treasure they know, then "I don't know where", is put back to that same place.
            r.Say = NpcOwnNews.Pin(p, r.Say);
            string news = NpcOwnNews.Told(p, r.Say);
            if (news.Length > 0 && !notes.Contains(news))
                notes.Add(news);
            if (!string.IsNullOrEmpty(r.TownEvent))
                r.TownEvent = Clean(p, r, r.TownEvent, notes, false);
            if (!string.IsNullOrEmpty(r.Gossip))
                r.Gossip = Clean(p, r, r.Gossip, notes, false);
            if (!string.IsNullOrEmpty(r.Rumor))
                r.Rumor = Clean(p, r, r.Rumor, notes, false);
            r.Memory = NpcMeaning.Memory(r.Memory);
            if (strict)
            {
                string heard = r.Memory;
                r.Memory = NpcTruthStrict.Filter(p, r.Memory) ?? "";
                // #region agent log
                if (heard != r.Memory) NpcHandover.Dbg("H51", "strict memory", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"was\":" + NpcHandover.Q(heard) + ",\"now\":" + NpcHandover.Q(r.Memory) + "}");
                // #endregion
                r.Say = NpcTruthStrict.Mend(p, r.Say, strictCuts);
                // #region agent log
                NpcHandover.Dbg("H9", "strict truth", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"cut\":" + strictCuts + ",\"say\":" + NpcHandover.Q(r.Say) + "}");
                // #endregion
                strictCuts = 0;
                r.Sight = "";
                r.Trip = "";
                leads.Clear();
                foeLeads.Clear();
                helpNotes.Clear();
                return string.Join(" ", notes.ToArray());
            }
            if (!string.IsNullOrEmpty(r.Sight))
            {
                string seen = NpcSightings.Request(p, r.Sight);
                if (seen.Length > 0) notes.Add(seen);
            }
            if (!string.IsNullOrEmpty(r.Trip))
            {
                string trip = NpcSightings.TripTo(p, r.Trip);
                if (trip.Length > 0) notes.Add(trip);
            }
            MakeLeadsReal(p, notes);
            foreach (string n in helpNotes)
                if (!notes.Contains(n))
                    notes.Add(n);
            return string.Join(" ", notes.ToArray());
        }

        /// <summary>Keeps the true sentences of a text; empty when nothing true is left (or a plain line for the spoken reply).</summary>
        static string Clean(NpcProfile p, NpcReply r, string text, List<string> notes, bool spoken)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            var kept = new List<string>();
            bool cutLast = false;
            foreach (string s in Sentence.Split(text))
            {
                if (s.Trim().Length == 0)
                    continue;
                // Reason: "Makes a hunter wary, it does." only made sense after the sentence just cut.
                if (cutLast && BackReference.IsMatch(s))
                    continue;
                string real = NpcRealNames.Fix(p, s);
                // #region agent log
                if (real == null)
                    NpcHandover.Dbg("H9", "unknown name cut", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"sentence\":" + NpcHandover.Q(s) + "}");
                // #endregion
                cutLast = !(real != null && Keep(p, r, real));
                // Reason: a false sentence is not only dropped - they are told, and take it back if it was already spoken.
                if (cutLast && spoken)
                    NpcSelfCorrect.Cut(p, real ?? s);
                if (!cutLast)
                    kept.Add(real.Trim());
            }
            if (kept.Count > 0)
                return string.Join(" ", kept.ToArray());
            return spoken ? "I cannot say anything for certain about that." : "";
        }

        static readonly Regex BackReference = new Regex(@"^\W*(it|that|this|those|these|such|which|makes|made|so\s+(it|that)|aye,?\s+(it|that))\b", RegexOptions.IgnoreCase);

        static int strictCuts;

        static bool Keep(NpcProfile p, NpcReply r, string s)
        {
            if (NpcMindsConfig.Settings.StrictTruth)
            {
                bool ok = NpcTruthStrict.Keep(p, s, talkSoFar);
                if (!ok) strictCuts++;
                return ok;
            }
            // Reason: wrong place / "don't know whose house" while already inside - cut for every NPC, Strict off or on.
            if (NpcPeopleFinder.FalseWhereabouts(p, s) || NpcSurroundings.FalseHere(s))
                return false;
            // Reason: Daggerfall has no wolves or goblins - a sighting of one can never be made real, so it is cut.
            bool inDungeon = InDungeon.IsMatch(s) || NpcWorldPlaces.ByName(s) != null;
            if (NoSuchCreature.IsMatch(s) && (Seen.IsMatch(s) || inDungeon))
                return false;
            string sightBefore = r.Sight ?? "";
            string tripBefore = r.Trip ?? "";
            int leadsBefore = leads.Count, foesBefore = foeLeads.Count;
            MobileTypes type; string label; int count;
            if (NpcSightings.Creature(s, out type, out label, out count))
            {
                if (inDungeon)
                {
                    // Reason: "orcs went into the old mine" - those orcs are really in that mine when the player goes there.
                    NpcWorldPlaces.Place den = NpcWorldPlaces.ByName(s) ?? NpcWorldPlaces.ByName(talkSoFar) ?? NpcWorldPlaces.ByKind(s);
                    if (den == null)
                        return false;
                    if (!foeLeads.Exists(x => x.Key.Name == den.Name))
                        foeLeads.Add(new KeyValuePair<NpcWorldPlaces.Place, object[]>(den, new object[] { type, label, count }));
                }
                else if (Seen.IsMatch(s) && string.IsNullOrEmpty(r.Sight) && !NotFact.IsMatch(s))
                    r.Sight = label;
            }
            if (Trip.IsMatch(s) && string.IsNullOrEmpty(r.Trip) && !NotFact.IsMatch(s) && Regex.IsMatch(s, @"\b(i|we|my)\b", RegexOptions.IgnoreCase))
            {
                // Reason: a trip to a named real dungeon stands as said; "the caves" becomes the nearest real cave; none of that kind - cut.
                NpcWorldPlaces.Place place = NpcWorldPlaces.ByName(s) ?? NpcWorldPlaces.ByName(talkSoFar) ?? NpcWorldPlaces.ByKind(s);
                if (place == null)
                    return false;
                r.Trip = place.Name;
            }
            if (Rumour.IsMatch(s))
            {
                // Reason: every Daggerfall dungeon holds loot, so treasure told as fact in a real one becomes a lead.
                // "A rumor of treasure" is not a fact: it must not be written into the town or marked on the map.
                // Treasure in a place that does not exist ("in the vaults of Eastwick") can never be found, so it is cut.
                NpcWorldPlaces.Place place = NpcWorldPlaces.ByName(s) ?? NpcWorldPlaces.ByName(talkSoFar) ?? NpcWorldPlaces.ByKind(s);
                if (place != null)
                {
                    if (NpcTruthStrict.HoardKnown(p, place.Name) && !leads.Exists(x => x.Name == place.Name))
                        leads.Add(place);
                }
                else if (NamedSpot.IsMatch(s))
                    return false;
            }
            NpcProfile about = NamedIn(p, s);
            // Reason: a need comes only from an explicit plea for help ("claims: help" or "I need your help..."), never
            // from any sentence that mentions debts, rats or something missing.
            if (HelpPlea.IsMatch(s))
            {
                NpcProfile who = about ?? p;
                string n = NpcClaims.NeedFor(p, who, s);
                if (!string.IsNullOrEmpty(n) && !helpNotes.Contains(n))
                    helpNotes.Add(n);
            }
            // Reason: "nobody was hurt", "I hope he is not dead", "if they were robbed" tell of nothing that happened.
            bool kept = !Happened.IsMatch(s) || NotFact.IsMatch(s) || Recorded(p, s);
            // #region agent log
            if (!kept)
                NpcHandover.Dbg("H16", "unrecorded event cut", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"sentence\":" + NpcHandover.Q(s) + "}");
            // #endregion
            // Reason: a sighting, a trip or a treasure lead this sentence just made real is true from now. Anything else
            // a fact-shaped sentence claims (a death, a theft, a creature, a trouble) has to already be in the world.
            bool made = (r.Sight ?? "") != sightBefore || (r.Trip ?? "") != tripBefore || leads.Count != leadsBefore || foeLeads.Count != foesBefore;
            if (kept && !made)
                kept = NpcTruthStrict.Keep(p, s, talkSoFar);
            // Reason: what is said of someone is true, so they know it too - but only once the record check passed,
            // or a made-up death would be laundered into their memories (and then found there as "proof").
            if (kept && about != null)
            {
                string memory = p.Name + " told the stranger this about me, and it is true: " + NpcProfileStore.Clip(s.Trim(), 180);
                if (!about.Memories.Contains(memory))
                    NpcProfileStore.AddMemory(about, memory);
            }
            return kept;
        }

        static readonly Regex HelpPlea = new Regex(
            @"\b(i\s+need\s+(your\s+|some\s+)?help|need\s+someone\s+to|(could|would|will|can)\s+you\s+(please\s+)?(help|find|deal\s+with|get\s+rid|rid\s+me|recover|bring\s+back)|please\s+help|help\s+me)\b",
            RegexOptions.IgnoreCase);
        internal static readonly Regex NotFact = new Regex(
            @"\b(never|not|no\s+one|nobody|none|hope|hoping|if|would|might|may|afraid|fear\w*|worr\w*|could|perhaps|maybe|rumou?r\w*|they\s+say|unless)\b|n't\b",
            RegexOptions.IgnoreCase);

        static readonly List<string> helpNotes = new List<string>();

        internal static readonly Regex Problem = new Regex(
            @"\b(steal\w*|stole|stolen|thie(f|ves)|robb\w*|lost\s+(his|her|their)|missing|needs?\s+help|in\s+trouble|threaten\w*|haunt\w*|pests?|rats|spiders|cursed|owes?|debts?)\b",
            RegexOptions.IgnoreCase);

        /// <summary>The townsperson (not the speaker) a sentence names, by full name or a first name of four letters or more.</summary>
        internal static NpcProfile NamedIn(NpcProfile speaker, string s)
        {
            string lower = s.ToLowerInvariant();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(speaker.Region, speaker.Town))
            {
                if (o == speaker || string.IsNullOrEmpty(o.Name))
                    continue;
                string first = o.Name.Split(' ')[0].ToLowerInvariant();
                if (lower.Contains(o.Name.ToLowerInvariant()) || (first.Length >= 4 && Regex.IsMatch(lower, @"\b" + Regex.Escape(first) + @"\b")))
                    return o;
            }
            return null;
        }

        static readonly List<NpcWorldPlaces.Place> leads = new List<NpcWorldPlaces.Place>();
        static readonly List<KeyValuePair<NpcWorldPlaces.Place, object[]>> foeLeads = new List<KeyValuePair<NpcWorldPlaces.Place, object[]>>();
        static string talkSoFar = "";

        internal static readonly Regex InDungeon = new Regex(
            @"\b(in|into|inside|within|from|at)\s+(the\s+|those\s+|that\s+|an?\s+)?(old\s+|ancient\s+|abandoned\s+|nearby\s+)?(caves?|caverns?|crypts?|tombs?|mines?|ruins?|dungeons?|strongholds?|keeps?|castles?|nests?|graveyards?|cemetery|lairs?|dens?)\b",
            RegexOptions.IgnoreCase);

        internal static readonly Regex Rumour = new Regex(
            @"\b(treasures?|riches|gold\s+hidden|hidden\s+gold|hoards?|loot|relics?|artifacts?|artefacts?|fortunes?)\b",
            RegexOptions.IgnoreCase);
        // Reason: case-sensitive on purpose - "in the ruins of Castle X" names a spot; "in the old days" does not.
        static readonly Regex NamedSpot = new Regex(@"\b(in|at|near|under|beneath|inside|of|from)\s+(the\s+)?[A-Z][a-z]+");

        /// <summary>Marks the real places a rumour spoke of and puts the rumour in the town's record.</summary>
        static void MakeLeadsReal(NpcProfile p, List<string> notes)
        {
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            foreach (NpcWorldPlaces.Place place in leads)
            {
                string record = "Rumour: " + p.Name + " told of treasure in " + place.Name + " (" + place.Kind + ", " + NpcWorldPlaces.Far(place.Distance) + " " + place.Way + ").";
                if (town != null && !town.Journal.Exists(e => e.EndsWith(record)))
                    NpcWorldStore.Record(town, record);
                NpcLeads.Add(p, place, NpcLeads.Treasure, MobileTypes.Rat, 0);
                string mark = NpcWorldPlaces.MarkFor(p, place);
                if (mark.Length > 0 && !notes.Contains(mark))
                    notes.Add(mark);
            }
            foreach (KeyValuePair<NpcWorldPlaces.Place, object[]> lead in foeLeads)
            {
                NpcWorldPlaces.Place place = lead.Key;
                string label = (string)lead.Value[1];
                string record = "Rumour: " + p.Name + " told of " + label + " in " + place.Name + " (" + place.Kind + ").";
                if (town != null && !town.Journal.Exists(e => e.EndsWith(record)))
                    NpcWorldStore.Record(town, record);
                NpcLeads.Add(p, place, NpcLeads.Foes, (MobileTypes)lead.Value[0], (int)lead.Value[2]);
                string mark = NpcWorldPlaces.MarkFor(p, place);
                if (mark.Length > 0 && !notes.Contains(mark))
                    notes.Add(mark);
            }
            leads.Clear();
            foeLeads.Clear();
        }

        /// <summary>A claim about a named townsperson stands only if their state or the town's record says so.</summary>
        static bool Recorded(NpcProfile speaker, string s)
        {
            return Recorded(speaker, s, true);
        }

        /// <summary>create = false (strict truth): only an event the game already holds stands; nothing new happens.</summary>
        internal static bool Recorded(NpcProfile speaker, string s, bool create)
        {
            NpcProfile who = null;
            string lower = s.ToLowerInvariant();
            if (NpcStreetViolence.Backs(NpcWorldStore.Town(speaker.Region, speaker.Town), lower))
            {
                // #region agent log
                NpcHandover.Dbg("H127", "street violence backs the sentence", "{\"npc\":" + NpcHandover.Q(speaker.Name) + ",\"sentence\":" + NpcHandover.Q(s) + "}");
                // #endregion
                return true;
            }
            foreach (NpcProfile o in NpcProfileStore.AllInTown(speaker.Region, speaker.Town))
            {
                if (string.IsNullOrEmpty(o.Name))
                    continue;
                string first = o.Name.Split(' ')[0].ToLowerInvariant();
                if (lower.Contains(o.Name.ToLowerInvariant()) || (first.Length >= 4 && Regex.IsMatch(lower, @"\b" + Regex.Escape(first) + @"\b")))
                {
                    who = o;
                    break;
                }
            }
            // Reason: nobody known is named - it is about the speaker ("I was robbed") and must be in their own life, else it is a made-up rumour.
            if (who == null)
            {
                if (!Regex.IsMatch(lower, @"\b(i|my|me|we)\b"))
                    return false;
                who = speaker;
            }
            if ((lower.Contains("dead") || lower.Contains("died") || lower.Contains("killed") || lower.Contains("murdered") || lower.Contains("slain")) && who.Status == "dead")
                return true;
            if ((lower.Contains("arrested") || lower.Contains("jailed")) && who.Status == "jailed")
                return true;
            if ((lower.Contains("hurt") || lower.Contains("injured") || lower.Contains("wounded") || lower.Contains("beaten")) && who.Status == "injured")
                return true;
            if (lower.Contains("kidnapped") && who.Status == "kidnapped")
                return true;
            if ((lower.Contains("vanished") || lower.Contains("missing") || lower.Contains("disappeared")) && (who.Status == "away" || who.Status == "exiled" || who.Status == "hiding" || who.Status == "kidnapped"))
                return true;
            string[] words = Happened.Match(lower).Value.Split(' ');
            string word = words[words.Length - 1];
            string stem = word.Length > 5 ? word.Substring(0, 5) : word;
            TownState town = NpcWorldStore.Town(speaker.Region, speaker.Town);
            if (town != null)
                foreach (string e in town.Journal)
                    if (e.Contains(who.Name) && e.ToLowerInvariant().Contains(stem))
                    {
                        if (!IsReport(e))
                            return true;
                        // #region agent log
                        NpcHandover.Dbg("H181", "report not proof", "{\"npc\":" + NpcHandover.Q(speaker.Name) + ",\"sentence\":" + NpcHandover.Q(s) + ",\"report\":" + NpcHandover.Q(e) + "}");
                        // #endregion
                    }
            foreach (string m in who.Memories)
                if (m.ToLowerInvariant().Contains(stem) && !m.Contains(" told the stranger this about me") && !IsToldMemory(m))
                    return true;
            if (!create)
                return false;
            // Reason: AI words never kill, kidnap, jail or make anyone vanish - such a sentence not on record is cut.
            if (!Minor.IsMatch(lower))
                return false;
            MakeHappen(speaker, who, s, town);
            return true;
        }

        static readonly Regex Minor = new Regex(@"\b(robbed|attacked|hurt|injured|wounded|poisoned|beaten)\b");

        const string ToldAboutMe = " has been telling people this about me: ";

        /// <summary>A town journal line that only repeats what someone said ("(told by X)", "Rumour: ...").</summary>
        // Reason: a told tale is a report, not a fact - it must never back the next speaker's claim (T1.20).
        public static bool IsReport(string journalLine)
        {
            return journalLine.Contains(" (told by ") || journalLine.Contains("Rumour: ");
        }

        /// <summary>A memory that only holds what someone else said about this person.</summary>
        public static bool IsToldMemory(string memory)
        {
            return memory.StartsWith("It really happened (") || memory.Contains(ToldAboutMe);
        }

        /// <summary>The teller of a reported journal line, or "" when the line is not a "(told by X)" report.</summary>
        public static string Teller(string journalLine)
        {
            int at = journalLine.LastIndexOf(" (told by ");
            if (at < 0 || !journalLine.EndsWith(")"))
                return "";
            int from = at + " (told by ".Length;
            return journalLine.Substring(from, journalLine.Length - 1 - from);
        }

        static void MakeHappen(NpcProfile speaker, NpcProfile who, string s, TownState town)
        {
            // Reason: the tale is only what was said - "It really happened" told the person a fact the game never had.
            if (who != speaker)
                NpcProfileStore.AddMemory(who, speaker.Name + ToldAboutMe + NpcProfileStore.Clip(s.Trim(), 160));
            // Reason: a minor tale is kept as told, but words never change anyone's state (no injury from a sentence).
            if (town != null)
                NpcWorldStore.Record(town, NpcProfileStore.Clip(s.Trim(), 200) + " (told by " + speaker.Name + ")");
        }

        /// <summary>T3.10: words for how long ago an event day was relative to today.</summary>
        public static string PhraseForDay(int eventDay, int today)
        {
            if (eventDay >= today)
                return "earlier today";
            if (eventDay == today - 1)
                return "yesterday";
            return (today - eventDay) + " days ago";
        }

        /// <summary>T3.10: if the reply names the wrong relative day, append the true timing.</summary>
        public static string FixRelativeDay(string say, int eventDay, int today)
        {
            if (string.IsNullOrEmpty(say) || eventDay < 0)
                return say;
            string want = PhraseForDay(eventDay, today);
            string low = say.ToLowerInvariant();
            bool saysYest = low.IndexOf("yesterday") >= 0 || low.IndexOf("last night") >= 0;
            bool saysToday = low.IndexOf("today") >= 0 || low.IndexOf("this morning") >= 0;
            bool wrong = (saysYest && want != "yesterday") || (saysToday && !saysYest && want != "earlier today");
            if (!wrong)
                return say;
            return say.TrimEnd('.', ' ', '\n') + " - that was " + want + ".";
        }

        /// <summary>H264: PhraseForDay + FixRelativeDay catch a false "yesterday".</summary>
        public static string TestRelativeDays()
        {
            int today = 100;
            bool phr = PhraseForDay(100, today) == "earlier today" && PhraseForDay(99, today) == "yesterday" &&
                       PhraseForDay(97, today) == "3 days ago";
            string fixedSay = FixRelativeDay("The fight was yesterday.", 97, today);
            bool fixedOk = fixedSay.IndexOf("3 days ago") >= 0;
            string keep = FixRelativeDay("It happened yesterday.", 99, today);
            bool kept = keep.IndexOf("that was") < 0;
            bool ok = phr && fixedOk && kept;
            NpcHandover.Dbg("H264", "relative days", "{\"phr\":" + NpcHandover.B(phr) +
                ",\"fixedOk\":" + NpcHandover.B(fixedOk) + ",\"kept\":" + NpcHandover.B(kept) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "phr=" + phr + " fixedOk=" + fixedOk + " kept=" + kept + " ok=" + ok;
        }
    }
}
