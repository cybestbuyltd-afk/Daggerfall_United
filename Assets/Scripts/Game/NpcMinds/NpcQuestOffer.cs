// NPC Minds - a job the NPC hands out (reply action "quest") is an OFFER until the player says yes, like a task in
// NpcPlanOffer: "If you're willing, fetch herbs..." must not start a journal quest or a herb plan nobody agreed to.
// The AI judges the answer (meaning.answer); the game only holds the job and starts it on that yes.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcQuestOffer
    {
        static readonly Dictionary<string, NpcReply> held = new Dictionary<string, NpcReply>();
        // Reason: "No... wait, I changed my mind, I'll watch the hold" read as a new plan of the player's (a walk together
        // and a planner errand) because the turned-down job was gone; it stays open until the talk ends.
        static readonly Dictionary<string, NpcReply> declined = new Dictionary<string, NpcReply>();
        static string answeredKey;

        /// <summary>This turn answers a job they offered (yes, or no to an open one) - the job is the task, never a plan of its own.</summary>
        public static bool Answering(NpcProfile p)
        {
            if (p == null)
                return false;
            bool yes = NpcMeaning.Yes() ?? false, no = NpcMeaning.No() ?? false;
            return (held.ContainsKey(p.Key) && (yes || no)) || (declined.ContainsKey(p.Key) && yes);
        }

        /// <summary>This job must be put to the player first: they have not said yes to it, or the NPC is still asking ("Interested?").</summary>
        public static bool NeedsYes(NpcProfile p, NpcReply r)
        {
            // Reason: only their answer counts - "Any work for me?" came back with deal "I have a quest for you" (the NPC's own
            // offer), which read as a yes and started the job before the player heard what it was.
            // A question is never the yes either: "Any work for me?" was judged answer yes to an offer nobody had made.
            string said = p != null ? p.Chat.FindLast(c => c.StartsWith("Player:")) ?? "" : "";
            bool yes = NpcMeaning.Now.Answer == "yes" && !said.TrimEnd().EndsWith("?");
            // #region agent log
            NpcHandover.Dbg("H68", "job needs yes", "{\"answer\":" + NpcHandover.Q(NpcMeaning.Now.Answer) + ",\"deal\":" + NpcHandover.Q(NpcMeaning.Now.Deal) +
                ",\"said\":" + NpcHandover.Q(said) + ",\"yes\":" + NpcHandover.B(yes) + "}");
            // #endregion
            return p != null && (!yes || (r.Say ?? "").IndexOf('?') >= 0);
        }

        /// <summary>This turn already answered a held job - the same reply's "quest" must not start a second one.</summary>
        public static bool Answered(NpcProfile p)
        {
            return p != null && answeredKey == p.Key;
        }

        /// <summary>Keeps the job as an offer. Returns the game line telling the player how to answer.</summary>
        public static string Hold(NpcProfile p, NpcReply r)
        {
            held[p.Key] = r;
            string title = r.Quest != null && !string.IsNullOrEmpty(r.Quest.Title) ? ": " + r.Quest.Title.Trim() : "";
            // #region agent log
            NpcHandover.Dbg("H63", "job offer held", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"title\":" + NpcHandover.Q(r.Quest != null ? r.Quest.Title : null) +
                ",\"kind\":" + NpcHandover.Q(r.Quest != null ? r.Quest.Kind : r.QuestType) + ",\"brief\":" + NpcHandover.Q(r.Quest != null ? r.Quest.Brief : null) + "}");
            // #endregion
            // Reason: the NPC's own words are never rewritten - "Not right now" + an added "Will you do it?" made her offer a job she had just refused.
            return "(" + p.Name + " offers you a job" + title + ". Say yes to take it on, or no to turn it down.)";
        }

        /// <summary>Before the reply: the AI learns its job offer is still open and has NOT started.</summary>
        public static string Truth(NpcProfile p)
        {
            if (p != null && declined.ContainsKey(p.Key))
                return "\n(The truth the game knows: you offered the stranger a job and they turned it down; it has NOT started. If they now " +
                       "take it after all, set meaning.answer to yes. " + NpcBrain.GameTag + ")";
            if (p == null || !held.ContainsKey(p.Key))
                return "";
            return "\n(The truth the game knows: you offered the stranger a job; it has NOT started. Set meaning.answer to yes only if they " +
                   "clearly accept it, no if they turn it down, else \"\" and do not act as if it started. " + NpcBrain.GameTag + ")";
        }

        /// <summary>After the reply: a judged yes starts the held job (through start), a no drops it. Returns the game line, or "".</summary>
        public static string Resolve(NpcProfile p, System.Func<NpcProfile, NpcReply, string> start)
        {
            answeredKey = null;
            NpcReply job = null;
            if (p == null)
                return "";
            bool again = !held.ContainsKey(p.Key) && declined.TryGetValue(p.Key, out job);
            // Reason: a turned-down job is open for a change of mind on the very next line only - a later "yes" is about something else.
            declined.Remove(p.Key);
            if (!again && !held.TryGetValue(p.Key, out job))
                return "";
            bool yes = NpcMeaning.Yes() ?? false, no = !again && (NpcMeaning.No() ?? false);
            // #region agent log
            NpcHandover.Dbg("H61", "job offer answer", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"yes\":" + NpcHandover.B(yes) + ",\"no\":" + NpcHandover.B(no) + ",\"again\":" + NpcHandover.B(again) + "}");
            // #endregion
            if (!yes && !no)
                return "";
            held.Remove(p.Key);
            answeredKey = p.Key;
            if (no)
            {
                declined[p.Key] = job;
                NpcProfileStore.AddMemory(p, "I offered the stranger a job, but they turned it down.");
                return "(You turned down " + p.Name + "'s job.)";
            }
            return start(p, job);
        }

        public static void Reset()
        {
            held.Clear();
            declined.Clear();
            answeredKey = null;
        }
    }
}
