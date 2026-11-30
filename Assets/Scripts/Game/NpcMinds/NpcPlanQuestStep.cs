// NPC Minds - the plan step that hands the player a real job (quest), and its end.
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcPlan
    {
        static PlanStep fullWarned;
        static void StartQuest(ActivePlan plan, PlanStep s)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            // Reason: a job that could not start is never "done" - it waits until a job slot is free (or the plan runs out).
            if (owner == null || QuestForge.CountActive() >= QuestForge.MaxActiveQuests)
            {
                if (fullWarned != s) { fullWarned = s; NpcHud.Say("Finish one of your open jobs first - then " + plan.OwnerName + "'s job starts.", 6f); }
                return;
            }
            var req = new QuestRequest { Kind = s.Kind, Foe = s.Foe, Title = s.Title, Brief = s.Text, Success = "It is done." };
            QuestForge.LastQuestName = "";
            string title = QuestForge.TryStart(owner, req);
            s.QuestName = QuestForge.LastQuestName.Length > 0 ? QuestForge.LastQuestName : "-";
            if (title == null)
                Fail(plan, "(That job could not be set up - the plan is called off.)");
            else
            {
                NpcHud.Say("New task: " + title + " (check your journal)", 5f);
                plan.UntilMinute = Mathf.Max(plan.UntilMinute, NpcProfileStore.CurrentMinute() + 14 * 1440);
            }
            NpcWorldStore.Save();
        }

        public static void OnQuestEnded(string questName, bool success)
        {
            foreach (ActivePlan plan in All.ToArray())
            {
                PlanStep s = plan.Waiting ? null : Next(plan);
                if (s == null || s.Do != "quest" || s.QuestName != questName)
                    continue;
                if (success) Complete(plan, s, "That part of the plan is done.");
                else Finish(plan, false, "The task failed.");
            }
        }
    }
}
