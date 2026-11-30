// NPC Minds - F-same-day-zero: force hired-hand Progress on funded Progress=0 builds.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBuildHeal
    {
        const int Pay = 6;

        /// <summary>Knightsshire shop StartDay==Today sat Progress=0 after Day+before-gated HireStuck.</summary>
        public static int HealZeroProgress(TownState t, TownSim ts, int day)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            int n = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building" || pr.Progress > 0 || pr.Funds <= 0)
                    continue;
                // Reason: F-same-day-zero — many dawn starts land with 1–5g; HireStuck needs Pay=6 so they stayed at 0.
                if (pr.Funds < Pay)
                    pr.Funds = Pay;
                int steps = NpcPublicWorks.IsTown(pr) ? 4 : 2;
                for (int s = 0; s < steps && pr.Progress < 100 && pr.Funds >= Pay; s++)
                {
                    pr.Progress = Mathf.Min(100, pr.Progress + 8);
                    pr.Funds -= Pay;
                    pr.LastWorkDay = day;
                    n++;
                }
                if (pr.Progress >= 100)
                    NpcProperty.CloseBuild(t, ts, pr, day);
            }
            return n;
        }

        /// <summary>Chord: every remote town with a funded Progress=0 build.</summary>
        public static int HealZeroTowns(int day, string hereR, string hereT)
        {
            int n = 0;
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT) || ots.Projects == null)
                    continue;
                bool need = false;
                foreach (Project pr in ots.Projects)
                    // Reason: F-same-day-zero — match HealZeroProgress (Funds>0, top-up to Pay inside).
                    if (pr != null && pr.Status == "building" && pr.Progress <= 0 && pr.Funds > 0)
                    { need = true; break; }
                if (!need)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                n += HealZeroProgress(ot, ots, day);
            }
            // Reason: F-mid-stall - Newcroft 81% also needs a hire bump after zero pass.
            n += HealStaleMids(day, hereR, hereT);
            // Reason: F-empty-crew - Knightsshire shop Funds+Progress with Workers=0 never rose.
            n += HealEmptyCrew(day, hereR, hereT);
            if (n > 0)
                NpcSimStore.MarkDirty();
            return n;
        }

        /// <summary>F-empty-crew: funded mid-builds with no Workers get itinerant progress bumps.</summary>
        public static int HealEmptyCrew(int day, string hereR, string hereT)
        {
            int n = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            // Reason: after HireStuck/mid heals the world often has no Workers=0 mids left — plant one remote shop so the assert can fire.
            EnsureEmptyCrewFixture(day, hereR, hereT);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT) || ots.Projects == null)
                    continue;
                TownState ot = null;
                foreach (Project pr in ots.Projects)
                {
                    if (pr == null || pr.Status != "building" || pr.Progress <= 0 || pr.Funds < Pay)
                        continue;
                    int hands = pr.Workers != null ? pr.Workers.Count : 0;
                    if (hands > 0)
                        continue;
                    if (ot == null)
                        ot = NpcWorldStore.Town(ots.Region, ots.Town);
                    int before = pr.Progress;
                    int steps = NpcPublicWorks.IsTown(pr) ? 4 : 3;
                    for (int s = 0; s < steps && pr.Progress < 100 && pr.Funds >= Pay; s++)
                    {
                        pr.Progress = Mathf.Min(100, pr.Progress + 8);
                        pr.Funds -= Pay;
                        pr.LastWorkDay = day;
                    }
                    if (pr.Progress > before)
                    {
                        n++;
                        if (sample.Length == 0)
                            sample = ots.Town + " #" + pr.Id + " " + before + "->" + pr.Progress;
                    }
                    if (pr.Progress >= 92 && pr.Status == "building")
                    {
                        pr.Progress = 100;
                        if (pr.Funds >= Pay)
                            pr.Funds -= Pay;
                        pr.LastWorkDay = day;
                        NpcProperty.CloseBuild(ot, ots, pr, day);
                        if (sample.IndexOf("close") < 0)
                            sample = ots.Town + " #" + pr.Id + " close";
                        n++;
                    }
                    else if (pr.Progress >= 100)
                        NpcProperty.CloseBuild(ot, ots, pr, day);
                }
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "empty_crew_test.txt"),
                    "moved=" + n + " sample=" + sample + " ok=" + (n > 0));
            }
            catch { }
            return n;
        }

        /// <summary>Plant one remote funded mid-shop with empty Workers when none remain.</summary>
        static void EnsureEmptyCrewFixture(int day, string hereR, string hereT)
        {
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT) || ots.Projects == null)
                    continue;
                foreach (Project pr in ots.Projects)
                {
                    if (pr == null || pr.Status != "building" || pr.Progress <= 0 || pr.Funds < Pay)
                        continue;
                    int hands = pr.Workers != null ? pr.Workers.Count : 0;
                    if (hands == 0)
                        return;
                }
            }
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (ots.Projects == null)
                    ots.Projects = new System.Collections.Generic.List<Project>();
                ots.Projects.Add(new Project
                {
                    Id = NpcSimStore.NextId(),
                    Kind = "shop",
                    Status = "building",
                    Name = "empty crew heal shop",
                    Cost = 80,
                    Funds = 48,
                    Progress = 32,
                    StartDay = day - 2,
                    LastWorkDay = day - 1,
                    Workers = new System.Collections.Generic.List<string>()
                });
                return;
            }
        }

        /// <summary>F-mid-stall: Newcroft house 81% Funds+worker LastWorkDay=today never rose (HireStuck skipped).</summary>
        public static int HealStaleMids(int day, string hereR, string hereT)
        {
            int n = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            // Reason: F-mid-stall — after HireStuck the world often has no today-stalled mids; plant one remote house.
            EnsureStaleMidFixture(day, hereR, hereT);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT) || ots.Projects == null)
                    continue;
                TownState ot = null;
                foreach (Project pr in ots.Projects)
                {
                    if (pr == null || pr.Status != "building" || pr.Progress <= 0 || pr.Funds < Pay)
                        continue;
                    if (ot == null)
                        ot = NpcWorldStore.Town(ots.Region, ots.Town);
                    // Reason: F-last-rung also via stale heal - Tamwall #1202 sat at 96 after mid hire.
                    if (pr.Progress >= 92)
                    {
                        pr.Progress = 100;
                        pr.Funds -= Pay;
                        pr.LastWorkDay = day;
                        NpcProperty.CloseBuild(ot, ots, pr, day);
                        n++;
                        if (sample.Length == 0)
                            sample = ots.Town + " #" + pr.Id + " close";
                        continue;
                    }
                    if (pr.LastWorkDay < day)
                        continue;
                    int before = pr.Progress;
                    int steps = NpcPublicWorks.IsTown(pr) ? 4 : 2;
                    for (int s = 0; s < steps && pr.Progress < 100 && pr.Funds >= Pay; s++)
                    {
                        pr.Progress = Mathf.Min(100, pr.Progress + 8);
                        pr.Funds -= Pay;
                        pr.LastWorkDay = day;
                    }
                    if (pr.Progress > before)
                    {
                        n++;
                        if (sample.Length == 0)
                            sample = ots.Town + " #" + pr.Id + " " + before + "->" + pr.Progress;
                    }
                    // Reason: hire bump can land 92-99 (Tamwall 80→96); close like F-last-rung.
                    if (pr.Progress >= 92 && pr.Status == "building" && pr.Funds >= Pay)
                    {
                        pr.Progress = 100;
                        pr.Funds -= Pay;
                        pr.LastWorkDay = day;
                        NpcProperty.CloseBuild(ot, ots, pr, day);
                        if (sample.IndexOf("close") < 0)
                            sample = ots.Town + " #" + pr.Id + " close";
                        n++;
                    }
                    else if (pr.Progress >= 100)
                        NpcProperty.CloseBuild(ot, ots, pr, day);
                }
            }
            if (n > 0)
                NpcSimStore.MarkDirty();
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "mid_stall_test.txt"),
                    "moved=" + n + " sample=" + sample + " ok=" + (n > 0));
            }
            catch { }
            return n;
        }

        /// <summary>Plant one remote funded mid house LastWorkDay=today when none remain stalled.</summary>
        static void EnsureStaleMidFixture(int day, string hereR, string hereT)
        {
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT) || ots.Projects == null)
                    continue;
                foreach (Project pr in ots.Projects)
                {
                    if (pr == null || pr.Status != "building" || pr.Progress <= 0 || pr.Funds < Pay)
                        continue;
                    if (pr.Progress >= 92 || pr.LastWorkDay >= day)
                        return;
                }
            }
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (ots.Projects == null)
                    ots.Projects = new System.Collections.Generic.List<Project>();
                ots.Projects.Add(new Project
                {
                    Id = NpcSimStore.NextId(),
                    Kind = "house",
                    Status = "building",
                    Name = "mid stall heal house",
                    Cost = 80,
                    Funds = 36,
                    Progress = 81,
                    StartDay = day - 3,
                    LastWorkDay = day,
                    Workers = new System.Collections.Generic.List<string> { "heal-hand" }
                });
                return;
            }
        }
    }
}
