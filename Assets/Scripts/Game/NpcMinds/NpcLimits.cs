// NPC Minds - T8.07 configurable caps: agents, ledger events, active plans, catch-up, towns, history, builds.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLimits
    {
        const int DefAgents = 80, DefLedger = 3000, DefPlans = 8, DefCatchUp = 7, DefTowns = 12,
                  DefHistory = 120, DefBuilds = 40, DefQuests = 12;

        public static int Agents
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxAgents, 10, 500, DefAgents); }
        }

        public static int LedgerEvents
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxLedgerEvents, 200, 20000, DefLedger); }
        }

        public static int ActivePlans
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxActivePlans, 1, 40, DefPlans); }
        }

        public static int CatchUpDays
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxCatchUpDays, 1, 30, DefCatchUp); }
        }

        public static int OffscreenTowns
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxOffscreenTowns, 1, 60, DefTowns); }
        }

        public static int History
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxHistory, 20, 1000, DefHistory); }
        }

        public static int Builds
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxBuildingProjects, 5, 200, DefBuilds); }
        }

        public static int Quests
        {
            get { return Clamp(NpcMindsConfig.Settings.MaxOpenQuests, 1, 50, DefQuests); }
        }

        static int Clamp(int v, int lo, int hi, int def)
        {
            if (v <= 0)
                return def;
            return Mathf.Clamp(v, lo, hi);
        }

        /// <summary>Keep only the first Agents residents for a heavy day loop (sorted list preferred).</summary>
        public static List<NpcProfile> CapFolk(List<NpcProfile> folk)
        {
            if (folk == null || folk.Count <= Agents)
                return folk;
            return folk.GetRange(0, Agents);
        }

        /// <summary>True when another active plan may start.</summary>
        public static bool CanStartPlan()
        {
            return NpcPlan.All == null || NpcPlan.All.Count < ActivePlans;
        }

        /// <summary>True when the town may begin another private or public build.</summary>
        public static bool CanBuild(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return true;
            int open = 0;
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (pr != null && (pr.Status == "building" || pr.Status == "permit" || pr.Status == "stalled"))
                    open++;
            }
            return open < Builds;
        }

        /// <summary>Trim town history to the configured cap.</summary>
        public static void TrimHistory(TownSim ts)
        {
            if (ts == null || ts.History == null)
                return;
            int max = History;
            while (ts.History.Count > max)
                ts.History.RemoveAt(0);
        }

        /// <summary>T8.07: caps read, CanStartPlan/CanBuild, trim history.</summary>
        public static string TestLimits(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null)
                return "need town";
            bool agentsOk = Agents >= 10 && Agents <= 500;
            bool ledgerOk = LedgerEvents >= 200;
            bool plansOk = ActivePlans >= 1;
            bool catchOk = CatchUpDays >= 1 && CatchUpDays <= 30;
            bool townsOk = OffscreenTowns >= 1;
            bool histOk = History >= 20;
            bool buildsOk = Builds >= 5;
            bool questsOk = Quests >= 1;

            // Force history over cap then trim.
            if (ts.History == null)
                ts.History = new List<string>();
            int want = History + 5;
            while (ts.History.Count < want)
                ts.History.Add(day + "|test|trim|" + ts.History.Count);
            TrimHistory(ts);
            bool trimmed = ts.History.Count <= History;

            bool canPlan = CanStartPlan();
            bool canBuild = CanBuild(ts);
            bool ok = agentsOk && ledgerOk && plansOk && catchOk && townsOk && histOk && buildsOk &&
                      questsOk && trimmed && canPlan && canBuild;
            NpcHandover.Dbg("H251", "limits", "{\"agents\":" + Agents + ",\"ledger\":" + LedgerEvents +
                ",\"plans\":" + ActivePlans + ",\"catchUp\":" + CatchUpDays + ",\"towns\":" + OffscreenTowns +
                ",\"history\":" + History + ",\"builds\":" + Builds + ",\"quests\":" + Quests +
                ",\"trimmed\":" + NpcHandover.B(trimmed) + ",\"canPlan\":" + NpcHandover.B(canPlan) +
                ",\"canBuild\":" + NpcHandover.B(canBuild) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            NpcSimStore.MarkDirty();
            return "agents=" + Agents + " ledger=" + LedgerEvents + " plans=" + ActivePlans +
                   " catch=" + CatchUpDays + " towns=" + OffscreenTowns + " hist=" + History +
                   " builds=" + Builds + " trimmed=" + trimmed + " ok=" + ok;
        }
    }
}
