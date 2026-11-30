// NPC Minds - collective action (T5.11): petitions pool coin from willing townsfolk toward a need
// (repair, feast, ransom); contributions tracked; when funded the town purse gains and the goal is noted.
// TownSim.Petitions: "goal|need|raised|day|giverName:amt;..."
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCollective
    {
        const int MaxPetitions = 6, AskGold = 5, SuccessNeed = 40;

        /// <summary>Each day: open a petition when the purse is short or a project needs coin; collect dues.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Petitions == null)
                ts.Petitions = new List<string>();
            MaybeOpen(t, ts, day, rng);
            Collect(t, ts, folk, day, rng);
            NpcSimStore.MarkDirty();
        }

        static void MaybeOpen(TownState t, TownSim ts, int day, System.Random rng)
        {
            if (ts.Petitions.Count >= MaxPetitions || rng == null || rng.Next(5) != 0)
                return;
            string goal = "repair the well";
            int need = SuccessNeed;
            // Reason: fuller polity - when half the council is tainted, folk petition for a new election.
            if (NpcOfficial.DemandElection(ts) && day > ts.ElectedDay + 30)
            {
                goal = "call a new council election";
                need = 35;
            }
            else if (ts.Purse >= 0 && ts.Purse < 80)
            {
                goal = "refill the town purse";
                need = 50;
            }
            else if (ts.Projects != null && ts.Projects.Exists(p => p != null && p.Status == "stalled"))
            {
                goal = "restart a stalled building";
                need = 60;
            }
            if (ts.Petitions.Exists(r => r != null && r.StartsWith(goal + "|")))
                return;
            ts.Petitions.Add(goal + "|" + need + "|0|" + day + "|");
            NpcWorldStore.AddEvent(t, "A petition was opened: " + goal + " (needs " + need + " gold).");
            NpcHandover.Dbg("H219", "petition open", "{\"goal\":" + NpcHandover.Q(goal) + ",\"need\":" + need + "}");
        }

        /// <summary>F-petition-giver: among able folk, prefer Generosity + warm lean to a council face.</summary>
        public static NpcProfile AmongGivers(List<NpcProfile> folk, TownSim ts, string givers)
        {
            if (folk == null)
                return null;
            NpcProfile face = CouncilFace(ts, folk);
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Gold < AskGold + 10)
                    continue;
                if (givers != null && givers.IndexOf(p.Name + ":") >= 0)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: F-petition-giver — first Find ignored Generosity and civic warmth.
                int score = l.Generosity * 2;
                if (face != null && p.Key != face.Key)
                    score += NpcTiesRich.BallotLean(p, face);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static NpcProfile CouncilFace(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || ts.Council == null || folk == null)
                return null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x != null && ts.Council.Contains(x.Key) && SocietySim.CanAct(x))
                    return x;
            }
            return null;
        }

        static void Collect(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            var next = new List<string>();
            foreach (string row in ts.Petitions)
            {
                string goal; int need, raised, opened; string givers;
                if (!Parse(row, out goal, out need, out raised, out opened, out givers))
                    continue;
                if (raised >= need)
                {
                    Finish(t, ts, goal, raised);
                    continue;
                }
                // Reason: F-petition-giver — first Find skipped Generosity/lean; AmongGivers picks willing.
                NpcProfile giver = AmongGivers(folk, ts, givers);
                if (giver != null && rng.NextDouble() < 0.35)
                {
                    int give = Mathf.Min(AskGold + rng.Next(0, 6), giver.Gold / 4);
                    if (give < 1) give = 1;
                    giver.Gold -= give;
                    raised += give;
                    givers = (givers ?? "") + giver.Name + ":" + give + ";";
                    NpcProfileStore.AddMemory(giver, "I gave " + give + " gold toward " + goal + ".");
                    NpcHandover.Dbg("H219", "petition give", "{\"who\":" + NpcHandover.Q(giver.Name) +
                        ",\"goal\":" + NpcHandover.Q(goal) + ",\"amt\":" + give + ",\"raised\":" + raised + "}");
                }
                if (raised >= need)
                    Finish(t, ts, goal, raised);
                else if (day - opened < 20)
                    next.Add(goal + "|" + need + "|" + raised + "|" + opened + "|" + (givers ?? ""));
                else
                    NpcWorldStore.AddEvent(t, "The petition for " + goal + " faded with only " + raised + " gold raised.");
            }
            ts.Petitions = next;
        }

        static void Finish(TownState t, TownSim ts, string goal, int raised)
        {
            // Reason: an election petition spends the pool on the call, not the purse.
            if (goal != null && goal.IndexOf("election", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ts.NextElectionDay = NpcWorldStore.Today();
                NpcWorldStore.Record(t, "The petition for " + goal + " succeeded (" + raised +
                    " gold pooled) - a new council election was called.");
                NpcHandover.Dbg("H255", "election petition", "{\"raised\":" + raised +
                    ",\"next\":" + ts.NextElectionDay + "}");
                NpcSimStore.MarkDirty();
                return;
            }
            ts.Purse += raised;
            NpcWorldStore.Record(t, "The petition for " + goal + " succeeded (" + raised + " gold pooled).");
            // Reason: T5.12 - pooled coin for a well/bridge/stall actually mends or restarts, not only fills the purse.
            NpcMaintain.OnPetition(t, ts, goal, raised);
            NpcHandover.Dbg("H219", "petition done", "{\"goal\":" + NpcHandover.Q(goal) + ",\"raised\":" + raised + "}");
        }

        static bool Parse(string row, out string goal, out int need, out int raised, out int opened, out string givers)
        {
            goal = ""; need = 0; raised = 0; opened = -1; givers = "";
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            if (p.Length < 5)
                return false;
            goal = p[0];
            return int.TryParse(p[1], out need) && int.TryParse(p[2], out raised) && int.TryParse(p[3], out opened) &&
                   ((givers = p[4] ?? "") != null || true);
        }

        /// <summary>Player (or outsider) puts gold toward the first open petition. Returns false if none.</summary>
        public static bool PlayerGive(TownSim ts, TownState t, string who, int gold, out string goal)
        {
            goal = "";
            if (ts == null || ts.Petitions == null || gold <= 0)
                return false;
            for (int i = 0; i < ts.Petitions.Count; i++)
            {
                string g; int need, raised, opened; string givers;
                if (!Parse(ts.Petitions[i], out g, out need, out raised, out opened, out givers))
                    continue;
                raised += gold;
                givers = (givers ?? "") + (who ?? "stranger") + ":" + gold + ";";
                goal = g;
                if (raised >= need)
                {
                    ts.Petitions.RemoveAt(i);
                    Finish(t, ts, g, raised);
                }
                else
                    ts.Petitions[i] = g + "|" + need + "|" + raised + "|" + opened + "|" + givers;
                NpcHandover.Dbg("H241", "petition player", "{\"goal\":" + NpcHandover.Q(g) +
                    ",\"amt\":" + gold + ",\"raised\":" + raised + "}");
                NpcSimStore.MarkDirty();
                return true;
            }
            return false;
        }

        /// <summary>Force open+fund a petition for verification (T5.11); also prove an election petition.</summary>
        public static string TestPetition(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "need town";
            if (ts.Petitions == null)
                ts.Petitions = new List<string>();
            ts.Petitions.Clear();
            ts.Petitions.Add("repair the well|40|0|" + day + "|");
            foreach (NpcProfile p in folk)
                if (p != null && SocietySim.CanAct(p))
                    p.Gold = Mathf.Max(p.Gold, 40);
            var rng = new System.Random(3);
            for (int i = 0; i < 12; i++)
                Collect(t, ts, folk, day, rng);
            int next0 = ts.NextElectionDay;
            ts.Petitions.Clear();
            ts.Petitions.Add("call a new council election|35|35|" + day + "|test:35;");
            Finish(t, ts, "call a new council election", 35);
            bool electCalled = ts.NextElectionDay == NpcWorldStore.Today();
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H255", "petition elect test", "{\"electCalled\":" + NpcHandover.B(electCalled) +
                ",\"nextWas\":" + next0 + ",\"next\":" + ts.NextElectionDay + "}");
            return "petitions=" + ts.Petitions.Count + " purse=" + ts.Purse +
                   " electCalled=" + electCalled + " ok=" + electCalled;
        }
    }
}
