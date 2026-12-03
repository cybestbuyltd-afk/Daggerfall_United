// NPC Minds - the planner. When the player and an NPC agree to act, a second, focused AI request turns the talk into
// steps the game really performs, with the real places and people of the town. Reason: the talking AI writes the plan
// as a side note and often gets it wrong ("talk to the guards", "go to the temple" while standing in it); a request
// that does nothing but plan reads typos and who-does-what far better ("go and infomr the guards and fight guld").
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPlanner
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        const int MaxPeople = 20, MaxChat = 10;
        static readonly Regex Asks = new Regex(@"\b(go|inf\w*|tell|warn|alert|notify|call|gather|bring|fetch|find|meet|fight|attack|confront|" +
            @"arrest|report|accuse|help|stop|kill|give|pay|wait|guard|protect|search|look for|ask|send|round up|" +
            @"deal with|handle|sort|fix|take care|do something|speak|talk|visit|deliver|escort|follow|come|run|hide|leave|" +
            @"move|watch|spy|steal|buy|sell|hunt|rescue|save|lead|show|spread|organi[sz]e|prepare|hurry|get|take|" +
            @"burn|build|mend|repair|sabotage|poison|break|destroy|wreck|scare|threaten|beat|rob|bribe|rent|open|hire|plant|trade)\b", I);
        static readonly Regex Agrees = new Regex(@"\b(i will|i shall|i'll|i'm going|i am going|let us|let's|very well|agreed|so be it|as you wish|" +
            @"of course|yes|aye|at once|right away|consider it done|i can(?!['\u2019]?t|not)|we shall|we will|it shall be|i must|" +
            @"sure|fine|alright|all right|okay|ok|will do|count me in|i'm on it|leave it to me|on my way|i promise|" +
            @"you have my word|i agree|gladly|with pleasure|as you say|deal|we should|i guess|lead the way|after you|i'm coming|" +
            @"i am coming|i'll come|i will come|come along)\b", I);
        // Reason: "I'll not have that kind of talk with a stranger" read as a yes ("I'll") and the refusal became a task.
        static readonly Regex Refuses = new Regex(@"\b(i (will|shall|can) ?not|i['\u2019]ll not|i['\u2019]ll have (none|nothing|no part)|i won['\u2019]?t|i cannot|i can['\u2019]?t|i refuse|never|get away)\b", I);
        static readonly Regex AboutAsk = new Regex(@"^\W*(tell\s+me\s+(more\s+)?(about|of)\s+(yourself|you|your)|who\s+are\s+you|how\s+are\s+you|what\s+do\s+you\s+do\b|tell\s+me\s+(where|who|what|how))", I);
        // Reason: "where is the guild?", "can you tell me...", "why do you speak like that?" ask for words, never for a deed.
        static readonly Regex InfoAsk = new Regex(@"^\W*(where|what|who|whom|whose|when|why|how|which)\b|\b(can|could|would|will)\s+you\s+(please\s+)?(tell|show|explain)\s+me\s+(where|who|what|how|when|why|which|about|the\s+way)\b|\btell\s+me\s+(where|who|what|how|when|why|about)\b|\bdo\s+you\s+know\b", I);
        // The player asks the NPC to act: an order, "can you / will you ...", "let's ...", "I need you to ...".
        static readonly Regex PlayerRequest = new Regex(@"^\W*(please\s+)?(go|inform|tell\s+(the|him|her|them)|warn|alert|call\s+(the|for)|gather|bring|fetch|find|meet|fight|attack|confront|help|come|follow|wait|guard|protect|search|look\s+for|deliver|escort|lead|hide|leave|stop|kill|steal|hunt|rescue|take|get|send|round\s+up|deal\s+with|run)\b|" +
            @"\b(can|could|would|will|won'?t)\s+you\s+(please\s+)?(?!tell\s+me|show\s+me|explain|say|be\b|speak|talk)\w+|\b(let'?s|let\s+us|we\s+(should|must|need\s+to|could|will)|i\s+(need|want)\s+you\s+to|help\s+me)\b", I);
        static string pendingKey;

        /// <summary>The talk agreed on action (or the AI wrote a plan): let the planner write it.</summary>
        public static bool Wants(NpcProfile p, NpcReply r, string playerLine)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AllowStories || !s.AiEnabled || !NpcMindsConfig.HasKey || !r.FromAi || pendingKey == p.Key)
                return false;
            // Reason: "tell me about yourself" asks for their story - a dream they mention is no deal.
            if (string.IsNullOrEmpty(playerLine) || AboutAsk.IsMatch(playerLine) || r.EndConversation || r.Hostility >= 2 || p.Disposition < NpcPlan.MinOpinion || NpcProfileStore.Refuses(p))
                return false;
            // Reason: "I have the herbs, how much will you give me?" while their task runs is about that task - not a new one that replaces it.
            ActivePlan running = NpcPlan.Of(p.Key);
            if (running != null && !NewAim(p, running, playerLine, r.Say ?? ""))
                return false;
            NpcProfile gone = GoneTarget(p, r.Say, playerLine);
            if (gone != null)
            {
                // #region agent log
                NpcHandover.Dbg("H165", "deed for someone gone", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"who\":" + NpcHandover.Q(gone.Name) + ",\"status\":" + NpcHandover.Q(gone.Status) + "}");
                // #endregion
                return false;
            }
            // Reason: "let me get us stew and ale" was the meal itself, yet the planner turned her treasure memory into a quest.
            // Reason: "yes, I will bring the herbs" came back labelled trade (she spoke of a potion) though nothing was bought - the task was lost.
            bool trades = r.Action == "trade" && NpcMeaning.Or(NpcMeaning.Trades(), true);
            // #region agent log
            if (r.Action == "trade")
                NpcHandover.Dbg("H119", "trade label on plan turn", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"reallyTrades\":" + NpcHandover.B(trades) + ",\"deal\":" + NpcHandover.Q(NpcMeaning.Now.Deal) + "}");
            // #endregion
            if (r.Action == "meal" || r.Action == "heal" || trades)
                return false;
            string line = Plain(playerLine);
            bool request, info, accepts, npcIdea, want;
            NpcMeaning m = NpcMeaning.Now;
            if (m.Known)
            {
                // Reason: the AI that wrote the reply judged whether a deed was really agreed and who proposed it.
                request = m.DealBy == "player";
                info = m.Deal.Length == 0;
                accepts = m.DealBy == "npc" && m.Deal.Length > 0;
                npcIdea = m.DealBy != "player";
                want = !info && (!npcIdea || s.AllowQuests);
            }
            else
            {
                request = PlayerRequest.IsMatch(line);
                info = InfoAsk.IsMatch(line) && !request;
                accepts = !info && NpcPlanOffer.AcceptsAsk(p, r, line);
                npcIdea = !request;
                want = !info && (!npcIdea || s.AllowQuests) && (r.Plan != null || accepts || (request && AgreesLast(Plain(r.Say ?? ""))));
            }
            // #region agent log
            Match vow = Regex.Match(Plain(r.Say ?? ""), @"\b(i'll|i will|i shall|i'm going to|i am going to|let me|we'll|we will)\s+(\w+(\s+\w+){0,4})", I);
            NpcHandover.Dbg("H97", "npc commitment", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"vow\":" + NpcHandover.Q(vow.Success ? vow.Value : "") + ",\"deal\":" + NpcHandover.Q(m.Deal) +
                ",\"by\":" + NpcHandover.Q(m.DealBy) + ",\"meant\":" + NpcHandover.Q(m.Player) + ",\"answer\":" + NpcHandover.Q(m.Answer) + ",\"aiPlan\":" + NpcHandover.B(r.Plan != null) +
                ",\"intent\":" + NpcHandover.B(r.Intent != null && r.Intent.Agreed) + ",\"action\":" + NpcHandover.Q(r.Action) + ",\"player\":" + NpcHandover.Q(line) + "}");
            NpcHandover.Dbg("H41", "plan trigger", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"line\":" + NpcHandover.Q(line) + ",\"request\":" + NpcHandover.B(request) + ",\"info\":" + NpcHandover.B(info) +
                ",\"accepts\":" + NpcHandover.B(accepts) + ",\"aiPlan\":" + NpcHandover.B(r.Plan != null) + ",\"quests\":" + NpcHandover.B(s.AllowQuests) + ",\"stories\":" + NpcHandover.B(s.AllowStories) + ",\"want\":" + NpcHandover.B(want) + ",\"judged\":" + NpcHandover.B(m.Known) + "}");
            // #endregion
            // Reason: "I will go and warn the miller" said on their own was judged small talk (no deal), so nothing ever
            // happened. A deed the NPC promised in their own words is a task - the planner writes it, or the template below.
            // Calling the watch on a foe in sight is done by the alarm itself (NpcAlarm), so it is not planned twice; with no
            // foe here (or a warning for a person) only a plan carries it out - she really goes, and the agreed fight follows.
            if (!want && (r.Action != NpcReactions.CallGuards || NpcAlarm.ToPerson(p, r, playerLine) || NpcAlarm.Threat() == null) && Vow(r.Say).Length > 0)
            {
                want = true;
                // #region agent log
                NpcHandover.Dbg("H130", "vow plans", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"vow\":" + NpcHandover.Q(Vow(r.Say)) + "}");
                // #endregion
            }
            // Reason: "Okay, I will do it. Give me the task." plus "I'll be counting on you... come back and let me know"
            // was judged as no deal, so nothing was written and the journal stayed empty.
            if (!want && NpcPlayerTask.Asked(line, r.Say ?? ""))
                want = true;
            return want;
        }

        // Deeds done out in the world - not "I will tell you", "I will think on it", "I will sell you".
        // Reason: "I will saddle my horse and ride out" and "I'll see what I can do about it, and warn the farmers" put words
        // before the deed; "and you can go" is someone else's deed, so a new subject ends the search.
        static readonly Regex VowDeed = new Regex(@"\b(i'll|i will|i shall|i'm going to|i am going to|let me)\s+(?:(?!(?:and|but|so|then|or|while)\s+(?:you|he|she|they|we)\b)[\w']+,?\s+){0,8}?((?:go|ride|head|hurry|run|warn|alert|call|fetch|bring|find|fight|report|gather|guard|patrol|scout|search|hunt|check on|deliver|mend|repair|build|send|shout|rally|confront|track|visit|speak to|talk to|tell (?!you)|look for|look into|see to|ask)\b[^.!?;]{0,60})", I);
        static string vowKey, vowText = "";
        static readonly Regex OpenCountry = new Regex(@"\b(?:the\s+)?(?:farms?|fields?|woods|forest|hills|river|lake|meadows?|pastures?|countryside)(?:\s+(?:north|south|east|west)\s+of\s+(?:town|here))?\b", I);
        static readonly Regex NoPlace = new Regex(@"^\s*(none|null|n/?a|nowhere|unknown|-+)\s*$", I);

        /// <summary>
        /// Drops a "go" to a place the owner's errand already went to. Reason: "Lysona goes alone to The Fighters Guild and
        /// brings people back, then go to The Fighters Guild" sent the player after helpers who were already back, and
        /// the pending "go" kept them walking beside the player instead of setting off to mend the roof.
        /// </summary>
        static void DropGoAfterErrand(ActivePlan plan)
        {
            var went = new List<string>();
            for (int i = 0; i < plan.Steps.Count; i++)
            {
                PlanStep st = plan.Steps[i];
                string place = (st.Place ?? "").Trim();
                if (st.Do == "errand" && place.Length > 0)
                    went.Add(place);
                else if (st.Do == "go" && place.Length > 0 && went.Exists(w => string.Equals(w, place, System.StringComparison.OrdinalIgnoreCase)))
                    plan.Steps.RemoveAt(i--);
            }
        }

        /// <summary>The deed the NPC promised in their own words ("go and warn the miller"), or "" when they promised none.</summary>
        public static string Vow(string say)
        {
            string s = Plain(say ?? "");
            Match m = VowDeed.Match(s);
            if (!m.Success)
                return "";
            string deed = m.Groups[2].Value;
            // Reason: "I'll warn the watch, but I won't fight alongside you" refused only the fight - the warning was lost too.
            Match but = ButClause.Match(deed);
            if (!AgreesLast(s) && (!but.Success || !AgreesLast(s.Substring(0, m.Groups[2].Index + but.Index))))
                return "";
            return (but.Success ? deed.Substring(0, but.Index) : deed).Trim().TrimEnd(',', ' ');
        }

        static readonly Regex ButClause = new Regex(@",?\s+but\s+", I);

        /// <summary>
        /// The template for a promised deed nothing else wrote: the NPC goes off alone and does it, at the real place the
        /// words name (or around town), and comes back to tell how it went.
        /// </summary>
        static ActivePlan VowPlan(NpcProfile p)
        {
            string deed = vowKey == p.Key ? vowText : "";
            vowKey = null;
            vowText = "";
            if (deed.Length == 0)
                return null;
            var plan = new ActivePlan { Goal = deed, Source = "player_asked", Situation = deed };
            plan.Steps.Add(new PlanStep { Do = "errand", Place = VowPlace(p, deed), Text = deed });
            plan.Steps.Add(new PlanStep { Do = "report" });
            // #region agent log
            NpcHandover.Dbg("H130", "vow template", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"deed\":" + NpcHandover.Q(deed) + ",\"place\":" + NpcHandover.Q(plan.Steps[0].Place) + "}");
            // #endregion
            return plan;
        }

        // Reason: "go warn the watch first" became a trip to "First Class Supply Store" - plain words name no one building.
        static readonly HashSet<string> PlainPlaceWords = new HashSet<string> { "first", "class", "best", "fine", "good", "great", "general", "store", "shop", "house", "supply", "supplies", "goods", "market", "hall" };

        static string VowPlace(NpcProfile p, string deed)
        {
            HashSet<string> words = NpcHabits.Words(deed);
            foreach (string place in NpcTownGuide.PlaceNames(16))
                foreach (string w in NpcHabits.Words(place))
                    if (w.Length >= 4 && words.Contains(w) && !PlainPlaceWords.Contains(w))
                        return place;
            // Reason: "warn the farmers near the farms north of town" names no building; the errand read "is at around town".
            // "I'll warn the farmers myself" came a line after the player said where - so the recent talk is read too.
            Match open = OpenCountry.Match(deed);
            if (!open.Success)
                open = OpenCountry.Match(string.Join(" ", p.Chat.GetRange(System.Math.Max(0, p.Chat.Count - 4), System.Math.Min(4, p.Chat.Count)).ToArray()));
            if (open.Success)
                return open.Value.StartsWith("the ", System.StringComparison.OrdinalIgnoreCase) ? open.Value : "the " + open.Value;
            return p.Town;
        }

        /// <summary>
        /// While a plan runs, a new deed only replaces it when the NPC promised it in their own words and it is about a
        /// townsperson the running plan does not involve. Reason: "I'll go see Barborya myself and warn her" while a herbs
        /// plan ran was dropped - the plan stayed on the herbs and the promised warning never happened.
        /// </summary>
        static bool NewAim(NpcProfile p, ActivePlan running, string playerLine, string say)
        {
            string vow = Vow(say);
            string line = Plain(playerLine);
            if (vow.Length == 0 || (InfoAsk.IsMatch(line) && !PlayerRequest.IsMatch(line)))
                return false;
            NpcProfile who = NpcPlanDeeds.Named(p.Region, p.Town, vow, p.Key) ?? NpcPlanDeeds.Named(p.Region, p.Town, line, p.Key);
            string involved = (running.Goal + " " + running.Outcome + " " + NpcPlan.Steps(running)).ToLowerInvariant();
            // Reason: "Forget the herbs. New plan: warn the watch, then we fight them" names nobody new, yet the player
            // plainly replaces the plan and the NPC agreed in their own words - the old herbs plan ran on instead.
            bool fresh = (who != null && !involved.Contains(who.Name.ToLowerInvariant())) || Replan.IsMatch(line);
            // #region agent log
            NpcHandover.Dbg("H163", "new aim while a plan runs", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"vow\":" + NpcHandover.Q(vow) + ",\"who\":" + NpcHandover.Q(who != null ? who.Name : "") +
                ",\"running\":" + NpcHandover.Q(running.Goal) + ",\"fresh\":" + NpcHandover.B(fresh) + "}");
            // #endregion
            return fresh;
        }

        static readonly Regex Pronoun = new Regex(@"\b(him|her|them)\b", I);
        static readonly Regex Replan = new Regex(@"\b(new plan|change of plans?|change the plan|different plan|forget (the|that|about)\b|instead of\b)", I);

        /// <summary>
        /// The person the promised deed is for, when they cannot be reached at all; null otherwise. "I'll go warn him"
        /// names nobody, so the player's line says who "him" is.
        /// </summary>
        static NpcProfile GoneTarget(NpcProfile p, string say, string playerLine)
        {
            string vow = Vow(say);
            if (vow.Length == 0)
                return null;
            NpcProfile t = NpcPlanReach.Gone(p, vow);
            if (t == null && NpcPlanDeeds.Named(p.Region, p.Town, vow, p.Key) == null && Pronoun.IsMatch(vow))
                t = NpcPlanReach.Gone(p, vow + " " + Plain(playerLine ?? ""));
            return t;
        }

        static string Plain(string text)
        {
            return text.Replace('\u2019', '\'').Replace('\u2018', '\'');
        }

        /// <summary>
        /// The reply ends on a yes. Reason: "I can't confront him... but I'll go warn the guards right away" refuses one
        /// thing and agrees to another; the planner reads the whole talk and still returns no plan for a real no.
        /// </summary>
        static bool AgreesLast(string say)
        {
            MatchCollection yes = Agrees.Matches(say);
            if (yes.Count == 0)
                return false;
            MatchCollection no = Refuses.Matches(say);
            return no.Count == 0 || yes[yes.Count - 1].Index > no[no.Count - 1].Index;
        }

        /// <summary>Asks for the plan; it starts when the answer arrives. Returns the line for the talk window.</summary>
        public static string Request(NpcProfile p, NpcTarget here, NpcReply r, string playerLine, bool offer)
        {
            pendingKey = p.Key;
            vowKey = p.Key;
            vowText = Vow(r.Say);
            NpcHerbChoice.Heard(p);
            ActivePlan fallback = r.Plan;
            string hint = playerLine + NpcPlanIntent.AfterHint(r);
            string words = playerLine + " " + r.Say;
            // Reason: a deed they have already done for a request like this one starts at once - no second AI wait.
            ActivePlan habit = NpcHabitMatch.Recall(p, words);
            if (habit != null)
            {
                string started = Build(p, here, habit, null, hint, words, offer);
                if (started.Length > 0)
                {
                    pendingKey = null;
                    return "(" + p.Name + " knows how to do this - they have done it before.) " + started;
                }
            }
            // Reason: the player already took the task. It is written now, so leaving the talk cannot lose it while the planner is still thinking.
            string begun = "";
            if (NpcPlayerTask.Asked(playerLine, r.Say ?? ""))
                begun = NpcPlayerTask.Begin(p, here, playerLine, r.Say);
            var messages = new List<string[]>
            {
                new[] { "system", Prompt(p, r, playerLine) },
                new[] { "user", "Write the plan now. Reply with only the JSON object." },
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.Send(messages,
                text => { pendingKey = null; Finish(p, here, Read(text), fallback, hint, words, offer); },
                err =>
                {
                    pendingKey = null;
                    Debug.LogWarning("NPC Minds planner: " + err);
                    Finish(p, here, null, fallback ?? NpcHabitMatch.Fallback(p, words), hint, words, offer);
                }));
            return (begun.Length > 0 ? begun + " " : "") + "(" + p.Name + " thinks it through...)";
        }

        public static void Reset()
        {
            pendingKey = null;
        }

        static readonly System.Text.RegularExpressions.Regex[] FirstPerson =
        {
            new System.Text.RegularExpressions.Regex(@"\bI'll\b|\bI will\b"), new System.Text.RegularExpressions.Regex(@"\bI'm\b|\bI am\b"),
            new System.Text.RegularExpressions.Regex(@"\bI\b"), new System.Text.RegularExpressions.Regex(@"\bme\b"), new System.Text.RegularExpressions.Regex(@"\bmy\b"),
        };
        static readonly string[] StrangerAs = { "the stranger will", "the stranger is", "the stranger", "the stranger", "the stranger's" };

        /// <summary>A goal copied from the player's own words keeps their "I" - it is the stranger, not the owner.</summary>
        static string StrangerSide(string goal, string playerLine)
        {
            if (string.IsNullOrEmpty(goal) || string.IsNullOrEmpty(playerLine))
                return goal;
            string g = goal.Replace('\u2019', '\''), line = playerLine.Replace('\u2019', '\'').ToLowerInvariant();
            string[] w = g.ToLowerInvariant().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            bool copied = false;
            for (int i = 0; i + 2 < w.Length && !copied; i++)
                copied = line.Contains(w[i] + " " + w[i + 1] + " " + w[i + 2]);
            if (!copied)
                return goal;
            for (int i = 0; i < FirstPerson.Length; i++)
                g = FirstPerson[i].Replace(g, StrangerAs[i]);
            // #region agent log
            if (g != goal.Replace('\u2019', '\'')) NpcHandover.Dbg("H83", "goal on the stranger's side", "{\"was\":" + NpcHandover.Q(goal) + ",\"now\":" + NpcHandover.Q(g) + "}");
            // #endregion
            return g;
        }

        static void Finish(NpcProfile p, NpcTarget here, ActivePlan plan, ActivePlan fallback, string hint, string words, bool offer)
        {
            TalkWindowBridge.Note(p, Build(p, here, plan, fallback, hint, words, offer));
        }

        /// <summary>Checks the plan and starts (or offers) it. Returns the line for the talk window, "" when nothing starts.</summary>
        static string Build(NpcProfile p, NpcTarget here, ActivePlan plan, ActivePlan fallback, string hint, string words, bool offer)
        {
            // Reason: an unreadable answer falls back to what the talking AI wrote; an empty one means nothing real was agreed.
            if (plan == null)
                plan = fallback;
            else if (plan.Steps.Count == 0)
                plan = null;
            // Reason: the NPC asked for the real things the game chose and the player agreed - that task stands even
            // when the planner wrote nothing.
            if (plan == null)
                plan = NpcHerbChoice.FetchPlan(p, words);
            if (plan == null || !NpcPlanDeeds.Real(plan))
                plan = VowPlan(p) ?? plan;
            else
                vowKey = null;
            // Reason: the planner is told that a vague offer is not a plan, so "come back and let me know" came back with no steps.
            if ((plan == null || !NpcPlanDeeds.Real(plan)) && NpcPlan.Of(p.Key) == null)
            {
                ActivePlan job = NpcPlayerTask.Make(p, words);
                if (job != null)
                    plan = job;
            }
            // #region agent log
            NpcHandover.Dbg("H98", "planner result", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"null\":" + NpcHandover.B(plan == null) + ",\"steps\":" + NpcHandover.Q(plan != null ? NpcPlan.Steps(plan) : "") +
                ",\"real\":" + NpcHandover.B(plan != null && NpcPlanDeeds.Real(plan)) + "}");
            // #endregion
            if (plan == null || p.Status == "dead")
                return "";
            // Reason: an offered plan has no owner until it starts, so its steps read "someone goes alone to ...".
            if (plan.OwnerName.Length == 0)
                plan.OwnerName = p.Name;
            // Reason: the planner writes "none" for a step with no place; it read "goes alone to none" and was never placed.
            // Reason: "go to Gothway Garden" (the town they stand in) read "There is no Gothway Garden in Gothway Garden",
            // and an errand to a made-up "Farmers Guild" became "around town" though the talk named the farms.
            plan.Steps.RemoveAll(st => st.Do == "go" && string.Equals((st.Place ?? "").Trim(), p.Town, System.StringComparison.OrdinalIgnoreCase));
            DropGoAfterErrand(plan);
            NpcPlanReach.ToPeople(plan, p, NpcPlanInfer.GoesAlone(words));
            string found;
            foreach (PlanStep st in plan.Steps)
            {
                if (NoPlace.IsMatch(st.Place ?? ""))
                    st.Place = "";
                if (st.Building != 0 || NpcPlanReach.ToPerson(st))
                    continue;
                if (st.Do == "errand" && (st.Place.Length == 0 || (NpcTownGuide.FindPlace(st.Place, out found) == 0 && !NpcPlanDeeds.Outdoors(st.Place))))
                    st.Place = VowPlace(p, plan.Goal + " " + st.Text);
            }
            // #region agent log
            NpcHandover.Dbg("H45", "planner raw", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"goal\":" + NpcHandover.Q(plan.Goal) + ",\"steps\":" + NpcHandover.Q(NpcPlan.Steps(plan)) + "}");
            // #endregion
            plan.Goal = StrangerSide(plan.Goal, hint);
            NpcPlanDeeds.Infer(plan, p, words);
            NpcPlanWatch.Ensure(plan, p, words);
            NpcPlanDeeds.Repair(plan, p);
            NpcPlanFetch.Shape(plan, p);
            NpcPlanTalk.EnsureSought(plan, p);
            // #region agent log
            NpcHandover.Dbg("H167", "plan final", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"steps\":" + NpcHandover.Q(NpcPlan.Steps(plan)) + "}");
            // #endregion
            if (!NpcPlanDeeds.Real(plan))
                return "";
            return offer ? NpcPlanOffer.Hold(p, plan) : NpcPlan.Start(p, here, plan, hint);
        }

        /// <summary>The planner's plan; a plan with no steps when it says nothing is to be done; null when unreadable.</summary>
        static ActivePlan Read(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !NpcJsonSafe.Parse(text.Substring(a, b - a + 1), out data) || !data.IsDictionary)
                return null;
            Dictionary<string, fsData> d = data.AsDictionary;
            fsData plan;
            if (d.TryGetValue("plan", out plan) && plan.IsDictionary)
                d = plan.AsDictionary;
            fsData steps;
            if (!d.TryGetValue("steps", out steps) || !steps.IsList)
                return null;
            return NpcPlan.Parse(d) ?? new ActivePlan();
        }

        static string Prompt(NpcProfile p, NpcReply r, string playerLine)
        {
            GameManager gm = GameManager.Instance;
            var sb = new StringBuilder();
            sb.Append("You are the plan-maker of an Elder Scrolls II: Daggerfall game. The player and ").Append(p.Name)
              .Append(" (").Append(p.Occupation).Append(") just talked in ").Append(p.Town).Append(". Turn what they AGREED into a plan of real game steps. ")
              .Append("Only the steps below exist, and each one really happens in the game.\n");
            sb.Append("It is ").Append(DaggerfallWorkshop.DaggerfallUnity.Instance.WorldTime.Now.Hour).Append(":00 now. ");
            PlayerEnterExit pee = gm.PlayerEnterExit;
            if (pee.IsPlayerInsideBuilding && !string.IsNullOrEmpty(pee.BuildingDiscoveryData.displayName))
                sb.Append("They are both INSIDE ").Append(pee.BuildingDiscoveryData.displayName).Append(" right now - never a go step there.");
            else
                sb.Append("They are out in the streets.");
            sb.Append('\n');

            List<string> places = NpcTownGuide.PlaceNames(16);
            if (places.Count > 0)
                sb.Append("Real places of ").Append(p.Town).Append(": ").Append(string.Join("; ", places.ToArray())).Append(".\n");
            var people = new List<string>();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (o.Key != p.Key && o.Status != "dead" && people.Count < MaxPeople)
                    people.Add(o.Name + " (" + o.Occupation + ")");
            if (people.Count > 0)
                sb.Append("Townsfolk known by name: ").Append(string.Join("; ", people.ToArray())).Append(".\n");
            int guards = NpcPlanDeeds.GuardsNear(40f);
            if (guards > 0)
                sb.Append(guards).Append(" guard(s) of the city watch are right here near the player now.\n");
            sb.Append("If the player says guards are here or outside and wants them told: follow (they come along) + accuse (name of the one to report) - ")
              .Append("it happens as soon as they reach the guards.\n");
            ActivePlan old = NpcPlan.Of(p.Key);
            if (old != null)
                sb.Append("Their plan so far (yours replaces it - keep what still holds): ").Append(old.Goal).Append(". ").Append(NpcPlan.Steps(old)).Append('\n');

            sb.Append("The talk:\n");
            for (int i = Mathf.Max(0, p.Chat.Count - MaxChat); i < p.Chat.Count; i++)
                sb.Append(p.Chat[i]).Append('\n');
            sb.Append("Player (just now): ").Append(playerLine).Append('\n').Append(p.Name).Append(" (just now): ").Append(r.Say).Append('\n');
            // Reason: "I'll tell them when I get the chance" (them = the farmers) was planned as telling the guards about the
            // skeletons from the greeting - the planner followed the older topic, not the promise.
            if (vowKey == p.Key && vowText.Length > 0)
                sb.Append("What ").Append(p.Name).Append(" just promised to do: \"").Append(vowText).Append("\". The plan is THIS deed, done by ")
                  .Append(p.Name).Append(" - say who \"them\" or \"it\" is from the talk, and do not plan an older topic instead.\n");

            NpcPlanInfer.Rules(sb);
            NpcHabitMatch.Examples(sb, p, playerLine + " " + r.Say);
            sb.Append("How to read it:\n")
              .Append("- Only a deed both clearly agreed to is a plan. Questions, directions (\"I can show you the way\" - the map is already marked), small talk, jokes, ")
              .Append("insults, trades and vague offers are NOT: then reply {\"goal\":\"\",\"steps\":[]}. Never add a goal or step nobody spoke of (no herbs, fighters or errands unless said).\n")
              .Append("- When the player takes the task (\"I will do it\", \"give me the task\") and ").Append(p.Name)
              .Append(" accepts (counting on you, come back and tell me): that IS a plan. One go step to the real place named in the talk, then a report. Do not answer with empty steps.\n")
              .Append("- Players type fast: read typos generously (infomr = inform, fight guld = the Fighters Guild, taverb = tavern, fine me = find me, tod = today).\n")
              .Append("- When the player tells ").Append(p.Name).Append(" to go / go and do something, ").Append(p.Name)
              .Append(" does it ALONE: an errand (text = what they do there; count + who only when they are to bring people back, else count 0). A go step means the PLAYER walks there.\n")
              .Append("- \"I\", \"me\", \"my\" in the player's lines is the PLAYER; in ").Append(p.Name).Append("'s lines it is ").Append(p.Name).Append(" - in goal and text write the player as \"the stranger\", never \"I\" or \"you\".\n")
              .Append("- When the PLAYER is to find or gather something and bring it back (herbs, plants, flowers, ingredients): ")
              .Append("one fetch step (who = what to find, count 1-3 kinds) and nothing else - no errand, meet or give; ")
              .Append("the reward (a discount...) goes in outcome. Example: {\"goal\":\"herbs for a cheaper torch\",\"outcome\":\"the torch for 4 gold\",")
              .Append("\"steps\":[{\"do\":\"fetch\",\"who\":\"herbs\",\"count\":2}]}\n")
              .Append("- When ").Append(p.Name).Append("'s goal needs someone's yes (join a guild or temple, a noble's favour, a master's approval): ")
              .Append("a persuade step at that place (text = what to convince them of) - the PLAYER goes and speaks up for ").Append(p.Name)
              .Append(". Never a bare \"meet at the guild\" with nothing to do there. Example: {\"goal\":\"get Andynak into the Fighters Guild\",")
              .Append("\"steps\":[{\"do\":\"persuade\",\"place\":\"The Fighters Guild\",\"text\":\"take Andynak on as an apprentice\"}]}\n")
              .Append("- Telling the guards or the watch: this town has no guard tower; use a guards step (").Append(p.Name)
              .Append(" tells the watch; they join a later fight), or accuse when a named townsperson is reported. Never talk/errand for the watch. ")
              .Append("talk / tell / accuse names must be townsfolk from the list. Example: \"warn the watch, then we fight the skeletons at the graveyard\" -> ")
              .Append("[{\"do\":\"guards\"},{\"do\":\"fight\",\"foe\":\"SkeletalWarrior\",\"count\":3,\"who\":\"the skeletons\"}] - a dungeon or graveyard outside town is not ")
              .Append("in the list: leave the place out (the fight is in the streets), never swap in a guild or tavern.\n")
              .Append("- \"Find me / meet me / wait for me at X\" = a meet step at X (hour 0-23, or -1 for as soon as the errand is done; tonight = 20).\n")
              .Append("- A kind of place (\"the tavern\", \"the guild\") = the matching place from the list. Never invent a place.\n")
              .Append("- Gathering people is never the end: after rally / errands / the meeting, add the steps that do what they were gathered FOR ")
              .Append("(fight, go somewhere + talk to a named townsperson, spread the word, a quest, accuse...). Only end at the meeting if that really was the whole task.\n")
              .Append("- Agreement means a clear yes. \"I might\", \"perhaps\", \"what's your plan?\" or a question back is NOT agreement yet: steps [].\n")
              .Append("- Example: player \"go and inform the guards and the fighters guild to find me at the tavern\" -> ")
              .Append("{\"goal\":\"rally the guild and the watch\",\"steps\":[{\"do\":\"guards\"},{\"do\":\"errand\",\"place\":\"The Fighters Guild\",")
              .Append("\"text\":\"ask the guild for fighters\",\"count\":2,\"who\":\"guild fighters\"},{\"do\":\"meet\",\"place\":\"The Toad and Goat\",\"hour\":-1},{\"do\":\"report\"}]}\n")
              .Append("- If ").Append(p.Name).Append(" refused, nothing real was agreed, or they only agreed to walk along with no task, reply {\"goal\":\"\",\"steps\":[]}.\n")
              .Append("- outcome: one sentence - what success brings, as both agreed (\"the noble sees Barbyn's cloth and orders a gown\"); it is judged when the plan ends.\n")
              .Append("Reply with only {\"goal\":\"...\",\"outcome\":\"...\",\"steps\":[...]}.");
            return sb.ToString();
        }
    }
}
