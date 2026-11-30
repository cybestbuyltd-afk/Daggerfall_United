// NPC Minds - T3.09: lessons from real experience change later choices (not only prompt text).
// Street-blood lessons push watchhouse need and votes; robbed/prepare lessons make traders hire guards;
// "close to home after dark" keeps folk from night road trips.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLessonChoice
    {
        const int WatchPerPerson = 28, WatchCap = 70;

        /// <summary>True when life taught them the streets need a stronger watch.</summary>
        public static bool WantsWatch(LifeState l)
        {
            return Has(l, "needs more of the watch") || Has(l, "willing to stand with it");
        }

        /// <summary>True when experience taught them to pay for protection on the road.</summary>
        public static bool WantsGuard(LifeState l)
        {
            return Has(l, "robbed") || Has(l, "prepare better") || Has(l, "better prepared") ||
                   Has(l, "nearly killed me") || Has(l, "cost me");
        }

        /// <summary>True when street violence taught them to stay in after dark.</summary>
        public static bool StaysHome(LifeState l)
        {
            return Has(l, "keep close to home after dark");
        }

        /// <summary>How much folk lessons raise the watchhouse need score (capped).</summary>
        public static int WatchBoost(List<NpcProfile> folk)
        {
            if (folk == null)
                return 0;
            int n = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                if (WantsWatch(NpcSimStore.Life(p)))
                    n++;
            }
            return Mathf.Min(WatchCap, n * WatchPerPerson);
        }

        /// <summary>H261: planted lessons raise watch score and open the guard-hire gate.</summary>
        public static string TestLessons(List<NpcProfile> folk)
        {
            if (folk == null || folk.Count < 2)
                return "need folk";
            // Reason: WatchBoost only counts CanAct folk - pick living townsfolk for the plant.
            NpcProfile a = folk.Find(p => p != null && SocietySim.CanAct(p)) ?? folk[0];
            NpcProfile b = folk.Find(p => p != null && p != a && SocietySim.CanAct(p)) ?? folk[1];
            LifeState la = NpcSimStore.Life(a), lb = NpcSimStore.Life(b);
            // Reason: wipe prior test tags so re-runs stay deterministic.
            Strip(la, "needs more of the watch");
            Strip(la, "willing to stand with it");
            Strip(la, "keep close to home after dark");
            Strip(lb, "nearly killed me");
            Strip(lb, "better prepared");
            // Reason: town may already be at WatchCap from real street lessons - measure one person only.
            var justA = new List<NpcProfile>();
            justA.Add(a);
            int before = WatchBoost(justA);
            bool had = WantsWatch(la);
            NpcSimStore.Lesson(la, "Blood was spilled in our streets - the town needs more of the watch, and people willing to stand with it.");
            int after = WatchBoost(justA);
            bool watchUp = !had && after > before && after >= WatchPerPerson && WantsWatch(la);
            NpcSimStore.Lesson(lb, "Ashford nearly killed me - go better prepared");
            bool guardGate = WantsGuard(lb);
            // Reason: plant stays-home on a real LifeState so Trips/Expedition gates see it (not only a tmp object).
            NpcSimStore.Lesson(la, "Our streets can turn deadly without warning - I keep close to home after dark.");
            bool home = StaysHome(la) && StaysHomeCheck();
            // Reason: council funds the watch from lessons even with no crime count.
            bool fundLean = after >= WatchPerPerson && WouldFundGuards(justA, 0, 2, 0);
            bool ok = watchUp && guardGate && home && fundLean;
            string line = "watchUp=" + watchUp + " guardGate=" + guardGate + " home=" + home +
                          " fundLean=" + fundLean + " ok=" + ok;
            // Reason: same evidence file pattern as care_test / seat_test for chord verification.
            try
            {
                string dir = NpcMindsConfig.Directory;
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "lesson_test.txt"), "lesson " + line);
            }
            catch { }
            NpcHandover.Dbg("H261", "lesson choice", "{\"watchUp\":" + NpcHandover.B(watchUp) +
                ",\"before\":" + before + ",\"after\":" + after +
                ",\"guardGate\":" + NpcHandover.B(guardGate) +
                ",\"home\":" + NpcHandover.B(home) +
                ",\"fundLean\":" + NpcHandover.B(fundLean) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            NpcSimStore.MarkDirty();
            return line;
        }

        /// <summary>Same gate as NpcCouncil: crimes or lesson boost, and no GuardFund yet.</summary>
        public static bool WouldFundGuards(List<NpcProfile> folk, int crimes, int crimeNeed, int guardFund)
        {
            return (crimes >= crimeNeed || WatchBoost(folk) >= WatchPerPerson) && guardFund == 0;
        }

        static bool StaysHomeCheck()
        {
            var tmp = new LifeState();
            tmp.Lessons = new List<string>();
            tmp.Lessons.Add("0|Our streets can turn deadly without warning - I keep close to home after dark.");
            return StaysHome(tmp);
        }

        /// <summary>True when any lesson row contains these words.</summary>
        public static bool HasWords(LifeState l, string words)
        {
            if (l == null || l.Lessons == null || string.IsNullOrEmpty(words))
                return false;
            foreach (string row in l.Lessons)
            {
                if (row != null && row.IndexOf(words, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        static bool Has(LifeState l, string words) { return HasWords(l, words); }

        static void Strip(LifeState l, string words)
        {
            if (l == null || l.Lessons == null)
                return;
            l.Lessons.RemoveAll(x => x != null && x.IndexOf(words, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
