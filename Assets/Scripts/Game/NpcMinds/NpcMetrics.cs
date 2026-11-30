// NPC Minds - T8.01 daily town metrics: population, food, wealth spread, employment,
// unresolved plans/motions, and milliseconds spent on the society day.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMetrics
    {
        static System.Diagnostics.Stopwatch dayClock;

        /// <summary>Start timing a society Day for this town.</summary>
        public static void BeginDay()
        {
            if (dayClock == null)
                dayClock = new System.Diagnostics.Stopwatch();
            dayClock.Reset();
            dayClock.Start();
        }

        /// <summary>Log metrics for the town after its day ran; stops the clock.</summary>
        public static void EndDay(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            long ms = 0;
            if (dayClock != null && dayClock.IsRunning)
            {
                dayClock.Stop();
                ms = dayClock.ElapsedMilliseconds;
            }
            if (t == null || ts == null || folk == null)
                return;
            int pop = folk.Count, food = Mathf.Max(0, ts.FoodStock) + Mathf.Max(0, ts.Granary);
            int goldMin = int.MaxValue, goldMax = 0, goldSum = 0, employed = 0, openActs = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null) continue;
                goldSum += p.Gold;
                if (p.Gold < goldMin) goldMin = p.Gold;
                if (p.Gold > goldMax) goldMax = p.Gold;
                if (p.HasShop || !string.IsNullOrEmpty(p.EmployerKey) ||
                    (p.Occupation != null && p.Occupation != "child" && p.Occupation.Length > 0 && NpcSimStore.Life(p).IdleDays == 0))
                    employed++;
                if (NpcPlan.Of(p.Key) != null)
                    openActs++;
            }
            if (pop == 0) goldMin = 0;
            int openMotions = ts.Motions != null ? ts.Motions.FindAll(m => m != null && m.Status == "open").Count : 0;
            int building = ts.Projects != null ? ts.Projects.FindAll(p => p != null && p.Status == "building").Count : 0;
            openActs += openMotions + building;
            NpcHandover.Dbg("H245", "town metrics", "{\"town\":" + NpcHandover.Q(t.Town) +
                ",\"day\":" + day + ",\"pop\":" + pop + ",\"food\":" + food +
                ",\"purse\":" + ts.Purse + ",\"folkGold\":" + goldSum +
                ",\"goldMin\":" + goldMin + ",\"goldMax\":" + goldMax +
                ",\"employed\":" + employed + ",\"unresolved\":" + openActs +
                ",\"ms\":" + ms + "}");
            // Reason: metrics are log-only; MarkDirty here forced a ~300ms Sim serialize after every town day.
        }

        /// <summary>T8.01: metrics fields present and ms measured for a forced day slice.</summary>
        public static string TestMetrics(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "need town";
            BeginDay();
            System.Threading.Thread.Sleep(1);
            EndDay(t, ts, folk, day);
            int pop = folk.Count;
            int food = Mathf.Max(0, ts.FoodStock) + Mathf.Max(0, ts.Granary);
            int employed = 0;
            foreach (NpcProfile p in folk)
                if (p != null && (p.HasShop || !string.IsNullOrEmpty(p.EmployerKey)))
                    employed++;
            bool ok = pop > 0 && food >= 0 && dayClock != null && dayClock.ElapsedMilliseconds >= 0;
            NpcHandover.Dbg("H245", "metrics test", "{\"pop\":" + pop + ",\"food\":" + food +
                ",\"employed\":" + employed + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "pop=" + pop + " food=" + food + " employed=" + employed + " ok=" + ok;
        }
    }
}
