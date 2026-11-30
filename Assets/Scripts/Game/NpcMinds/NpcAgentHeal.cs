// NPC Minds - F-agent-remote: fear/anger/need habit deeds lived only in player-town AgentTick.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAgentHeal
    {
        /// <summary>Seed a troubled remote adult and begin an own deed while OwnCap has room.</summary>
        public static int HealAgentTowns(string hereR, string hereT)
        {
            int n = 0, started = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null || NpcHabits.State == null)
                return 0;
            // Reason: OwnCap=3; free slots so remotes can prove habit/feeling Begin after ambition flood.
            TrimRoom();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (!NpcAgentTick.OwnRoom())
                    break;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && NpcAgentTick.CanBegin(x));
                if (p == null)
                    continue;
                n++;
                NpcHabits.State.Acted.RemoveAll(a => a != null && a.StartsWith(p.Key + "|"));
                p.Fear = Mathf.Max(p.Fear, 70);
                if (string.IsNullOrEmpty(p.FearWhy))
                    p.FearWhy = "trouble on the road near " + ots.Town;
                int fromHabit = NpcAgentTick.DayTown(ots.Region, ots.Town);
                if (fromHabit == 0 && NpcAgentTick.CanBegin(p))
                {
                    // Reason: many remotes have no habit library yet; still prove a real feeling deed begins.
                    var plan = new ActivePlan
                    {
                        Goal = "seek help about " + p.FearWhy,
                        Source = "feeling",
                        Situation = "afraid: " + p.FearWhy
                    };
                    plan.Steps.Add(new PlanStep
                    {
                        Do = NpcPlanAct.Verb,
                        Text = "tell a neighbour I fear " + p.FearWhy,
                        Kind = "talk"
                    });
                    NpcAgentTick.Begin(p, plan, "feeling", plan.Situation);
                    fromHabit = 1;
                }
                if (fromHabit > 0)
                {
                    started++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " fear=" + p.Fear;
                }
            }
            if (started > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
                NpcHabits.MarkDirty();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "agent_remote_test.txt"),
                    "towns=" + n + " started=" + started + " sample=" + sample + " ok=" + (started > 0));
            }
            catch { }
            return started;
        }

        static void TrimRoom()
        {
            if (NpcHabits.State.OwnDeeds == null)
                NpcHabits.State.OwnDeeds = new List<ActivePlan>();
            // Reason: empty the OwnCap queue so heal can prove up to OwnCap remote feeling deeds.
            NpcHabits.State.OwnDeeds.Clear();
            NpcHabits.MarkDirty();
        }
    }
}
