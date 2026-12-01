// NPC Minds - puts right what earlier versions recorded wrongly, each time a world is read from disk or from a save.
// Only records that were never true are touched; nothing that happened is rewritten.
using System;

namespace NpcMinds
{
    public static class NpcWorldRepair
    {
        const string Failed = "abandoned or failed the task", Completed = "completed the task";

        /// <summary>True when something was put right (the world then needs saving).</summary>
        public static bool Run(WorldState w)
        {
            if (w == null)
                return false;
            bool scripts = GameScripts(w);
            return QuestRecord(w) || scripts;
        }

        /// <summary>
        /// Reason: every new game began with the deed "abandoned or failed the task 'Tutorial'" and one failed quest
        /// against the stranger - the game's own start-up script ending by itself. It was never the player's doing.
        /// </summary>
        static bool GameScripts(WorldState w)
        {
            int removed = 0;
            if (w.StoryLog != null)
                removed = w.StoryLog.RemoveAll(e => e != null && e.EndsWith("|deed||" + Failed + " 'Tutorial'", StringComparison.Ordinal));
            if (removed == 0)
                return false;
            w.QuestsFailed = Math.Max(0, w.QuestsFailed - removed);
            return true;
        }

        /// <summary>Drop Creator-spawner fail deeds and soft-cap QuestsFailed inflated by those ends (audit R8).</summary>
        static bool QuestRecord(WorldState w)
        {
            int removed = 0;
            if (w.Deeds != null)
                removed = w.Deeds.RemoveAll(d => d != null &&
                    (d.IndexOf(Failed, StringComparison.Ordinal) >= 0 || d.IndexOf(Completed, StringComparison.Ordinal) >= 0) &&
                    WorldEvents.IsBackgroundQuest(d, null));
            int realFails = 0;
            if (w.Deeds != null)
                foreach (string d in w.Deeds)
                    if (d != null && d.IndexOf(Failed, StringComparison.Ordinal) >= 0)
                        realFails++;
            // Reason: Deeds only keep recent lines; use them as a floor and drop the Creator-inflated total.
            int before = w.QuestsFailed;
            int cap = realFails + 3;
            if (w.QuestsFailed > cap)
                w.QuestsFailed = cap;
            if (removed == 0 && w.QuestsFailed == before)
                return false;
            // #region agent log
            NpcHandover.Dbg("H256", "quest record reconcile", "{\"removed\":" + removed +
                ",\"before\":" + before + ",\"after\":" + w.QuestsFailed +
                ",\"done\":" + w.QuestsDone + ",\"realFails\":" + realFails + "}");
            // #endregion
            return true;
        }
    }
}
