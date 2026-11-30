// NPC Minds - OT-H2: playable investigation on NpcExplore leads.
// Sequence: report → ask → travel → evidence → discover → decide → return.
// Clues are registered before they can be "found"; invented places are rejected.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcInvestigate
    {
        public const string Report = "report", Ask = "ask", Travel = "travel", Evidence = "evidence",
            Discover = "discover", Decide = "decide", Return = "return";
        // Step row: exploreId|phase|day|holderKey|clue|found(0/1)
        const char Sep = '|';

        static readonly string[] Order = { Report, Ask, Travel, Evidence, Discover, Decide, Return };

        /// <summary>Start investigation at report; does not reveal later answers.</summary>
        public static bool Begin(TownSim ts, int exploreId)
        {
            if (ts == null || exploreId <= 0 || PhaseOf(ts, exploreId) != "")
                return false;
            if (!LeadOpen(ts, exploreId))
                return false;
            Ensure(ts);
            ts.ExploreSteps.Add(exploreId + "" + Sep + Report + Sep + NpcWorldStore.Today() + Sep + "" + Sep + "" + Sep + "1");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Register a clue on a real person before it can be found. Text stays hidden until FindClue.</summary>
        public static bool RegisterClue(TownSim ts, int exploreId, NpcProfile holder, string clue)
        {
            if (ts == null || holder == null || string.IsNullOrEmpty(clue) || !LeadOpen(ts, exploreId))
                return false;
            string phase = PhaseOf(ts, exploreId);
            if (phase != Ask && phase != Travel && phase != Evidence && phase != Report)
                return false;
            Ensure(ts);
            string hold = Safe(holder.Key);
            for (int i = 0; i < ts.ExploreSteps.Count; i++)
            {
                string[] f = Split(ts.ExploreSteps[i]);
                if (f == null || f[0] != "" + exploreId)
                    continue;
                if (f[3] == hold && f[1] == Evidence)
                    return false;
            }
            ts.ExploreSteps.Add(exploreId + "" + Sep + Evidence + Sep + NpcWorldStore.Today() + Sep +
                                hold + Sep + Safe(Clip(clue, 90)) + Sep + "0");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Mark a registered clue found (asking the holder). Returns the clue text.</summary>
        public static string FindClue(TownSim ts, int exploreId, NpcProfile holder)
        {
            if (ts == null || holder == null || ts.ExploreSteps == null)
                return "";
            string hold = Safe(holder.Key);
            for (int i = 0; i < ts.ExploreSteps.Count; i++)
            {
                string[] f = Split(ts.ExploreSteps[i]);
                if (f == null || f[0] != "" + exploreId || f[1] != Evidence || f[3] != hold)
                    continue;
                if (f[5] == "1")
                    return f[4];
                f[5] = "1";
                ts.ExploreSteps[i] = string.Join("" + Sep, f);
                NpcSimStore.MarkDirty();
                return f[4];
            }
            return "";
        }

        /// <summary>Advance one phase when prerequisites hold. Travel requires a real registry place on the lead.</summary>
        public static bool Advance(TownSim ts, int exploreId, string next)
        {
            if (ts == null || string.IsNullOrEmpty(next) || !LeadOpen(ts, exploreId))
                return false;
            string cur = PhaseOf(ts, exploreId);
            int ci = IndexOf(cur), ni = IndexOf(next);
            if (ci < 0 || ni != ci + 1)
                return false;
            if (next == Travel && !LeadHasPlace(ts, exploreId))
                return false;
            if (next == Discover && FoundClueCount(ts, exploreId) < 1)
                return false;
            Ensure(ts);
            ts.ExploreSteps.Add(exploreId + "" + Sep + next + Sep + NpcWorldStore.Today() + Sep + "" + Sep + "" + Sep + "1");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Record the player's decision after discovery; does not finish the lead yet.</summary>
        public static bool DecideChoice(TownSim ts, int exploreId, string choice)
        {
            if (ts == null || string.IsNullOrEmpty(choice) || PhaseOf(ts, exploreId) != Discover)
                return false;
            if (!Advance(ts, exploreId, Decide))
                return false;
            // Reason: store the choice on the decide step text field.
            for (int i = ts.ExploreSteps.Count - 1; i >= 0; i--)
            {
                string[] f = Split(ts.ExploreSteps[i]);
                if (f == null || f[0] != "" + exploreId || f[1] != Decide)
                    continue;
                f[4] = Safe(Clip(choice, 80));
                ts.ExploreSteps[i] = string.Join("" + Sep, f);
                break;
            }
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Return to teller: advance to return and Complete the explore lead with consequences.</summary>
        public static bool Finish(TownState t, TownSim ts, int exploreId, bool success)
        {
            if (ts == null || PhaseOf(ts, exploreId) != Decide)
                return false;
            if (!Advance(ts, exploreId, Return))
                return false;
            return NpcExplore.Complete(t, ts, exploreId, success);
        }

        public static string PhaseOf(TownSim ts, int exploreId)
        {
            if (ts == null || ts.ExploreSteps == null)
                return "";
            string best = "";
            int bestI = -1;
            for (int i = 0; i < ts.ExploreSteps.Count; i++)
            {
                string[] f = Split(ts.ExploreSteps[i]);
                if (f == null || f[0] != "" + exploreId)
                    continue;
                int ix = IndexOf(f[1]);
                if (ix > bestI)
                {
                    bestI = ix;
                    best = f[1];
                }
            }
            return best;
        }

        public static int FoundClueCount(TownSim ts, int exploreId)
        {
            if (ts == null || ts.ExploreSteps == null)
                return 0;
            int n = 0;
            for (int i = 0; i < ts.ExploreSteps.Count; i++)
            {
                string[] f = Split(ts.ExploreSteps[i]);
                if (f != null && f[0] == "" + exploreId && f[1] == Evidence && f[5] == "1")
                    n++;
            }
            return n;
        }

        static bool LeadOpen(TownSim ts, int exploreId)
        {
            if (ts == null || ts.Explores == null)
                return false;
            string head = exploreId + "" + Sep;
            for (int i = 0; i < ts.Explores.Count; i++)
            {
                string row = ts.Explores[i];
                if (row == null || !row.StartsWith(head))
                    continue;
                string[] f = row.Split(Sep);
                return f.Length >= 11 && f[10] == NpcExplore.Open;
            }
            return false;
        }

        static bool LeadHasPlace(TownSim ts, int exploreId)
        {
            if (ts == null || ts.Explores == null)
                return false;
            string head = exploreId + "" + Sep;
            for (int i = 0; i < ts.Explores.Count; i++)
            {
                string row = ts.Explores[i];
                if (row == null || !row.StartsWith(head))
                    continue;
                string[] f = row.Split(Sep);
                if (f.Length < 6)
                    return false;
                int pid;
                return int.TryParse(f[4], out pid) && pid > 0 && !string.IsNullOrEmpty(f[5]) &&
                       NpcCityRegistry.FindByName(ts, f[5]) != null;
            }
            return false;
        }

        static void Ensure(TownSim ts)
        {
            if (ts.ExploreSteps == null)
                ts.ExploreSteps = new List<string>();
        }

        static int IndexOf(string phase)
        {
            for (int i = 0; i < Order.Length; i++)
                if (Order[i] == phase)
                    return i;
            return -1;
        }

        static string[] Split(string row)
        {
            if (string.IsNullOrEmpty(row))
                return null;
            string[] f = row.Split(Sep);
            return f.Length >= 6 ? f : null;
        }

        static string Safe(string s)
        {
            return (s ?? "").Replace("" + Sep, "/");
        }

        static string Clip(string s, int n)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            s = Safe(s.Trim());
            return s.Length <= n ? s : s.Substring(0, n);
        }

        /// <summary>OT-H2 chord: ordered phases, clues registered before found, no spoil at begin, return completes.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null || folk.Count < 2)
                return "invest ok=False need folk";
            if (ts.ExploreSteps == null)
                ts.ExploreSteps = new List<string>();
            ts.ExploreSteps.Clear();
            if (ts.Explores == null)
                ts.Explores = new List<string>();
            ts.Explores.Clear();
            ts.NextExploreId = 1;

            int id = NpcExplore.OfferFromTown(t, ts, folk);
            if (id <= 0)
                return "invest ok=False no lead";

            bool began = Begin(ts, id) && PhaseOf(ts, id) == Report;
            // Reason: begin must not dump discovery/decision text into steps.
            bool noSpoil = !ts.ExploreSteps.Exists(r => r != null && r.IndexOf(Discover) >= 0);

            bool ask = Advance(ts, id, Ask);
            bool travel = Advance(ts, id, Travel);

            NpcProfile a = folk.Find(x => x != null && SocietySim.CanAct(x));
            NpcProfile b = folk.Find(x => x != null && SocietySim.CanAct(x) && a != null && x.Key != a.Key);
            bool reg = RegisterClue(ts, id, b, "I saw lights near the place after dark.");
            string early = FindClue(ts, id, a);
            bool notYet = early == "";
            string got = FindClue(ts, id, b);
            bool found = got.IndexOf("lights") >= 0 && FoundClueCount(ts, id) == 1;

            bool skip = !Advance(ts, id, Decide);
            bool disc = Advance(ts, id, Discover);
            bool choice = DecideChoice(ts, id, "leave it alone");
            bool fin = Finish(t, ts, id, true);
            bool phaseOk = PhaseOf(ts, id) == Return;

            bool ok = began && noSpoil && ask && travel && reg && notYet && found && skip && disc && choice && fin && phaseOk;
            string result = "invest began=" + began + " noSpoil=" + noSpoil + " ask=" + ask + " travel=" + travel +
                            " clue=" + found + " order=" + skip + " fin=" + fin + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "invest_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
