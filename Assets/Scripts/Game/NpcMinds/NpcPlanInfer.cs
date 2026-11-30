// NPC Minds - plans from words. When an NPC agrees out loud to act ("I will gather my guildmates and we confront
// these thieves", "I shall go to the Fighters Guild without you, meet me at the Toad and Goat by five") but the AI
// wrote no plan - or a plan that does not match the words - the plan their words promised is built or corrected here.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPlanInfer
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        static readonly Regex Agrees = new Regex(@"\b(let us|let's|lets go|we go|we shall go|i will come|i'll come|i shall come|i will gather|i'll gather|i shall gather|" +
            @"follow me|lead the way|i'm with you|count me in|very well|together|make haste|let us hasten|we ride|at once)\b", I);
        // Softer agreement, only used to adjust a plan already agreed on or a clear errand.
        static readonly Regex Accepts = new Regex(@"\b(very well|agreed|so be it|as you wish|i will|i shall|i'll|of course|yes|aye|it is|i suppose|i can do that|" +
            @"alright|all right|i'll do it|i will do it|consider it done|right away|fine|i'll go|i will go|i'll see)\b", I);
        // The player asks them to go somewhere for them ("please go to the fighters guild and tell them to come").
        // Reason: a bare "go to" only counts at the start of a sentence ("Go to the guild!"), not in "should I go to the temple?".
        static readonly Regex Request = new Regex(@"(^|[.!?,]\s*)(ok |okay |now |so |then |yes )?(please )?go (to|and|now)\b|" +
            @"\b(please go|you (need|have|must|should) to go|you go to|can you go|could you go|would you go|will you go|i need you to|" +
            @"run to|hurry to|go and (tell|bring|fetch|ask|get|find|inf\w*|warn|alert|notify|call|gather|round up)|bring them|brink them|fetch them|get them here|tell them to|ask them to)\b", I);
        static readonly Regex PlayerTogether = new Regex(@"\b(let'?s|let us|with me|follow me|together|come with me|we go|we must go)\b", I);
        static readonly Regex Refuses = new Regex(@"\b(i (will|shall|can) ?not (go|come|help|do|leave)|i won'?t (go|come|help|leave)|i cannot|i can'?t|i refuse|never)\b", I);
        static readonly Regex Wants = new Regex(@"\b(gather|allies|others|help us|join us|go now|lets go|let's go|come with|fight|confront|find them|attack|ambush|stop them)\b", I);
        static readonly Regex Fighting = new Regex(@"\b(fight|confront|attack|ambush|kill|stop them|take them|thieves|bandits|assassins|cultists|orcs)\b", I);
        static readonly Regex Rallying = new Regex(@"\b(gather|allies|others|guildmates|friends|men|help)\b", I);
        // The player sends them off alone.
        static readonly Regex Alone = new Regex(@"\b(your ?self|alone|without me|on your own|(don'?t|dont|do not|stop) fol+o?w(ing)?( me)?|you go)\b", I);
        static readonly Regex Together = new Regex(@"\b(with you|together|follow me|come with me|beside you|at your side)\b", I);
        static readonly Regex SaysAlone = new Regex(@"\b(without you|alone|by myself|on my own)\b", I);
        // The NPC says they will go and do something.
        static readonly Regex Going = new Regex(@"\bi (shall|will|'ll|must|am going to) (go|visit|venture|head|see|speak|ask|seek|find|gather|bring|fetch|look|call|tell|deliver|carry|pass)\b|\bi'll (go|visit|head|see|speak|ask|seek|find|gather|bring|fetch|tell|deliver|carry|pass)\b", I);
        // Any promise to act: "I can go warn the hunters", "I'll return with what they say", "leave it to me".
        // Reason: Going knows only a few verbs, so promises to warn, buy or return were never kept.
        static readonly Regex Vows = new Regex(@"\b(i|we) ?(shall|will|'ll|must|can|could|am going to|'m going to|are going to|'re going to)\s+(?!not\b|never\b|think|consider|try|see if|wait|rest|stay|tell you\b)\w+|" +
            @"\b(let me|leave it to me|consider it done|on my way|i'm on it|right away|at once)\b", I);
        static readonly Regex Bring = new Regex(@"\b(bring (them|people|others|help|men|fighters|some)|brink them|fetch them|find (people|others|help|men)|gather|allies|you all|" +
            @"all of you|with them|guildmates|recruit|round up|(ask|tell) them to (come|meet))\b", I);
        static readonly Regex MeetCue = new Regex(@"\b(meet|reconvene|join you|see you|come to|wait for you|find you|find me|fine me|meet me|join me|wait for me|i'?ll be at|i will be at|i shall be at|we'?ll all meet)\b", I);

        /// <summary>
        /// The NPC agreed in words to act but wrote no plan: build the plan their words promised.
        /// Reason: smaller models often describe the deed ("I will gather my guildmates") without the plan field.
        /// </summary>
        public static ActivePlan Infer(NpcProfile p, NpcReply r, string playerLine)
        {
            if (r.Plan != null || string.IsNullOrEmpty(playerLine) || p.Disposition < NpcPlan.MinOpinion || r.EndConversation || r.Hostility >= 2)
                return null;
            if (NpcPlan.Of(p.Key) != null)
                return null;
            string say = NpcPlanIntent.Said(r);
            string heard = NpcPlanIntent.Heard(r, playerLine);
            string both = heard + " " + say;
            string placeName;
            int building;
            bool judged = NpcMeaning.Judged;
            NpcMeaning m = NpcMeaning.Now;
            bool sentOff = SentOff(heard, say);
            bool goes = judged ? m.Deal.Length > 0 : (Going.IsMatch(say) || Accepts.IsMatch(say)) && !Refuses.IsMatch(r.Say ?? "");
            bool aiAgreed = r.Intent != null && r.Intent.Agreed && r.Intent.Place.Length > 0;
            // Reason: when judged, only a deed both agreed makes a plan; the words then only say what the deed is.
            bool agreed = judged ? m.Deal.Length > 0 && (aiAgreed || Wants.IsMatch(heard + " " + m.Deal)) : aiAgreed || (Agrees.IsMatch(say) && Wants.IsMatch(heard));
            // #region agent log
            if (judged || goes || agreed)
                NpcHandover.Dbg("H48", "infer agreement", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"judged\":" + NpcHandover.B(judged) + ",\"deal\":" + NpcHandover.Q(m.Deal) +
                    ",\"sentOff\":" + NpcHandover.B(sentOff) + ",\"goes\":" + NpcHandover.B(goes) + ",\"agreed\":" + NpcHandover.B(agreed) + "}");
            // #endregion
            if (sentOff && goes)
            {
                building = NpcTownGuide.FindPlace(say, out placeName);
                if (building == 0)
                    building = NpcTownGuide.FindPlace(heard, out placeName);
                if (building != 0)
                {
                    var errand = new ActivePlan { Goal = NpcProfileStore.Clip(playerLine, 60) };
                    errand.Steps.Add(new PlanStep { Do = "errand", Place = placeName, Text = NpcProfileStore.Clip(r.Say ?? "", 80) });
                    errand.Steps.Add(new PlanStep { Do = "report" });
                    Shape(errand, heard, say);
                    return errand;
                }
            }
            if (!agreed)
                return null;
            var plan = new ActivePlan { Goal = NpcProfileStore.Clip(playerLine, 60) };
            plan.Steps.Add(new PlanStep { Do = "follow" });
            if (Rallying.IsMatch(both))
                plan.Steps.Add(new PlanStep { Do = "rally", Count = 2, Who = p.Occupation == "guild member" ? "guildmates" : "friends" });
            building = NpcTownGuide.FindPlace(both, out placeName);
            if (building != 0)
                plan.Steps.Add(new PlanStep { Do = "go", Place = placeName });
            if (Fighting.IsMatch(both))
                plan.Steps.Add(new PlanStep { Do = "fight", Place = placeName ?? "", Foe = FoeWord(both), Count = CountIn(both), Who = "them" });
            plan.Steps.Add(new PlanStep { Do = "report" });
            return plan;
        }

        /// <summary>
        /// The player plainly sent them off ("please go to the Dwarf and Huntsman and tell the innkeeper") and they said they
        /// will ("I will fetch the message for you"), yet the reply's meaning saw no deal: the deal their words agreed is set.
        /// Reason: the same errand came back as info, give and chat on three tries - each time the promise was never kept.
        /// </summary>
        public static void MendAsked(NpcReply r, string playerLine)
        {
            NpcMeaning m = NpcMeaning.Now;
            if (!m.Known || m.Deal.Length > 0 || m.Answer == "no" || string.IsNullOrEmpty(playerLine))
                return;
            string say = (r.Say ?? "").Replace('\u2019', '\'');
            if (!Request.IsMatch(playerLine) || PlayerTogether.IsMatch(playerLine) || !Vows.IsMatch(say) || Refuses.IsMatch(say))
                return;
            // #region agent log
            NpcHandover.Dbg("H80", "errand agreed in words", "{\"was\":" + NpcHandover.Q(m.Player) + ",\"say\":" + NpcHandover.Q(say) + "}");
            // #endregion
            m.Player = NpcMeaning.Request;
            m.Deal = NpcProfileStore.Clip(say, 60);
            m.DealBy = "player";
        }

        /// <summary>Prompt lines so the NPC's words follow the plan that is really running.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            ActivePlan plan = NpcPlan.Of(p.Key);
            if (plan != null && plan.Waiting)
            {
                ActivePlan first = NpcPlan.Of(plan.AfterKey);
                sb.Append("You and the player agreed on a plan for LATER: ").Append(plan.Goal).Append(". It starts once ")
                  .Append(first != null ? "their plan with " + first.OwnerName + " (" + first.Goal + ")" : "their other business").Append(" is done.\n");
            }
            else if (plan != null)
            {
                sb.Append("YOU AND THE PLAYER ARE CARRYING OUT A PLAN RIGHT NOW: ").Append(plan.Goal).Append(". Steps: ").Append(NpcPlan.Steps(plan))
                  .Append(' ').Append(NpcPlan.PartyLine(plan)).Append(' ');
                NpcPlanErrand.Situation(sb, plan);
                NpcPlanFetch.Situation(sb, plan);
                NpcPersuade.Situation(sb, plan);
                NpcPlanTrack.Describe(sb, plan);
                sb.Append(" Talk about it as someone in the middle of it.\n");
            }
            int others = 0;
            foreach (ActivePlan o in NpcPlan.All)
                if (o.OwnerKey != p.Key && others++ < 2)
                    sb.Append("The player is also busy with ").Append(o.OwnerName).Append(": ").Append(o.Goal).Append(o.Waiting ? " (later)" : "").Append(".\n");
        }

        /// <summary>Prompt rules: how the AI writes a plan out of the steps the game can really perform.</summary>
        public static void Rules(StringBuilder sb)
        {
            sb.Append("plan: when you AGREE to DO something with the player that takes real steps (come along, gather people, go somewhere, ")
              .Append("confront or fight someone, warn the watch, spread word, see someone), fill plan - its steps really happen in the game. ")
              .Append("Steps (\"do\"): follow (you come along NOW and fight beside them), rally (count 1-3 helpers, who e.g. \"guildmates\"), ")
              .Append("guards (you go and tell the city watch - about 30 minutes; they walk extra rounds and join a later fight), go (place - the PLAYER goes there), fight (place, foe, count 1-4, who), talk (name of a townsperson), ")
              .Append("spread (text), quest (kind, foe, title, text), report (they come back to you), ")
              .Append("errand (YOU go ALONE to place, without the player; text = what you do there; count 1-3 + who = people you bring back), ")
              .Append("meet (place + hour 0-23: where and when you meet the player again, with anyone you bring), ")
              .Append("accuse (name + text: report that townsperson to the watch - the watch really investigates: jail, a fine, or nothing without proof), ")
              .Append("tell (name + text: pass a message or warning to that townsperson), give (count gold; name = who gets it, empty = the player), ")
              .Append("fetch (the PLAYER finds and brings you something - herbs, plants: who = what, count 1-3 kinds; you wait here), ")
              .Append("persuade (place + text: the PLAYER goes to that place and convinces someone who works there to back you - a guild, temple, noble or master whose yes your goal needs), ");
            NpcPlanAct.Rules(sb);
            sb.Append("Every step must be one of these; use act for any other real deed (buying, stealing, burning, sabotage, building, mending, helping). ")
              .Append("Gathering people is never the end: after the meeting, add what they were gathered for (fight, go + talk, spread, quest). ")
              .Append("outcome = one sentence: what success brings. ")
              .Append("If the player says go yourself / alone / do not follow me, use errand - never follow. ")
              .Append("Example: {\"goal\":\"bring fighters to the tavern\",\"steps\":[{\"do\":\"errand\",\"place\":\"The Fighters Guild\",\"text\":\"ask for help\",")
              .Append("\"count\":2,\"who\":\"guild fighters\"},{\"do\":\"meet\",\"place\":\"The Toad and Goat\",\"hour\":17},{\"do\":\"report\"}]}. ")
              .Append("place = an exact name from your places list, or empty for right here. foe one of: ").Append(NpcPlanParty.FoeList()).Append(". ")
              .Append("Example: {\"goal\":\"take the thieves at the tavern\",\"steps\":[{\"do\":\"follow\"},{\"do\":\"rally\",\"count\":2,\"who\":\"guildmates\"},")
              .Append("{\"do\":\"fight\",\"place\":\"The Toad and Goat\",\"foe\":\"Thief\",\"count\":3,\"who\":\"the thieves\"},{\"do\":\"report\"}]}. ")
              .Append("If you say you will come, gather people or act, the plan must say it too; if you refuse, leave plan empty and say why.\n");
        }

        /// <summary>Corrects a plan the AI wrote so it matches the words (go alone, meet there at five).</summary>
        public static void Fix(NpcProfile p, NpcReply r, string playerLine)
        {
            if (r.Plan == null)
                return;
            Shape(r.Plan, NpcPlanIntent.Heard(r, playerLine) + " " + Recent(p), NpcPlanIntent.Said(r));
            NpcPlanDeeds.Infer(r.Plan, p, r.Say + " " + playerLine + " " + Recent(p));
        }

        /// <summary>The last lines of this talk. Reason: "go yourself" is often said a few lines before the NPC agrees.</summary>
        static string Recent(NpcProfile p)
        {
            var sb = new StringBuilder();
            for (int i = System.Math.Max(0, p.Chat.Count - 6); i < p.Chat.Count; i++)
                if (p.Chat[i].StartsWith("Player:"))
                    sb.Append(' ').Append(p.Chat[i].Substring(7));
            return sb.ToString();
        }

        /// <summary>
        /// Later in the same talk the two agree on more ("meet me at the Toad and Goat", "five it is"): the running plan
        /// with this NPC takes it in. Returns the line for the talk window, or empty.
        /// </summary>
        public static string Amend(NpcProfile p, NpcReply r, string playerLine)
        {
            ActivePlan plan = NpcPlan.Of(p.Key);
            if (plan == null || r.Plan != null || r.Hostility >= 2 || string.IsNullOrEmpty(playerLine))
                return "";
            if (!Shape(plan, NpcPlanIntent.Heard(r, playerLine) + " " + Recent(p), NpcPlanIntent.Said(r)))
                return "";
            if (!plan.Waiting)
                NpcPlanErrand.Begin(plan, p);
            NpcWorldStore.MarkDirty();
            NpcProfileStore.MarkDirty();
            var parts = new List<string>();
            foreach (PlanStep s in plan.Steps)
                if (!s.Done)
                    parts.Add(NpcPlan.Describe(s));
            string line = "Plan now: " + string.Join(", then ", parts.ToArray()) + ".";
            return "(" + line + ")";
        }

        /// <summary>Applies what the words say to the plan. Returns true when something changed.</summary>
        static bool Shape(ActivePlan plan, string playerLine, string say)
        {
            bool changed = false;
            string both = playerLine + " " + say;
            string placeName = null;
            // Reason: when judged, no deal agreed this turn means nothing changes; the refusal words are the fallback.
            bool judged = NpcMeaning.Judged;
            bool refused = judged ? NpcMeaning.Now.Deal.Length == 0 : Refuses.IsMatch(say);
            // #region agent log
            if (judged)
                NpcHandover.Dbg("H48", "plan shape judged", "{\"goal\":" + NpcHandover.Q(plan.Goal) + ",\"deal\":" + NpcHandover.Q(NpcMeaning.Now.Deal) + ",\"refused\":" + NpcHandover.B(refused) + "}");
            // #endregion
            if (refused)
                return false;
            bool accepts = judged || Going.IsMatch(say) || Agrees.IsMatch(say) || Accepts.IsMatch(say);
            // Reason: "I shall visit the Fighters Guild" in a plan where they do not come along is their own errand.
            if (!plan.OwnerComes && !Together.IsMatch(say) && Going.IsMatch(say) && Open(plan, "follow") == null)
                foreach (PlanStep s in plan.Steps)
                    if (!s.Done && s.Do == "go" && s.Place.Length > 3 && say.ToLowerInvariant().Contains(Bare(s.Place)))
                    {
                        s.Do = "errand";
                        s.AtMinute = -1;
                        changed = true;
                    }
            if (SentOff(playerLine, say) && accepts)
            {
                // Reason: "go yourself, don't follow me" - the places of the plan are where THEY go, alone.
                bool hasErrand = false;
                foreach (PlanStep s in plan.Steps)
                {
                    if (s.Done) continue;
                    if (s.Do == "go") { s.Do = "errand"; s.AtMinute = -1; changed = true; }
                    if (s.Do == "errand") hasErrand = true;
                }
                if (plan.Steps.RemoveAll(s => !s.Done && s.Do == "follow") > 0 || plan.OwnerComes)
                {
                    plan.OwnerComes = false;
                    changed = true;
                }
                int errandAt = hasErrand ? 0 : NpcTownGuide.FindPlace(say, out placeName);
                if (errandAt == 0 && !hasErrand)
                    errandAt = NpcTownGuide.FindPlace(playerLine, out placeName);
                if (errandAt != 0)
                {
                    plan.Steps.Insert(FirstOpen(plan), new PlanStep { Do = "errand", Place = placeName, Building = errandAt, Text = NpcProfileStore.Clip(say, 80) });
                    GameManager.Instance.PlayerGPS.DiscoverBuilding(errandAt);
                    changed = true;
                }
            }
            PlanStep errand = Open(plan, "errand");
            if (errand != null && errand.Count == 0 && Bring.IsMatch(both))
            {
                errand.Count = 2;
                errand.Who = "people from " + (errand.Place.Length > 0 ? errand.Place : "town");
                changed = true;
            }

            PlanStep meet = Open(plan, "meet");
            // Reason: the meeting place is the one named after "meet ..." - the errand place is usually named first.
            string source = say;
            Match cue = MeetCue.Match(say);
            if (!cue.Success && accepts)
            {
                source = playerLine;
                cue = MeetCue.Match(playerLine);
            }
            if (cue.Success)
            {
                int building = NpcTownGuide.FindPlace(source.Substring(cue.Index), out placeName);
                if (building != 0 && (errand == null || (building != errand.Building && placeName != errand.Place)))
                {
                    if (meet == null)
                    {
                        meet = new PlanStep { Do = "meet" };
                        int at = plan.Steps.FindIndex(s => !s.Done && s.Do == "report");
                        plan.Steps.Insert(at >= 0 ? at : plan.Steps.Count, meet);
                    }
                    if (meet.Building != building)
                    {
                        meet.Place = placeName;
                        meet.Building = building;
                        NpcWaypoint.Set(building, placeName);
                        changed = true;
                    }
                }
            }
            if (meet != null)
            {
                int hour = NpcDates.HourIn(both);
                if (hour >= 0 && hour != meet.Hour)
                {
                    meet.Hour = hour;
                    meet.AtMinute = -1;
                    if (errand != null) errand.AtMinute = -1;
                    changed = true;
                }
            }
            if (changed && Open(plan, "report") == null)
                plan.Steps.Add(new PlanStep { Do = "report" });
            return changed;
        }

        static string Bare(string place)
        {
            string p = place.ToLowerInvariant();
            return p.StartsWith("the ") ? p.Substring(4) : p;
        }

        /// <summary>The player plainly sends them off to do something, without going along ("please go and warn the hunters").</summary>
        public static bool SendsOff(string playerLine)
        {
            return !string.IsNullOrEmpty(playerLine) && Request.IsMatch(playerLine) && !PlayerTogether.IsMatch(playerLine);
        }

        /// <summary>The words send the NPC alone ("walk over yourself", "I'll go by myself", "please go and warn her").</summary>
        public static bool GoesAlone(string words)
        {
            return !string.IsNullOrEmpty(words) && (Alone.IsMatch(words) || SaysAlone.IsMatch(words) || SendsOff(words));
        }

        /// <summary>The player sends them off without going along: "go yourself", or "please go to the guild and tell them".</summary>
        static bool SentOff(string playerLine, string say)
        {
            // Reason: the words say who goes; when judged, the AI says whether the player really asked it of them.
            NpcMeaning m = NpcMeaning.Now;
            bool asked = Request.IsMatch(playerLine) && (!NpcMeaning.Judged || m.Player == NpcMeaning.Request || m.DealBy == "player");
            return Alone.IsMatch(playerLine) || SaysAlone.IsMatch(say) || (asked && !PlayerTogether.IsMatch(playerLine));
        }

        static PlanStep Open(ActivePlan plan, string verb)
        {
            foreach (PlanStep s in plan.Steps)
                if (!s.Done && s.Do == verb)
                    return s;
            return null;
        }

        static int FirstOpen(ActivePlan plan)
        {
            int i = plan.Steps.FindIndex(s => !s.Done);
            return i >= 0 ? i : plan.Steps.Count;
        }

        static string FoeWord(string text)
        {
            string t = text.ToLowerInvariant();
            if (t.Contains("thie")) return "Thief";
            if (t.Contains("assassin")) return "Assassin";
            if (t.Contains("orc")) return "Orc";
            if (t.Contains("cult") || t.Contains("witch") || t.Contains("mage")) return "Sorcerer";
            return "Rogue";
        }

        static int CountIn(string text)
        {
            Match m = Regex.Match(text, @"\b([1-4]|two|three|four)\b", RegexOptions.IgnoreCase);
            if (!m.Success) return 2;
            switch (m.Value.ToLowerInvariant()) { case "two": return 2; case "three": return 3; case "four": return 4; }
            return int.Parse(m.Value);
        }
    }
}
