// NPC Minds - "talk to" steps that mean something. A plan step "talk to Uthistyr" for "investigate the threat from
// Dunywyr" is done only once the player actually asks Uthistyr about it - saying hello is not investigating. Meeting
// the very person the plan is about ("find Dunywyr" - talk to Dunywyr) is the deed itself and counts at once.
// A plan to find, confront or question someone always ends with seeing that person, not just a witness.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPlanTalk
    {
        static readonly Regex Seek = new Regex(
            @"\b(find|locate|track\s+down|hunt\s+down|search\s+for|look\s+for|confront|question|catch|face|meet|see|visit|warn|stop)\b",
            RegexOptions.IgnoreCase);

        static readonly HashSet<string> Common = new HashSet<string>
        {
            "about", "their", "there", "where", "which", "other", "these", "those", "would", "could", "should", "around",
            "along", "together", "people", "townsfolk", "someone", "stranger", "player", "town", "really", "something",
            "after", "before", "against", "from", "with", "into", "what", "whether", "while",
            "find", "locate", "search", "look", "talk", "help", "spread", "word", "tell", "plan", "them", "they", "this", "that",
        };

        /// <summary>A plan about finding someone gets a step to really see them (after any witnesses), before reporting back.</summary>
        public static void EnsureSought(ActivePlan plan, NpcProfile owner)
        {
            if (plan == null || owner == null || string.IsNullOrEmpty(plan.Goal) || !Seek.IsMatch(plan.Goal))
                return;
            NpcProfile sought = NpcPlanDeeds.Named(owner.Region, owner.Town, plan.Goal, owner.Key);
            if (sought == null || sought.Status == "dead")
                return;
            // Reason: an errand aimed at the person already takes the owner to them - a second "talk to" is busywork.
            if (plan.Steps.Exists(s => s.Name == sought.Name && (s.Do == "talk" || s.Do == "tell" || s.Do == "accuse" || s.Do == "errand" || s.Do == NpcPlanAct.Verb)))
                return;
            int at = plan.Steps.FindIndex(s => s.Do == "report");
            plan.Steps.Insert(at >= 0 ? at : plan.Steps.Count, new PlanStep { Do = "talk", Name = sought.Name });
        }

        /// <summary>Meeting a talk target: done at once when they are who the plan is about, otherwise a hint what to ask.</summary>
        public static void OnMeet(ActivePlan plan, PlanStep s, NpcProfile p)
        {
            if (IsSubject(plan, p))
            {
                NpcPlan.Complete(plan, s, "You found " + p.Name + ".");
                return;
            }
            NpcHud.Say("Ask " + p.Name + " about it: " + plan.Goal + ".", 5f);
        }

        /// <summary>
        /// After each reply of a talk target. Finding the sought person or bringing news ends the step at once; an
        /// informant's step ends only when their reply really gave what they know about the subject.
        /// </summary>
        public static void OnSaid(NpcProfile p, string playerLine, string reply)
        {
            if (p == null || string.IsNullOrEmpty(playerLine))
                return;
            foreach (ActivePlan plan in NpcPlan.All.ToArray())
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s == null || s.Do != "talk" || !Is(plan, s, p))
                    continue;
                if (IsSubject(plan, p))
                {
                    NpcPlan.Complete(plan, s, "You asked " + p.Name + " about it.");
                    continue;
                }
                if (!Raises(plan, s, p, playerLine))
                    continue;
                NpcProfile subject = Subject(plan, p.Name);
                if (subject == null || subject.Key == plan.OwnerKey)
                    NpcPlan.Complete(plan, s, "You asked " + p.Name + " about it.");
                else if (Helped(plan, p))
                {
                    Brought(plan, p, subject);
                    NpcPlan.Complete(plan, s, "You gave " + p.Name + " the news.");
                }
                else if (Told(reply, subject))
                {
                    Learned(plan, p, subject);
                    DropOtherInformants(plan, s, subject);
                    NpcPlan.Complete(plan, s, p.Name + " told you what they know.");
                }
                else
                    NpcHud.Say(p.Name + " has not told you what they know about " + subject.Name + " yet - insist, convince them, or offer gold.", 5f);
                // #region agent log
                NpcHandover.Dbg("H34", "informant reply", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"subject\":" + NpcHandover.Q(subject != null ? subject.Name : "") +
                    ",\"helped\":" + NpcHandover.B(Helped(plan, p)) + ",\"told\":" + NpcHandover.B(subject != null && Told(reply, subject)) + ",\"wary\":" + NpcHandover.B(Wary(p)) +
                    ",\"won\":" + NpcHandover.B(won.Contains(p.Key)) + ",\"reply\":" + NpcHandover.Q(reply) + "}");
                // #endregion
            }
        }

        static readonly Regex FactNoise = new Regex(@"^(found|house|whispers|lately|townsperson|often|streets|people|about|their|there|which|where|knows|would|could|other|being|after)$");

        /// <summary>The reply names the subject and carries at least one of the real facts (work, place, rumour, deed).</summary>
        static bool Told(string reply, NpcProfile subject)
        {
            if (string.IsNullOrEmpty(reply))
                return false;
            string say = reply.ToLowerInvariant();
            var name = new HashSet<string>();
            bool named = false;
            foreach (string part in subject.Name.ToLowerInvariant().Split(' '))
            {
                name.Add(part);
                named |= part.Length >= 4 && Regex.IsMatch(say, @"\b" + Regex.Escape(part) + @"\b");
            }
            if (!named && !Regex.IsMatch(say, @"\b(he|she|him|her|they)\b"))
                return false;
            foreach (Match m in Regex.Matches(Facts(subject).ToLowerInvariant(), @"[a-z]{5,}"))
                if (!name.Contains(m.Value) && !FactNoise.IsMatch(m.Value) && say.Contains(m.Value.Length > 6 ? m.Value.Substring(0, m.Value.Length - 2) : m.Value))
                    return true;
            return false;
        }

        /// <summary>One informant gave the real facts: the other informants on the same matter are dropped; report to the owner.</summary>
        static void DropOtherInformants(ActivePlan plan, PlanStep current, NpcProfile subject)
        {
            plan.Steps.RemoveAll(x => x != current && !x.Done && x.Do == "talk" && x.Name != subject.Name && x.Name != plan.OwnerName);
            if (!plan.Steps.Exists(x => x.Do == "report" && !x.Done))
                plan.Steps.Add(new PlanStep { Do = "report" });
        }

        // Reason: a wary informant opens up only after the player wins them over (convince, intimidate, bribe roll).
        static readonly HashSet<string> won = new HashSet<string>();

        public static void Reset()
        {
            won.Clear();
            informants.Clear();
        }

        /// <summary>Some townsfolk keep what they know to themselves until pressed: by mood, nature or trade.</summary>
        static bool Wary(NpcProfile p)
        {
            int h = 0;
            foreach (char c in p.Key)
                h = h * 31 + c;
            return p.Disposition < 10 || p.Occupation == "thief" ||
                   Regex.IsMatch(p.Personality ?? "", @"suspicious|secretive|shy|cautious|greedy|grumpy|stern|guarded", RegexOptions.IgnoreCase) || (h & 3) == 0;
        }

        /// <summary>User-line truth for an informant asked about the matter: the real facts, or (wary, not won over) a hint only.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine))
                return "";
            if (NpcSkillCheck.WonKey == p.Key)
            {
                won.Add(p.Key);
                NpcSkillCheck.WonKey = null;
            }
            foreach (ActivePlan plan in NpcPlan.All)
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s == null || s.Do != "talk" || !Is(plan, s, p) || IsSubject(plan, p) || Helped(plan, p) || !Raises(plan, s, p, playerLine))
                    continue;
                NpcProfile subject = Subject(plan, p.Name);
                if (subject == null || subject.Key == plan.OwnerKey)
                    continue;
                if (Wary(p) && !won.Contains(p.Key))
                    return "\n(The truth the game knows: you do know something about " + subject.Name + ", but you are wary of this stranger. Hint that you know, " +
                           "keep the details back, and make them insist, convince you or pay. Do not send them to anyone else. " + NpcBrain.GameTag + ")";
                return "\n(The truth the game knows: what you really know about " + subject.Name + ": " + Facts(subject) + " Tell it now, plainly, naming " +
                       subject.Name + ". Do not send them to anyone else for it. " + NpcBrain.GameTag + ")";
            }
            return "";
        }

        // Reason: an informant already answered another's plan; the talk after that ("yes please") must not plan it again.
        static readonly HashSet<string> informants = new HashSet<string>();

        /// <summary>The real person the plan is about; a story-made name ("my rival Dunywyr") becomes a real townsperson.</summary>
        public static NpcProfile Subject(ActivePlan plan, string skipName)
        {
            string text = plan.Goal + " " + plan.Outcome;
            if (!string.IsNullOrEmpty(skipName))
                foreach (string part in skipName.Split(' '))
                    if (part.Length > 2)
                        text = Regex.Replace(text, @"\b" + Regex.Escape(part) + @"('s)?\b", "");
            NpcProfile s = NpcPlanDeeds.Named(plan.Region, plan.Town, text, plan.OwnerKey);
            if (s != null)
                return s;
            for (Match m = Regex.Match(text, @"\b[A-Z][a-z]{2,}\s+[A-Z][a-z]{3,}\b"); m.Success; m = m.NextMatch())
            {
                // Reason: a plan's own words ("find the Black Horse") are not proof anyone exists - only a name the town talks of is made real.
                if (m.Value == plan.OwnerName || !NpcNamedPeople.TownTalksOf(plan.Region, plan.Town, m.Value))
                    continue;
                NpcProfile made = NpcNamedPeople.Ensure(plan.Region, plan.Town, m.Value, text);
                if (made != null)
                    return made;
            }
            return null;
        }

        /// <summary>What the listener really knows of the subject - all from the game: work, where they are, rumours, deeds.</summary>
        static string Facts(NpcProfile who)
        {
            var sb = new StringBuilder();
            sb.Append(who.Name).Append(" is ").Append(string.IsNullOrEmpty(who.Occupation) ? "a townsperson" : NpcWords.A(who.Occupation));
            NpcPeopleFinder.Whereabouts w = NpcPeopleFinder.Where(who);
            sb.Append(w.Gone != null ? " and " + w.Gone : w.Building != 0 ? ", found at " + w.Place : ", often seen in the streets").Append('.');
            if (!string.IsNullOrEmpty(who.Secret))
                sb.Append(" Whispers say: ").Append(NpcProfileStore.Clip(who.Secret, 140)).Append('.');
            string deed = who.Memories.FindLast(m => m.IndexOf("stranger", System.StringComparison.OrdinalIgnoreCase) < 0 && !m.StartsWith("People in"));
            if (!string.IsNullOrEmpty(deed))
                sb.Append(" Lately: ").Append(NpcProfileStore.Clip(deed, 140));
            return sb.ToString();
        }

        /// <summary>The player got real information: it goes into the plan, the owner's memory and the journal.</summary>
        static void Learned(ActivePlan plan, NpcProfile from, NpcProfile subject)
        {
            string facts = Facts(subject);
            informants.Add(from.Key);
            plan.Progress.Add(from.Name + " told you: " + facts);
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner != null)
                NpcProfileStore.AddMemory(owner, "Through the stranger I learned from " + from.Name + ": " + NpcProfileStore.Clip(facts, 200));
            NpcWorldStore.Record(NpcWorldStore.Town(plan.Region, plan.Town), "You learned from " + from.Name + " about " + subject.Name + ": " + facts);
            // #region agent log
            NpcHandover.Dbg("H31", "talk learned", "{\"from\":" + NpcHandover.Q(from.Name) + ",\"subject\":" + NpcHandover.Q(subject.Name) + ",\"facts\":" + NpcHandover.Q(facts) + "}");
            // #endregion
        }

        /// <summary>The next step happens somewhere else: a "go" just before it does nothing there (temple, then his house).</summary>
        public static bool Elsewhere(PlanStep next, string place, NpcProfile owner)
        {
            string there = next.Place;
            if (string.IsNullOrEmpty(there) && (next.Do == "talk" || next.Do == "tell" || next.Do == "accuse"))
            {
                NpcProfile who = NpcProfileStore.FindByName(owner.Region, owner.Town, next.Name) ?? NpcPlanDeeds.Named(owner.Region, owner.Town, next.Name, owner.Key);
                NpcPeopleFinder.Whereabouts w = who != null ? NpcPeopleFinder.Where(who) : null;
                there = w != null && w.Gone == null && w.Building != 0 ? w.Place : "";
            }
            bool away = !string.IsNullOrEmpty(there) && !string.IsNullOrEmpty(place) && !NpcPlanDeeds.SamePlace(there, place);
            // #region agent log
            if (away) NpcHandover.Dbg("H32", "pointless go dropped", "{\"place\":" + NpcHandover.Q(place) + ",\"next\":" + NpcHandover.Q(next.Do + " " + next.Name + " at " + there) + "}");
            // #endregion
            return away;
        }

        /// <summary>The talk target is the one the plan helps ("assist Uthane in ..."): the player brings them news, not asks.</summary>
        static bool Helped(ActivePlan plan, NpcProfile p)
        {
            return plan.OwnerKey != p.Key && Named(plan, p) && !IsSubject(plan, p);
        }

        /// <summary>The player delivered what the plan's owner really knows about the subject to the one being helped.</summary>
        static void Brought(ActivePlan plan, NpcProfile to, NpcProfile subject)
        {
            string facts = Facts(subject);
            plan.Progress.Add("You brought " + to.Name + " " + plan.OwnerName + "'s news: " + facts);
            NpcProfileStore.AddMemory(to, "Through the stranger, " + plan.OwnerName + " told me about " + subject.Name + ": " + NpcProfileStore.Clip(facts, 200));
            NpcWorldStore.Record(NpcWorldStore.Town(plan.Region, plan.Town), "You brought " + to.Name + " news about " + subject.Name + ": " + facts);
            // #region agent log
            NpcHandover.Dbg("H31", "talk brought", "{\"to\":" + NpcHandover.Q(to.Name) + ",\"subject\":" + NpcHandover.Q(subject.Name) + ",\"facts\":" + NpcHandover.Q(facts) + "}");
            // #endregion
        }

        static readonly Regex ActAsk = new Regex(@"\b(can|could|would|will)\s+you\b|\btry\s+to\b|\bgo\s+and\b|\b(follow|watch|spy|shadow|tail|keep\s+an\s+eye|find\s+out|report\s+back|look\s+into)\b", RegexOptions.IgnoreCase);

        /// <summary>The player asks the informant to do something themselves ("follow him and report back") - that may become their plan.</summary>
        public static bool AskedToAct(string playerLine)
        {
            bool words = !string.IsNullOrEmpty(playerLine) && ActAsk.IsMatch(playerLine);
            bool asked = NpcMeaning.Judged ? !string.IsNullOrEmpty(playerLine) && NpcMeaning.Now.Player == NpcMeaning.Request : words;
            // #region agent log
            NpcHandover.Dbg("H48", "talk target asked judged", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"player\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                ",\"words\":" + NpcHandover.B(words) + ",\"asked\":" + NpcHandover.B(asked) + "}");
            // #endregion
            // #region agent log
            NpcHandover.Dbg("H36", "talk target asked to act", "{\"line\":" + NpcHandover.Q(playerLine) + ",\"asked\":" + NpcHandover.B(asked) + "}");
            // #endregion
            return asked;
        }

        /// <summary>This person is someone a plan sends the player to - they answer it, they never start a plan of their own about it.</summary>
        public static bool IsTarget(NpcProfile p)
        {
            if (p == null)
                return false;
            if (informants.Contains(p.Key))
                return true;
            foreach (ActivePlan plan in NpcPlan.All)
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s != null && s.Do == "talk" && plan.OwnerKey != p.Key && Is(plan, s, p))
                    return true;
            }
            return false;
        }

        /// <summary>Tells the talk target why the player came, so they answer about the matter.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            foreach (ActivePlan plan in NpcPlan.All)
            {
                PlanStep s = plan.Waiting ? null : NpcPlan.Next(plan);
                if (s == null || s.Do != "talk" || !Is(plan, s, p) || IsSubject(plan, p))
                    continue;
                NpcProfile subject = Subject(plan, p.Name);
                if (subject != null && subject.Key != plan.OwnerKey && Helped(plan, p))
                {
                    sb.Append(plan.OwnerName).Append(" sends the player to you with news about ").Append(subject.Name).Append(": ")
                      .Append(Facts(subject)).Append(" This is real; take it in, react to it and use it. Do not send the player anywhere else for it.\n");
                    continue;
                }
                sb.Append("The player may come to ask you about ").Append(plan.OwnerName).Append("'s plan: ").Append(plan.Goal)
                  .Append(s.Text.Length > 0 ? " (" + s.Text + ")" : "")
                  .Append(". Never send them back to ").Append(plan.OwnerName).Append(" for it, and start no plan of your own about it.\n");
            }
        }

        /// <summary>The step is about talking to this person.</summary>
        public static bool Is(ActivePlan plan, PlanStep s, NpcProfile p)
        {
            if (string.IsNullOrEmpty(s.Name) || string.IsNullOrEmpty(p.Name))
                return false;
            NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
            return t != null ? t.Key == p.Key : string.Equals(s.Name, p.Name, System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The person is the one the plan is about (named in its goal), so meeting them is the point.</summary>
        static bool IsSubject(ActivePlan plan, NpcProfile p)
        {
            // Reason: "assist Uthane in learning about Dunywyr" names Uthane, but Dunywyr is who it is about.
            return Named(plan, p) && Subject(plan, p.Name) == null;
        }

        static bool Named(ActivePlan plan, NpcProfile p)
        {
            string goal = (plan.Goal ?? "").ToLowerInvariant();
            string name = p.Name.ToLowerInvariant();
            return goal.Contains(name) || Regex.IsMatch(goal, @"\b" + Regex.Escape(name.Split(' ')[0]) + @"\b");
        }

        /// <summary>The player's line touches the matter: a person, place or key word of the goal (not the listener's own name).</summary>
        static bool Raises(ActivePlan plan, PlanStep s, NpcProfile p, string playerLine)
        {
            string line = playerLine.ToLowerInvariant();
            var own = new HashSet<string>(p.Name.ToLowerInvariant().Split(' '));
            foreach (Match m in Regex.Matches((plan.Goal + " " + s.Text + " " + plan.OwnerName).ToLowerInvariant(), @"[a-z']{4,}"))
            {
                string w = m.Value.Trim('\'');
                if (w.EndsWith("'s"))
                    w = w.Substring(0, w.Length - 2);
                if (w.Length < 4 || own.Contains(w) || Common.Contains(w))
                    continue;
                // Reason: "investigate" matches "investigation", "threat" matches "threatened" - but "Masterton" never
                // matches "Masterford".
                string stem = w.Length <= 5 ? w : w.Substring(0, System.Math.Max(5, w.Length - 2));
                if (Regex.IsMatch(line, @"\b" + Regex.Escape(stem)))
                    return true;
            }
            return false;
        }

        /// <summary>A known person of the town whose full name, or first name, is in the text (skipKey never).</summary>
        public static NpcProfile Named(string region, string town, string text, string skipKey)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            // Reason: the person named first in the text wins; a first name alone counts only when one person has it.
            string t = text.ToLowerInvariant();
            NpcProfile best = null, byFirst = null;
            int bestAt = int.MaxValue, firstAt = int.MaxValue, firstCount = 0;
            // Reason: "assist Ysyn Ashcroft in fetching the watchmen" named the owner; with the owner skipped, "Ysyn" looked
            // unique and Ysyn Hawksley became the one to seek. The skipped person's name is cut out and their first name still counts.
            NpcProfile skip = string.IsNullOrEmpty(skipKey) ? null : NpcProfileStore.FindByKey(skipKey);
            if (skip != null && !string.IsNullOrEmpty(skip.Name))
            {
                string sn = skip.Name.ToLowerInvariant();
                t = t.Replace(sn, " ");
                string sf = sn.Split(' ')[0];
                if (sf.Length >= 4 && Regex.IsMatch(t, @"\b" + Regex.Escape(sf) + @"\b"))
                    firstCount++;
            }
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (p.Key == skipKey || string.IsNullOrEmpty(p.Name))
                    continue;
                string n = p.Name.ToLowerInvariant();
                int at = t.IndexOf(n, System.StringComparison.Ordinal);
                if (at >= 0 && at < bestAt) { best = p; bestAt = at; }
                string first = n.Split(' ')[0];
                Match m = first.Length >= 4 ? Regex.Match(t, @"\b" + Regex.Escape(first) + @"\b") : Match.Empty;
                if (m.Success) { firstCount++; if (m.Index < firstAt) { byFirst = p; firstAt = m.Index; } }
            }
            return best != null ? best : (firstCount == 1 ? byFirst : null);
        }
    }
}
