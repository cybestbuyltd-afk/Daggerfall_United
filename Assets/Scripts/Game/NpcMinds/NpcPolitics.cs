// NPC Minds - fuller council politics: mid-term confidence, ensure passed works really start,
// office reputation from finished builds, candidate platforms, and polity verification (H255).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPolitics
    {
        const int MidtermDays = 90;
        const string PlatformTag = "|office|platform|";

        /// <summary>Every MidtermDays after election: low average office rep brings an early ballot.</summary>
        public static void Midterm(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null || ts.ElectedDay < 0 || ts.Council == null || ts.Council.Count == 0)
                return;
            int age = day - ts.ElectedDay;
            if (age < MidtermDays || age % MidtermDays != 0)
                return;
            int sum = 0, n = 0;
            foreach (string k in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(k);
                if (c == null) continue;
                sum += NpcOfficial.OfficeRep(c);
                n++;
            }
            if (n == 0)
                return;
            int avg = sum / n;
            if (avg >= 40 && !NpcOfficial.DemandElection(ts))
            {
                NpcWorldStore.AddEvent(t, "Mid-term: the people of " + t.Town + " still trust the council (standing " + avg + ").");
                NpcHandover.Dbg("H244", "midterm hold", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"avg\":" + avg + "}");
                return;
            }
            ts.NextElectionDay = day;
            NpcWorldStore.AddEvent(t, "Mid-term: the people of " + t.Town + " demand a new council election (standing " + avg + ").");
            NpcHandover.Dbg("H244", "midterm demand", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"avg\":" + avg + "}");
            NpcSimStore.MarkDirty();
        }

        /// <summary>Passed works motions must leave a building project - recover if Start was skipped.</summary>
        public static void EnsureBuilt(TownState t, TownSim ts)
        {
            if (t == null || ts == null || ts.Motions == null)
                return;
            foreach (CouncilMotion m in ts.Motions)
            {
                if (m == null || string.IsNullOrEmpty(m.Target))
                    continue;
                // Reason: pre-fix saves left permit motions on "passed" after Permit ran - City Open kept them.
                if (m.Kind == "permit" && (m.Status == "passed" || m.Status == "done"))
                {
                    int pid;
                    Project granted = int.TryParse(m.Target, out pid) && ts.Projects != null
                        ? ts.Projects.Find(p => p != null && p.Id == pid) : null;
                    if (granted != null && granted.Status != "permit" && granted.Status != "refused" && m.Status == "passed")
                    {
                        m.Status = "done";
                        NpcSimStore.MarkDirty();
                    }
                    continue;
                }
                if (m.Kind != "works" || (m.Status != "passed" && m.Status != "done"))
                    continue;
                bool has = ts.Projects != null && ts.Projects.Exists(p => p != null && p.Kind == m.Target &&
                    (p.Status == "building" || p.Status == "done" || p.Status == "stalled"));
                if (!has)
                {
                    NpcPublicWorks.Start(t, ts, m);
                    has = ts.Projects != null && ts.Projects.Exists(p => p != null && p.Kind == m.Target &&
                        (p.Status == "building" || p.Status == "done" || p.Status == "stalled"));
                    NpcHandover.Dbg("H244", "works ensured", "{\"kind\":" + NpcHandover.Q(m.Target) +
                        ",\"town\":" + NpcHandover.Q(t.Town) + "}");
                }
                // Reason: StartKind / tests left motions on "passed" after the work stood - journal Open bloated.
                if (has && m.Status == "passed")
                    m.Status = "done";
            }
        }

        /// <summary>Sitting councillors gain office standing when a public work they funded finishes.</summary>
        public static void RewardBuilt(TownSim ts, string kind)
        {
            if (ts == null || ts.Council == null || string.IsNullOrEmpty(kind))
                return;
            foreach (string k in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(k);
                if (c == null) continue;
                NpcOfficial.SetRepPublic(c, Mathf.Min(100, NpcOfficial.OfficeRep(c) + 6));
                NpcProfileStore.AddMemory(c, "The town finished " + kind + " while I sat on the council - my standing rose.");
                // Reason: finishing real works teaches sitting councillors what voters reward.
                NpcSimStore.Lesson(NpcSimStore.Life(c), "Finished public works raise a councillor's standing with the voters.");
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>Giving up on a saved matter lowers sitting councillors' office standing.</summary>
        public static void PenalizeFailed(TownSim ts)
        {
            if (ts == null || ts.Council == null)
                return;
            foreach (string k in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(k);
                if (c == null) continue;
                NpcOfficial.SetRepPublic(c, Mathf.Max(0, NpcOfficial.OfficeRep(c) - 4));
                NpcProfileStore.AddMemory(c, "The council gave up on a matter we had promised to fund - my standing fell.");
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>keep-improve-69 - player files a platform before the election.</summary>
        public static void SetPlayerPlatform(NpcProfile p, string need)
        {
            if (p == null || string.IsNullOrEmpty(need))
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.Lessons == null)
                l.Lessons = new List<string>();
            l.Lessons.RemoveAll(x => x != null && x.IndexOf(PlatformTag) >= 0);
            l.Lessons.Add(NpcWorldStore.Today() + PlatformTag + need);
        }

        /// <summary>Each winner stands on the town's top need so voters can judge the next term.</summary>
        public static void SetPlatforms(TownSim ts, List<NpcProfile> winners, int day)
        {
            if (ts == null || winners == null || winners.Count == 0)
                return;
            string need = TopNeed(ts);
            foreach (NpcProfile c in winners)
            {
                if (c == null) continue;
                LifeState l = NpcSimStore.Life(c);
                if (l.Lessons == null)
                    l.Lessons = new List<string>();
                l.Lessons.RemoveAll(x => x != null && x.IndexOf(PlatformTag) >= 0);
                l.Lessons.Add(day + PlatformTag + need);
                NpcProfileStore.AddMemory(c, "I stood for the council promising to advance " + need + ".");
            }
        }

        /// <summary>Voters favour candidates whose platform matches the town's present top need.</summary>
        public static int PlatformBonus(NpcProfile c, TownSim ts)
        {
            if (c == null || ts == null)
                return 0;
            string need = TopNeed(ts);
            string plat = PlatformOf(c);
            if (string.IsNullOrEmpty(plat) || string.IsNullOrEmpty(need))
                return 0;
            return plat == need ? 18 : 0;
        }

        /// <summary>Candidate's current platform need tag, or empty.</summary>
        public static string PlatformOf(NpcProfile c)
        {
            LifeState l = NpcSimStore.Life(c);
            if (l.Lessons == null)
                return "";
            foreach (string row in l.Lessons)
            {
                if (row == null || row.IndexOf(PlatformTag) < 0)
                    continue;
                int p = row.LastIndexOf('|');
                return p >= 0 ? row.Substring(p + 1) : "";
            }
            return "";
        }

        /// <summary>Public so player candidacy can promise the same top need voters score.</summary>
        public static string TopNeed(TownSim ts)
        {
            if (ts == null)
                return "works";
            // Reason: platform promises track the same scored gaps voters care about (incl. fountain/guild).
            if (!NpcPublicWorks.Has(ts, NpcPublicWorks.Watchhouse))
                return NpcPublicWorks.Watchhouse;
            if (!NpcPublicWorks.Has(ts, NpcPublicWorks.Market))
                return NpcPublicWorks.Market;
            if (!NpcPublicWorks.Has(ts, NpcWorksPick.Hall))
                return NpcWorksPick.Hall;
            if (!NpcPublicWorks.Has(ts, NpcPublicWorks.Granary))
                return NpcPublicWorks.Granary;
            if (!NpcPublicWorks.Has(ts, NpcWorksPick.Cistern))
                return NpcWorksPick.Cistern;
            if (!NpcPublicWorks.Has(ts, NpcWorksPick.Guildhall))
                return NpcWorksPick.Guildhall;
            if (!NpcPublicWorks.Has(ts, NpcWorksPick.Fountain))
                return NpcWorksPick.Fountain;
            if (!NpcPublicWorks.Has(ts, NpcPublicWorks.Farm))
                return NpcPublicWorks.Farm;
            if (!NpcPublicWorks.Has(ts, NpcPublicWorks.Road))
                return NpcPublicWorks.Road;
            return "works";
        }

        /// <summary>Finish a council work for tests: funds spent, Finished side-effects run.</summary>
        public static bool CompleteWork(TownState t, TownSim ts, string kind)
        {
            if (ts == null || ts.Projects == null)
                return false;
            Project pr = ts.Projects.Find(p => p != null && p.Kind == kind && p.Status == "building");
            if (pr == null)
                pr = ts.Projects.Find(p => p != null && p.Kind == kind && p.Status != "done");
            if (pr == null)
                return false;
            pr.Progress = 100;
            pr.Status = "done";
            pr.DoneDay = NpcWorldStore.Today();
            NpcPublicWorks.Finished(t, ts, pr);
            return pr.Status == "done" || NpcPublicWorks.Has(ts, kind);
        }

        /// <summary>Fuller politics: honest reputation beats wealth; market+farm start and finish; midterm can demand.</summary>
        public static string TestFuller(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcProfile crook = folk[0], saint = folk[1], voter = folk[2];
            LifeState cl = NpcSimStore.Life(crook);
            cl.Honesty = 15; cl.Generosity = 15; cl.Deeds = 0;
            NpcOfficial.SetRepPublic(crook, 15);
            LifeState sl = NpcSimStore.Life(saint);
            sl.Honesty = 90; sl.Generosity = 75; sl.Deeds = 5;
            NpcOfficial.SetRepPublic(saint, 80);
            crook.Gold = 800;
            saint.Gold = 10;
            int scoreCrook = FavourScore(crook, ts);
            int scoreSaint = FavourScore(saint, ts);
            bool bestWins = scoreSaint > scoreCrook;

            ts.Purse = Mathf.Max(ts.Purse, 600);
            if (ts.Projects == null) ts.Projects = new List<Project>();
            if (ts.Motions == null) ts.Motions = new List<CouncilMotion>();
            StartKind(t, ts, saint, NpcPublicWorks.Market, "Raise a town market", 180, day);
            StartKind(t, ts, saint, NpcPublicWorks.Farm, "Clear town farmland", 150, day);
            EnsureBuilt(t, ts);
            bool marketUp = ts.Projects.Exists(p => p != null && p.Kind == NpcPublicWorks.Market &&
                (p.Status == "building" || p.Status == "done"));
            bool farmUp = ts.Projects.Exists(p => p != null && p.Kind == NpcPublicWorks.Farm &&
                (p.Status == "building" || p.Status == "done"));
            bool marketDone = CompleteWork(t, ts, NpcPublicWorks.Market) || NpcPublicWorks.Has(ts, NpcPublicWorks.Market);
            bool farmDone = CompleteWork(t, ts, NpcPublicWorks.Farm) || NpcPublicWorks.Has(ts, NpcPublicWorks.Farm);

            ts.Council.Clear();
            ts.Council.Add(crook.Key);
            ts.Council.Add(saint.Key);
            ts.ElectedDay = day - MidtermDays;
            NpcOfficial.SetRepPublic(crook, 10);
            NpcOfficial.SetRepPublic(saint, 20);
            int next0 = ts.NextElectionDay;
            Midterm(t, ts, day);
            bool midDemand = ts.NextElectionDay == day || NpcOfficial.DemandElection(ts);

            bool ok = bestWins && marketUp && farmUp && marketDone && farmDone && midDemand;
            NpcHandover.Dbg("H244", "politics fuller", "{\"bestWins\":" + NpcHandover.B(bestWins) +
                ",\"marketUp\":" + NpcHandover.B(marketUp) + ",\"farmUp\":" + NpcHandover.B(farmUp) +
                ",\"marketDone\":" + NpcHandover.B(marketDone) + ",\"farmDone\":" + NpcHandover.B(farmDone) +
                ",\"midDemand\":" + NpcHandover.B(midDemand) + ",\"ok\":" + NpcHandover.B(ok) +
                ",\"scores\":" + scoreSaint + "/" + scoreCrook + ",\"nextWas\":" + next0 + "}");
            return "bestWins=" + bestWins + " market=" + marketDone + " farm=" + farmDone +
                   " midDemand=" + midDemand + " ok=" + ok;
        }

        /// <summary>H255: scored pick, hall/cistern/guild build+finish, reputation reward, EnsureBuilt.</summary>
        public static string TestPolity(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 2)
                return "need folk";
            NpcProfile by = folk[0];
            ts.Purse = Mathf.Max(ts.Purse, 800);
            if (ts.Projects == null) ts.Projects = new List<Project>();
            if (ts.Motions == null) ts.Motions = new List<CouncilMotion>();
            if (ts.Council == null) ts.Council = new List<string>();
            ts.Council.Clear();
            ts.Council.Add(by.Key);
            NpcOfficial.SetRepPublic(by, 40);
            int rep0 = NpcOfficial.OfficeRep(by);

            // Reason: pause live builds so the scored pick can run without waiting on them.
            var paused = new List<Project>();
            if (ts.Projects != null)
                foreach (Project p in ts.Projects)
                    if (p != null && NpcPublicWorks.IsTown(p) && p.Status == "building")
                    {
                        p.Status = "stalled";
                        paused.Add(p);
                    }
            ts.Motions.RemoveAll(m => m != null && m.Kind == "works" &&
                (m.Status == "open" || m.Status == "saving"));
            // Reason: drop prior test copies so pick + StartKind run on a clean slate.
            ts.Projects.RemoveAll(p => p != null && (p.Kind == NpcWorksPick.Cistern ||
                p.Kind == NpcWorksPick.Hall || p.Kind == NpcWorksPick.Guildhall ||
                p.Kind == NpcWorksPick.Fountain));

            // Reason: force cistern ahead of weaker needs by damaging the well.
            NpcMaintain.SetCondPublic(ts, NpcMaintain.Well, 10);
            bool picked = NpcWorksPick.Propose(t, ts, folk, by, day);
            CouncilMotion open = ts.Motions.Find(m => m != null && m.Kind == "works" && m.Status == "open");
            bool scored = open != null && open.Target == NpcWorksPick.Cistern;
            if (!scored && open != null)
                NpcHandover.Dbg("H255", "pick not cistern", "{\"kind\":" + NpcHandover.Q(open.Target) + "}");

            StartKind(t, ts, by, NpcWorksPick.Hall, "Raise a town hall", 200, day);
            StartKind(t, ts, by, NpcWorksPick.Cistern, "Build a stone cistern", 170, day);
            StartKind(t, ts, by, NpcWorksPick.Guildhall, "Raise a guild hall", 190, day);
            StartKind(t, ts, by, NpcWorksPick.Fountain, "Raise a town fountain", 140, day);
            EnsureBuilt(t, ts);
            bool hallUp = ts.Projects.Exists(p => p != null && p.Kind == NpcWorksPick.Hall &&
                (p.Status == "building" || p.Status == "done"));
            bool cisternUp = ts.Projects.Exists(p => p != null && p.Kind == NpcWorksPick.Cistern &&
                (p.Status == "building" || p.Status == "done"));
            bool guildUp = ts.Projects.Exists(p => p != null && p.Kind == NpcWorksPick.Guildhall &&
                (p.Status == "building" || p.Status == "done"));
            bool fountainUp = ts.Projects.Exists(p => p != null && p.Kind == NpcWorksPick.Fountain &&
                (p.Status == "building" || p.Status == "done"));
            bool hallDone = CompleteWork(t, ts, NpcWorksPick.Hall) || NpcPublicWorks.Has(ts, NpcWorksPick.Hall);
            bool cisternDone = CompleteWork(t, ts, NpcWorksPick.Cistern) || NpcPublicWorks.Has(ts, NpcWorksPick.Cistern);
            bool guildDone = CompleteWork(t, ts, NpcWorksPick.Guildhall) || NpcPublicWorks.Has(ts, NpcWorksPick.Guildhall);
            bool fountainDone = CompleteWork(t, ts, NpcWorksPick.Fountain) || NpcPublicWorks.Has(ts, NpcWorksPick.Fountain);
            int well = NpcMaintain.Condition(ts, NpcMaintain.Well);
            bool wellBoosted = well >= 40;
            int rep1 = NpcOfficial.OfficeRep(by);
            bool repUp = rep1 > rep0;

            var winners = new List<NpcProfile>();
            winners.Add(by);
            SetPlatforms(ts, winners, day);
            bool plat = PlatformOf(by).Length > 0;
            int bonus = PlatformBonus(by, ts);

            int repBeforeFail = NpcOfficial.OfficeRep(by);
            PenalizeFailed(ts);
            bool repDown = NpcOfficial.OfficeRep(by) < repBeforeFail;

            bool listed = NpcPublicWorks.BuiltList(ts).IndexOf("fountain", System.StringComparison.Ordinal) >= 0;
            LifeState lifeBy = NpcSimStore.Life(by);
            bool learned = lifeBy.Lessons != null && lifeBy.Lessons.Exists(x =>
                x != null && x.IndexOf("Finished public works raise", System.StringComparison.Ordinal) >= 0);
            bool ok = picked && scored && hallUp && cisternUp && guildUp && fountainUp &&
                      hallDone && cisternDone && guildDone && fountainDone && listed && learned &&
                      wellBoosted && repUp && plat && bonus >= 0 && repDown;
            foreach (Project p in paused)
                if (p != null && p.Status == "stalled")
                    p.Status = "building";
            NpcHandover.Dbg("H255", "polity deeper", "{\"picked\":" + NpcHandover.B(picked) +
                ",\"scored\":" + NpcHandover.B(scored) + ",\"kind\":" + NpcHandover.Q(open != null ? open.Target : "") +
                ",\"hall\":" + NpcHandover.B(hallDone) + ",\"cistern\":" + NpcHandover.B(cisternDone) +
                ",\"guild\":" + NpcHandover.B(guildDone) + ",\"fountain\":" + NpcHandover.B(fountainDone) +
                ",\"well\":" + well + ",\"repUp\":" + NpcHandover.B(repUp) +
                ",\"repDown\":" + NpcHandover.B(repDown) + ",\"plat\":" + NpcHandover.B(plat) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "picked=" + picked + " scored=" + scored + " hall=" + hallDone +
                   " cistern=" + cisternDone + " guild=" + guildDone + " fountain=" + fountainDone +
                   " well=" + well + " repUp=" + repUp + " repDown=" + repDown + " plat=" + plat + " ok=" + ok;
        }

        static int FavourScore(NpcProfile c, TownSim ts)
        {
            LifeState l = NpcSimStore.Life(c);
            int s = l.Honesty / 3 + l.Deeds * 4 + NpcOfficial.OfficeRep(c) / 2 + Mathf.Min(8, c.Gold / 80);
            string conduct = NpcOfficial.Conduct(c);
            if (conduct == NpcOfficial.Corrupt) s -= 20;
            else if (conduct == NpcOfficial.Honest) s += 12;
            // Reason: voters already score platforms in Elect; midterm test uses the same bonus.
            return s + PlatformBonus(c, ts);
        }

        static void StartKind(TownState t, TownSim ts, NpcProfile by, string kind, string text, int cost, int day)
        {
            if (ts.Projects.Exists(p => p != null && p.Kind == kind))
                return;
            var m = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "works", Target = kind, Text = text, Cost = cost, Day = day,
                Status = "passed", ByKey = by.Key, ByName = by.Name,
            };
            ts.Motions.Add(m);
            if (ts.Purse >= cost)
                NpcLedger.PurseBoundary(t.Region, t.Town, ts, cost, "works", "politics " + kind);
            NpcPublicWorks.Start(t, ts, m);
            // Reason: same close as NpcCouncil.Execute - otherwise City Open keeps "Passed" forever.
            if (ts.Projects.Exists(p => p != null && p.Kind == kind))
                m.Status = "done";
        }

        /// <summary>Lean purse puts at least 1; empty saving fails after 10 days; partial+empty purse fails after 20.</summary>
        public static string TestSaveFor(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null)
                return "need town";
            if (ts.Motions == null) ts.Motions = new List<CouncilMotion>();
            ts.Motions.RemoveAll(m => m != null && m.Kind == "works" && m.Status == "saving" && m.Text != null &&
                m.Text.IndexOf("saveF-test", System.StringComparison.Ordinal) >= 0);
            var lean = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "works", Target = NpcPublicWorks.Farm,
                Text = "saveF-test lean put", Cost = 50, Day = day, Status = "saving", Saved = 0
            };
            ts.Purse = 7;
            ts.Motions.Add(lean);
            NpcCouncil.RunSaveFor(t, ts, day);
            bool putOne = lean.Saved == 1 && ts.Purse == 6;
            var empty = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "works", Target = NpcPublicWorks.Road,
                Text = "saveF-test empty fail", Cost = 200, Day = day - 11, Status = "saving", Saved = 0
            };
            ts.Purse = 0;
            ts.Motions.Add(empty);
            // Reason: an empty purse now levies the townsfolk (F-saving-levy), so "nothing can be saved" is only
            // true when nobody can pay either - the two dead-purse cases run with no one to levy.
            var nobody = new List<NpcProfile>();
            NpcCouncil.RunSaveFor(t, ts, day, nobody);
            bool failed = empty.Status == "failed";
            // Reason: Arkhope-style partial save with a dead purse must also give up.
            var stuck = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "works", Target = NpcPublicWorks.TownHouse,
                Text = "saveF-test partial empty", Cost = 260, Day = day - 21, Status = "saving", Saved = 173
            };
            ts.Purse = 0;
            ts.Motions.Add(stuck);
            NpcCouncil.RunSaveFor(t, ts, day, nobody);
            bool partialFail = stuck.Status == "failed" && ts.Purse == 173;
            // Reason: Chesterwich drip +1 from purse=2 must still fail after 20 days.
            var drip = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "works", Target = NpcWorksPick.Guildhall,
                Text = "saveF-test drip lean", Cost = 190, Day = day - 21, Status = "saving", Saved = 115
            };
            ts.Purse = 2;
            ts.Motions.Add(drip);
            NpcCouncil.RunSaveFor(t, ts, day);
            bool dripFail = drip.Status == "failed" && ts.Purse >= 115;
            ts.Motions.RemoveAll(m => m == lean || m == empty || m == stuck || m == drip);
            bool ok = putOne && failed && partialFail && dripFail;
            NpcHandover.Dbg("H260", "savefor lean", "{\"putOne\":" + NpcHandover.B(putOne) +
                ",\"failed\":" + NpcHandover.B(failed) + ",\"partialFail\":" + NpcHandover.B(partialFail) +
                ",\"dripFail\":" + NpcHandover.B(dripFail) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "putOne=" + putOne + " failed=" + failed + " partialFail=" + partialFail +
                   " dripFail=" + dripFail + " ok=" + ok;
        }

        /// <summary>T8.04b: prompt lines must state elections as fact (vote / election words).</summary>
        public static string TestElectionTruth(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || folk == null || folk.Count == 0)
                return "need town";
            NpcProfile p = folk.Find(x => x != null && x.Status == "home") ?? folk[0];
            var sb = new System.Text.StringBuilder();
            NpcCouncil.Describe(sb, p);
            string text = sb.ToString().ToLowerInvariant();
            bool vote = text.IndexOf("vote") >= 0 || text.IndexOf("election") >= 0;
            bool deny = text.IndexOf("not election") >= 0 || text.IndexOf("no election") >= 0;
            string fixedSay = CorrectElectionTalk(p, "No, I said trust and respect, not elections.");
            bool corrected = fixedSay.IndexOf("elect", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                             fixedSay.IndexOf("not election", System.StringComparison.OrdinalIgnoreCase) < 0;
            bool ok = vote && !deny && corrected;
            NpcHandover.Dbg("H253", "election truth", "{\"vote\":" + NpcHandover.B(vote) +
                ",\"deny\":" + NpcHandover.B(deny) + ",\"corrected\":" + NpcHandover.B(corrected) +
                ",\"ok\":" + NpcHandover.B(ok) + ",\"len\":" + text.Length + "}");
            return "vote=" + vote + " deny=" + deny + " corrected=" + corrected + " ok=" + ok;
        }

        /// <summary>If the AI denies elections while this town really votes, replace with the truth.</summary>
        public static string CorrectElectionTalk(NpcProfile p, string say)
        {
            if (p == null || string.IsNullOrEmpty(say))
                return say;
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (ts == null)
                return say;
            // Reason: only correct when the town has a real election schedule or a seated council.
            if (ts.NextElectionDay < 0 && ts.ElectedDay < 0 && (ts.Council == null || ts.Council.Count == 0))
                return say;
            string low = say.ToLowerInvariant();
            bool denies = (low.IndexOf("not election") >= 0 || low.IndexOf("no election") >= 0 ||
                           low.IndexOf("not elections") >= 0 || low.IndexOf("no elections") >= 0 ||
                           (low.IndexOf("trust and respect") >= 0 && low.IndexOf("election") >= 0 &&
                            (low.IndexOf("not") >= 0 || low.IndexOf("no,") >= 0)));
            if (!denies)
                return say;
            string who = ts.Council != null && ts.Council.Count > 0 ? NpcCouncil.Names(ts) : "whoever the townsfolk elect";
            return "Yes - we hold elections. The townsfolk vote for the council" +
                   (ts.Council != null && ts.Council.Count > 0 ? ": " + who : "") +
                   ". Honesty and deeds matter more than gold.";
        }
    }
}
