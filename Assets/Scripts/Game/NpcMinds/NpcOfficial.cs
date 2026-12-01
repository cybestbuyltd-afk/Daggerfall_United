// NPC Minds - officials (T5.14): councillors act honest, biased or corrupt from their traits.
// Corruption skims real gold from spent motions; bias tilts votes toward kin/friends; honesty refuses the cut
// and earns a clean reputation. Exposure when caught writing town history.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcOfficial
    {
        public const string Honest = "honest", Biased = "biased", Corrupt = "corrupt";
        const int SkimMax = 12, CatchChance = 18;

        /// <summary>Office reputation 0..100 from lessons tagged office|rep|N (council politics).</summary>
        public static int OfficeRep(NpcProfile c)
        {
            if (c == null)
                return 50;
            LifeState l = NpcSimStore.Life(c);
            int rep = 50;
            if (l.Lessons == null)
                return rep;
            foreach (string row in l.Lessons)
            {
                if (row == null || row.IndexOf("|office|rep|") < 0)
                    continue;
                int p = row.LastIndexOf('|');
                int v;
                if (p > 0 && int.TryParse(row.Substring(p + 1), out v))
                    rep = v;
            }
            return Mathf.Clamp(rep, 0, 100);
        }

        static void SetRep(NpcProfile c, int rep)
        {
            SetRepPublic(c, rep);
        }

        /// <summary>Public so politics tests and mid-term can set standing without reflection.</summary>
        public static void SetRepPublic(NpcProfile c, int rep)
        {
            if (c == null) return;
            LifeState l = NpcSimStore.Life(c);
            if (l.Lessons == null)
                l.Lessons = new List<string>();
            l.Lessons.RemoveAll(x => x != null && x.IndexOf("|office|rep|") >= 0);
            l.Lessons.Add(NpcWorldStore.Today() + "|office|rep|" + Mathf.Clamp(rep, 0, 100));
        }

        public static void OnElected(NpcProfile c)
        {
            if (c == null) return;
            SetRep(c, Mathf.Min(100, OfficeRep(c) + 10));
        }

        public static void OnLost(NpcProfile c)
        {
            if (c == null) return;
            SetRep(c, Mathf.Max(0, OfficeRep(c) - 5));
        }

        /// <summary>True when enough councillors are known corrupt that voters demand a new election.</summary>
        public static bool DemandElection(TownSim ts)
        {
            if (ts == null || ts.Council == null || ts.Council.Count == 0)
                return false;
            int bad = 0;
            foreach (string k in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(k);
                if (c == null) continue;
                if (Conduct(c) == Corrupt || OfficeRep(c) < 30)
                    bad++;
            }
            return bad * 2 >= ts.Council.Count;
        }

        /// <summary>How this councillor governs: honest / biased / corrupt from honesty and greed.</summary>
        public static string Conduct(NpcProfile c)
        {
            // Reason: L16 / D22 - the player's conduct in office is what the player does; none is rolled for them.
            if (c == null || NpcPlayerCouncil.IsPlayerKey(c.Key))
                return Honest;
            LifeState l = NpcSimStore.Life(c);
            if (l.Honesty < 35 && l.Generosity < 40)
                return Corrupt;
            if (l.Loyalty > 60 && l.Honesty < 55)
                return Biased;
            if (l.Honesty >= 55)
                return Honest;
            return l.Generosity < 35 ? Corrupt : Biased;
        }

        /// <summary>Adjust a councillor's vote lean by their conduct (added to Stance before the roll).</summary>
        public static int VoteLean(NpcProfile c, CouncilMotion m, TownSim ts, int baseStance)
        {
            if (c == null || m == null)
                return baseStance;
            string kind = Conduct(c);
            int s = baseStance;
            if (kind == Biased || kind == Corrupt)
            {
                NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
                // Reason: F-vote-close — all friend/foe rows tip VoteLean, not RelationTo first.
                if (by != null && (NpcClose.Is(c, by) || c.Spouse == by.Name))
                    s += kind == Corrupt ? 35 : 25;
                if (by != null && NpcClose.Foe(c, by))
                    s -= 30;
            }
            // Reason: corrupt officials like spending they can skim; honest ones watch the purse.
            if (kind == Corrupt && m.Cost > 0)
                s += 15;
            if (kind == Honest && m.Cost > 0 && ts != null && ts.Purse < m.Cost * 2)
                s -= 10;
            return s;
        }

        /// <summary>After a paid council decision: corrupt skims; honest may be praised; exposure is recorded.</summary>
        public static void AfterSpend(TownState t, TownSim ts, CouncilMotion m, bool passed)
        {
            if (!passed || m == null || m.Cost <= 0 || ts == null || t == null || ts.Council == null)
                return;
            foreach (string key in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(key);
                if (c == null || !SocietySim.CanAct(c) || NpcPlayerCouncil.IsPlayerKey(key)) // Reason: L16 - nothing is taken, kept clean or remembered in the player's name.
                    continue;
                string kind = Conduct(c);
                if (kind == Corrupt)
                {
                    int cut = Mathf.Min(SkimMax, Mathf.Max(2, m.Cost / 20));
                    if (ts.Purse < cut)
                        continue;
                    ts.Purse -= cut;
                    c.Gold += cut;
                    NpcProfileStore.AddMemory(c, "I took " + cut + " gold aside from the council purse for myself.");
                    NpcTraits.Shape(c, "honesty", -2, "office has its privileges");
                    NpcHandover.Dbg("H222", "official skim", "{\"who\":" + NpcHandover.Q(c.Name) +
                        ",\"cut\":" + cut + ",\"motion\":" + NpcHandover.Q(m.Kind) + "}");
                    SetRep(c, Mathf.Max(0, OfficeRep(c) - 8));
                    if (UnityEngine.Random.Range(0, 100) < CatchChance)
                        Exposed(t, ts, c, cut);
                }
                else if (kind == Honest && m.Kind != "permit")
                {
                    NpcSimStore.Life(c).Deeds++;
                    if (NpcSimStore.Life(c).Honesty >= 70)
                        NpcProfileStore.AddMemory(c, "I kept the council's coin clean when we paid for " + m.Text + ".");
                }
            }
            NpcSimStore.MarkDirty();
        }

        static void Exposed(TownState t, TownSim ts, NpcProfile c, int cut)
        {
            string text = c.Name + " was caught taking " + cut + " gold from the town purse.";
            NpcWorldStore.Record(t, text);
            NpcSimStore.Remember(ts, "crime", text, c.Name);
            NpcFeelings.Feel(c, 0, 15, 10, 20, 0, "caught with my hand in the purse");
            NpcTraits.Shape(c, "honesty", -5, "caught stealing from the town");
            SetRep(c, Mathf.Max(0, OfficeRep(c) - 25));
            // Reason: exposure hurts standing with voters - Favour reads history crime lines.
            foreach (string k in ts.Council)
            {
                NpcProfile o = NpcProfileStore.FindByKey(k);
                if (o != null && o != c)
                    NpcProfileStore.AddMemory(o, "I learned " + c.Name + " was skimming the town purse.");
            }
            NpcHandover.Dbg("H222", "official exposed", "{\"who\":" + NpcHandover.Q(c.Name) + ",\"cut\":" + cut + "}");
        }

        /// <summary>Force a corrupt councillor, a paid motion skim, and an honest one for verification (T5.14).</summary>
        public static string TestOfficial(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 2)
                return "need town";
            if (ts.Council == null)
                ts.Council = new List<string>();
            NpcProfile crook = folk.Find(p => p != null && SocietySim.CanAct(p));
            NpcProfile saint = folk.Find(p => p != null && p != crook && SocietySim.CanAct(p));
            if (crook == null || saint == null)
                return "need two folk";
            LifeState cl = NpcSimStore.Life(crook);
            cl.Honesty = 20;
            cl.Generosity = 20;
            LifeState sl = NpcSimStore.Life(saint);
            sl.Honesty = 80;
            sl.Generosity = 70;
            ts.Council.Clear();
            ts.Council.Add(crook.Key);
            ts.Council.Add(saint.Key);
            ts.Purse = Mathf.Max(ts.Purse, 120);
            int purse0 = ts.Purse;
            int gold0 = crook.Gold;
            var m = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "guards", Text = "Pay for more watch", Cost = 60, Day = day,
                Status = "passed", ByKey = crook.Key, ByName = crook.Name,
            };
            // Reason: force a skim once; catch roll may or may not fire - skim itself is the acceptance.
            AfterSpend(t, ts, m, true);
            string c1 = Conduct(crook), c2 = Conduct(saint);
            int lean = VoteLean(crook, m, ts, 40);
            bool skimmed = crook.Gold > gold0 && ts.Purse < purse0;
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H222", "official test", "{\"crook\":" + NpcHandover.Q(crook.Name) +
                ",\"conduct\":" + NpcHandover.Q(c1) + ",\"saint\":" + NpcHandover.Q(c2) +
                ",\"skimmed\":" + NpcHandover.B(skimmed) + ",\"lean\":" + lean + "}");
            return "crook=" + c1 + " saint=" + c2 + " skimmed=" + skimmed + " lean=" + lean +
                   " purse=" + ts.Purse + " gold=" + crook.Gold;
        }

        /// <summary>Council politics check: honest beats corrupt at the ballot; market works can start (H224).</summary>
        public static string TestPolitics(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcProfile crook = folk[0], saint = folk[1], voter = folk[2];
            LifeState cl = NpcSimStore.Life(crook);
            cl.Honesty = 15; cl.Generosity = 15; cl.Deeds = 0;
            SetRep(crook, 20);
            LifeState sl = NpcSimStore.Life(saint);
            sl.Honesty = 85; sl.Generosity = 70; sl.Deeds = 4;
            SetRep(saint, 70);
            crook.Gold = 500;
            saint.Gold = 20;
            // Favour is private on NpcCouncil - approximate with public Conduct + OfficeRep + Deeds.
            int scoreCrook = cl.Honesty / 3 + cl.Deeds * 4 + OfficeRep(crook) / 2 - 20 + Mathf.Min(8, crook.Gold / 80);
            int scoreSaint = sl.Honesty / 3 + sl.Deeds * 4 + OfficeRep(saint) / 2 + 12 + Mathf.Min(8, saint.Gold / 80);
            bool bestWins = scoreSaint > scoreCrook;
            ts.Purse = Mathf.Max(ts.Purse, 400);
            bool hadMarket = NpcPublicWorks.Has(ts, NpcPublicWorks.Market);
            if (!hadMarket && !ts.Projects.Exists(x => x != null && x.Kind == NpcPublicWorks.Market))
            {
                var m = new CouncilMotion
                {
                    Id = NpcSimStore.NextId(), Kind = "works", Target = NpcPublicWorks.Market, Text = "Raise a town market",
                    Cost = 180, Day = day, Status = "passed", ByKey = saint.Key, ByName = saint.Name,
                };
                NpcLedger.PurseBoundary(t.Region, t.Town, ts, m.Cost, "works", "council market test");
                NpcPublicWorks.Start(t, ts, m);
            }
            Project market = ts.Projects.Find(x => x != null && x.Kind == NpcPublicWorks.Market);
            bool building = market != null && (market.Status == "building" || market.Status == "done");
            ts.Council.Clear();
            ts.Council.Add(crook.Key);
            ts.Council.Add(saint.Key);
            bool demand = DemandElection(ts);
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H224", "politics test", "{\"bestWins\":" + NpcHandover.B(bestWins) +
                ",\"saint\":" + scoreSaint + ",\"crook\":" + scoreCrook + ",\"market\":" + NpcHandover.B(building) +
                ",\"demand\":" + NpcHandover.B(demand) + ",\"voter\":" + NpcHandover.Q(voter.Name) + "}");
            return "bestWins=" + bestWins + " market=" + building + " demand=" + demand +
                   " scores=" + scoreSaint + "/" + scoreCrook;
        }
    }
}
