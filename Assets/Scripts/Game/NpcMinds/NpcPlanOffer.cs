// NPC Minds - a task the NPC thinks up is an OFFER: it is only put to the player, and starts when the player says
// yes. "No" turns it down and the talk moves on. A plan the player asked for and the NPC simply agreed to starts at once.
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcPlanOffer
    {
        static readonly Regex Yes = new Regex(@"^\W*(yes+|yse|yeah?|yep|yup|ya|aye|sure?|sue|shure|ok(ay)?|alright|all\s+right|deal|agreed|of\s+course|fine|very\s+well|certainly|gladly|count\s+me\s+in)\b|" +
            @"\b(i\s+accept|i'?ll\s+(do|help|take|bring|get|find|go)|i\s+will\s+(do|help|take|bring|get|find|go)|let'?s\s+do\s+it|you\s+have\s+a\s+deal|i'?m\s+in)\b", RegexOptions.IgnoreCase);
        static readonly Regex No = new Regex(@"^\W*(no|nope|nah|not\s+now|maybe\s+later|later|never)\b|" +
            @"\b(i\s+(can'?t|cannot|won'?t|will\s+not|refuse|decline)|not\s+interested|no\s+thanks|forget\s+it|find\s+someone\s+else)\b", RegexOptions.IgnoreCase);
        static readonly Regex Question = new Regex(@"\?\s*$|^\W*(do|does|did|can|could|would|will|what|how|why|where|who|which|is|are|should|shall)\b", RegexOptions.IgnoreCase);

        static readonly Regex PlayerAsks = new Regex(@"^\W*(please\s+)?(go|tell|warn|alert|call|gather|bring|fetch|find|meet|fight|attack|confront|help|follow|come|wait|guard|" +
            @"protect|show|lead|take|give|hide|run|stop|deliver|escort|search|hunt|rescue|spread|report|kill|arrest)\b|\b(can|could|would|will)\s+(you|u)\s+(please\s+)?\w+|" +
            @"\bi\s+(want|need)\s+you\s+to\b|\b(let'?s|let\s+us|we\s+(should|must|could))\b|\bplease\b", RegexOptions.IgnoreCase);
        static readonly Regex InfoAsk = new Regex(@"^\W*tell\s+me\b|\b(can|could|would|will)\s+(you|u)\s+(please\s+)?(tell|show)\s+me\s+(where|who|what|how|about|if|when)\b|" +
            @"\b(can|could|would|will)\s+(you|u)\s+(do|make|brew|sell)\s+(me\s+)?(a|an|some)\b", RegexOptions.IgnoreCase);

        static readonly Regex NpcAsks = new Regex(@"\?|\b(if\s+you\s+(could|would|can|bring|find|fetch|get)|would\s+you|could\s+you|can\s+you|will\s+you|" +
            @"(bring|fetch|find|get|gather)\s+(me|those|them|some)|i\s+need\s+(you|some|a|the)|help\s+me)\b", RegexOptions.IgnoreCase);

        /// <summary>The player says yes (or "I'll bring them") to what the NPC asked of them in the line before.</summary>
        static readonly Regex Accept = new Regex(@"\b(i\s+accept|i'?ll\s+(do|help|take|bring|get|find|go)|i\s+will\s+(do|help|take|bring|get|find|go)|let'?s\s+do\s+it|(you\s+have|it'?s)\s+a\s+deal|i'?m\s+in|count\s+me\s+in)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// A clear yes: a short one ("yeah, sure", "ok") or an acceptance said in words ("I'll do it"). Reason: "Alright, let
        /// me tell you this. You are a fake NPC..." opens a new subject - it accepts nothing.
        /// </summary>
        public static bool IsYes(string line)
        {
            line = (line ?? "").Replace('\u2019', '\'');
            if (No.IsMatch(line))
                return false;
            return Accept.IsMatch(line) || (Yes.IsMatch(line) && line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length <= 6);
        }

        public static bool AcceptsAsk(NpcProfile p, NpcReply r, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || !IsYes(playerLine) || No.IsMatch(playerLine))
                return false;
            string me = p.Name + ": ", now = me + NpcProfileStore.Clip(r.Say ?? "", 300);
            for (int i = p.Chat.Count - 1; i >= 0; i--)
                if (p.Chat[i].StartsWith(me) && p.Chat[i] != now)
                    return NpcAsks.IsMatch(p.Chat[i]);
            return false;
        }

        static readonly Dictionary<string, ActivePlan> offers = new Dictionary<string, ActivePlan>();
        static string answeredKey;

        /// <summary>
        /// True when this new plan must be put to the player first: work the NPC hands the player (a fetch, a quest), or any
        /// plan while the NPC is still asking or the player only asked a question - nobody has said yes yet.
        /// </summary>
        public static bool NeedsYes(NpcReply r, string playerLine)
        {
            bool fetch = r.Plan != null && r.Plan.Steps.Exists(x => x.Do == NpcPlanFetch.Verb || x.Do == NpcPersuade.Verb || x.Do == "quest");
            // Reason: "I'll go warn the farmers now" is her own promise - it was held as an offer and got "Will you do it?"
            // added, asking the player to do what she had just said she would do herself.
            bool vowed = !fetch && NpcPlanner.Vow(r.Say).Length > 0;
            // Reason: "I'll do it - if you cover my herbs next time. I'll tell the watch" is her promise; the herbs are only
            // a condition, yet the plant words held her own plan as an offer for a second yes.
            bool work = fetch || (!vowed && NpcPlanFetch.IsPlantTask(new PlanStep { Text = r.Say ?? "" }));
            // #region agent log
            NpcHandover.Dbg("H142", "needs yes", "{\"vowed\":" + NpcHandover.B(vowed) + ",\"work\":" + NpcHandover.B(work) + ",\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + "}");
            // #endregion
            if (vowed)
                return false;
            // Reason: a deal the AI judged as agreed by both already holds the player's yes - asking again would loop.
            if (NpcMeaning.Judged)
                return NpcMeaning.Now.Deal.Length == 0;
            string line = playerLine ?? "";
            if (IsYes(line) && !No.IsMatch(line))
                return false;
            bool asking = (r.Say ?? "").TrimEnd().EndsWith("?");
            bool agreed = r.Intent != null && r.Intent.Agreed;
            // Reason: a plan starts at once only when the player asked for the deed - the NPC's own idea, a story about
            // their life or an answer to a question waits for the player's yes.
            bool asked = PlayerAsks.IsMatch(line) && !InfoAsk.IsMatch(line);
            return work || asking || !asked || (Question.IsMatch(line) && !agreed);
        }

        /// <summary>The NPC's words end on the question, so the player knows an answer is wanted.</summary>
        public static void Ask(NpcReply r)
        {
            if (!(r.Say ?? "").TrimEnd().EndsWith("?"))
                r.Say = (r.Say ?? "").TrimEnd() + " Will you do it?";
        }

        /// <summary>Keeps the plan as an offer until the player answers. Returns the game line for the chat.</summary>
        public static string Hold(NpcProfile p, ActivePlan plan)
        {
            if (p == null || plan == null)
                return "";
            offers[p.Key] = plan;
            // #region agent log
            NpcHandover.Dbg("H25", "offer held", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"goal\":" + NpcHandover.Q(plan.Goal) + "}");
            // #endregion
            return "(" + p.Name + " offers you a task: " + plan.Goal + ". Say yes to take it on, or no to turn it down.)";
        }

        /// <summary>Before the reply: the AI learns the player's answer to its open offer.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            string job = NpcQuestOffer.Truth(p);
            ActivePlan offer;
            if (p == null || !offers.TryGetValue(p.Key, out offer))
                return job;
            // Reason: the AI judges the answer itself (meaning.answer) - the game only states the facts of the offer.
            if (!CanStart(p, offer))
                return job + "\n(The truth the game knows: you offered the stranger a task (" + offer.Goal + "), but it CANNOT go ahead now - if they accept, say so plainly and do not tell them what to do for it. " + NpcBrain.GameTag + ")";
            // Reason: after "yes" she still asked for the herbs of the plan this offer replaces - the old plan was all she was told.
            ActivePlan running = NpcPlan.Of(p.Key);
            string replaces = running != null && running.Goal != offer.Goal
                ? " If they accept, it replaces your current plan (" + running.Goal + ") - never ask for that plan's tasks again."
                : "";
            return job + "\n(The truth the game knows: you offered the stranger a task (" + offer.Goal + "); it has NOT started." + replaces + " Judge their words: " +
                   "set meaning.answer to yes only if they clearly accept it, no if they turn it down, else \"\" and do not act as if it started. " +
                   "If they accept, thank them and tell them plainly what to do" +
                   (offer.Steps.Exists(st => st.Do == NpcPlanFetch.Verb) ? "; they go alone and you wait here - never say you come along or lead them" : "") + ". " + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// After the reply: a yes starts the offered plan, a no drops it. Returns the game line, or "" when the line
        /// answered nothing (the offer stays open).
        /// </summary>
        public static string Resolve(NpcProfile p, NpcTarget here, string playerLine)
        {
            answeredKey = null;
            ActivePlan offer;
            if (p == null || !offers.TryGetValue(p.Key, out offer))
                return "";
            string line = playerLine ?? "";
            bool? judgedNo = NpcMeaning.No(), judgedYes = NpcMeaning.Yes();
            bool no = judgedNo ?? No.IsMatch(line), yes = !no && (judgedYes ?? IsYes(line));
            // #region agent log
            NpcHandover.Dbg("H25", "offer answer", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"line\":" + NpcHandover.Q(line) + ",\"yes\":" + NpcHandover.B(yes) + ",\"no\":" + NpcHandover.B(no) + ",\"judged\":" + NpcHandover.B(judgedYes.HasValue) + "}");
            // #endregion
            if (!yes && !no)
                return "";
            offers.Remove(p.Key);
            answeredKey = p.Key;
            if (no)
            {
                NpcProfileStore.AddMemory(p, "I offered the stranger a task (" + offer.Goal + "), but they turned it down.");
                return "(You turned down " + p.Name + "'s task.)";
            }
            NpcPlanFetch.Shape(offer, p);
            string started = NpcPlan.Start(p, here, offer, line);
            if (started.Length > 0)
                return started;
            NpcProfileStore.AddMemory(p, "The stranger agreed to my task (" + offer.Goal + "), but it could not go ahead.");
            return "(" + p.Name + "'s task (" + offer.Goal + ") cannot go ahead now - nothing was started.)";
        }

        /// <summary>The same checks NpcPlan.Start makes first, so the talk never promises a plan the game will refuse.</summary>
        static bool CanStart(NpcProfile p, ActivePlan offer)
        {
            return NpcMindsConfig.Settings.AllowStories && p.Disposition >= NpcPlan.MinOpinion && p.Status != "dead" && NpcPlanDeeds.Real(offer);
        }

        /// <summary>True when this turn already answered an offer - no second plan may start from the same line.</summary>
        public static bool Answered(NpcProfile p)
        {
            return p != null && answeredKey == p.Key;
        }

        public static void Reset()
        {
            offers.Clear();
            answeredKey = null;
            NpcQuestOffer.Reset();
        }
    }
}
