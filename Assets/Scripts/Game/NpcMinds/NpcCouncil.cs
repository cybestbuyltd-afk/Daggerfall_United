// NPC Minds - town council: elect, propose, vote, save for works, and carry out what really passes.
using System.Collections.Generic;
using UnityEngine;
namespace NpcMinds
{
    public static class NpcCouncil
    {
        const int MinAdults = 5, Term = 360, FirstCall = 3, GuardCost = 60, GuardDays = 30, FestivalCost = 30, Pass = 30,
                  RansomAfterDays = 10, RansomCost = 150, SaveDays = 40;

        /// <summary>Open votes due today or overdue need Day replay.</summary>
        public static bool NeedsVote(TownSim ts, int day)
        {
            if (ts == null || ts.Motions == null)
                return false;
            foreach (CouncilMotion m in ts.Motions) // Reason: F-motion-pending - overdue Day<today must reopen too.
                if (m != null && m.Status == "open" && m.Day <= day)
                    return true;
            return false;
        }

        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            List<NpcProfile> adults = folk.FindAll(p => SocietySim.CanAct(p) && (p.Age < 0 || p.Age >= 18));
            // Reason: F-motion-day - CapFolk can hand fewer than MinAdults; still Decide open votes.
            if (adults.Count < MinAdults)
            {
                if (NeedsVote(ts, day) && ts.Council != null && ts.Council.Count > 0)
                {
                    foreach (CouncilMotion aged in ts.Motions)
                        if (aged != null && aged.Status == "open" && aged.Day >= day)
                            aged.Day = day - 1;
                    foreach (CouncilMotion m in ts.Motions)
                        if (m != null && m.Status == "open" && day > m.Day)
                            Decide(t, ts, m, rng);
                }
                return; // F-saving-levy: HealMotionTowns drips saving when CapFolk skips SaveFor
            }
            if (ts.NextElectionDay < 0)
            {
                ts.NextElectionDay = day + FirstCall;
                NpcWorldStore.AddEvent(t, "An election for the council of " + t.Town + " was called, " + FirstCall + " days from now.");
                return;
            }
            NpcCandidacy.MaybeNpcFile(t, ts, folk, day); // OT-E1
            NpcCandidacy.Remind(t, ts, day);
            ts.Council.RemoveAll(k => { NpcProfile c = NpcProfileStore.FindByKey(k); return c == null || c.Status == "dead" || c.Status == "exiled"; });
            bool early = NpcOfficial.DemandElection(ts) && day > ts.ElectedDay + 30;
            if (day >= ts.NextElectionDay || early || (ts.Council.Count == 0 && ts.ElectedDay >= 0))
            {
                if (early)
                    NpcWorldStore.AddEvent(t, "The people of " + t.Town + " called an early council election after corruption in office.");
                Elect(t, ts, adults, day, rng);
                ts.NextElectionDay = day + Term;
            }
            // Reason: F-petition-close - citizen asks that already linked a project must not stay "passed".
            NpcPetition.HealPassed(ts);
            // Reason: fuller politics - mid-term confidence; passed works must leave a real project.
            NpcPolitics.Midterm(t, ts, day);
            NpcPolitics.EnsureBuilt(t, ts);
            NpcFestivals.Scrub(t, ts);
            SaveFor(t, ts, day, folk);
            // Reason: F-motion-day - age open motions on Today before Propose so Decide can run on replay.
            foreach (CouncilMotion aged in ts.Motions)
                if (aged != null && aged.Status == "open" && aged.Day >= day)
                    aged.Day = day - 1;
            Propose(t, ts, folk, day);
            foreach (CouncilMotion m in ts.Motions)
                if (m.Status == "open" && day > m.Day)
                    Decide(t, ts, m, rng);
            ts.Motions.RemoveAll(m => m.Status != "open" && day - m.Day > 60);
            if (ts.GuardFund > 0)
                ts.GuardFund--;
        }
        static void Elect(TownState t, TownSim ts, List<NpcProfile> adults, int day, System.Random rng)
        {
            var scored = new List<KeyValuePair<int, NpcProfile>>();
            foreach (NpcProfile p in adults)
            {
                LifeState l = NpcSimStore.Life(p);
                scored.Add(new KeyValuePair<int, NpcProfile>(l.Ambition + l.Sociability / 2 + p.Skill / 4 + Mathf.Min(20, p.Gold / 25) + rng.Next(20), p));
            }
            scored.Sort((a, b) => b.Key.CompareTo(a.Key));
            int stand = Mathf.Clamp(adults.Count / 3, 3, 7);
            var candidates = new List<NpcProfile>();
            for (int i = 0; i < scored.Count && candidates.Count < stand; i++)
                candidates.Add(scored[i].Value);
            // Reason: keep-improve-69 / OT-E1 - filed player + NPCs join the Elect shortlist.
            NpcPlayerCouncil.AddCandidate(candidates, t, ts);
            NpcCandidacy.AddFiled(candidates, t, ts);
            // Reason: OT-E2 - form stored opinions once, then each eligible adult casts one ballot.
            List<NpcProfile> voters = adults.FindAll(NpcOpinions.EligibleVoter);
            NpcOpinions.Prepare(voters, candidates, ts);
            var votes = new Dictionary<string, int>();
            foreach (NpcProfile c in candidates)
                votes[c.Key] = 0;
            foreach (NpcProfile voter in voters)
            {
                NpcProfile best = null;
                int bestScore = int.MinValue;
                foreach (NpcProfile c in candidates)
                {
                    int s = Favour(voter, c, ts) + rng.Next(15);
                    if (s > bestScore)
                    {
                        bestScore = s;
                        best = c;
                    }
                }
                if (best != null)
                    votes[best.Key]++;
            }
            candidates.Sort((a, b) => votes[b.Key].CompareTo(votes[a.Key]));
            int seats = Mathf.Clamp(candidates.Count / 2 + 1, 3, 5);
            ts.Council.Clear();
            var tally = new List<string>();
            var winners = new List<NpcProfile>();
            for (int i = 0; i < candidates.Count; i++)
            {
                NpcProfile c = candidates[i];
                tally.Add(c.Name + " " + votes[c.Key]);
                if (i < seats)
                {
                    ts.Council.Add(c.Key);
                    winners.Add(c);
                    NpcProfileStore.AddMemory(c, "The people of " + t.Town + " elected me to the council (" + votes[c.Key] + " votes).");
                    NpcFeelings.Feel(c, 20, 0, 0, 0, 0, "I was elected to the council");
                    NpcTraits.Shape(c, "ambition", 2, null);
                    NpcOfficial.OnElected(c);
                }
                else
                {
                    NpcProfileStore.AddMemory(c, "I stood for the council of " + t.Town + " and lost (" + votes[c.Key] + " votes).");
                    NpcOfficial.OnLost(c);
                }
            }
            NpcCandidacy.MarkResults(ts, winners);
            // Reason: fuller polity - winners carry a platform tied to the town's top need.
            NpcPolitics.SetPlatforms(ts, winners, day);
            ts.ElectedDay = day;
            string text = "The town elected its council: " + Names(ts) + " (votes: " + string.Join(", ", tally.ToArray()) + ").";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, "New council in " + t.Town + ": " + Names(ts) + ".");
            NpcSimStore.Remember(ts, "elected", text);
            // #region agent log
            NpcHandover.Dbg("H104", "council elected", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"tally\":" + NpcHandover.Q(string.Join(", ", tally.ToArray())) + "}");
            // #endregion
        }
        /// <summary>OT-E2 - ballot score from stored political opinions (honesty/deeds/service over gold).</summary>
        static int Favour(NpcProfile voter, NpcProfile c, TownSim ts)
        {
            return NpcOpinions.Score(voter, c, ts);
        }

        /// <summary>What the town's history and needs put before the council - one new matter a day at most.</summary>
        static void Propose(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (ts.Motions.Exists(m => m.Status == "open"))
                return;
            NpcProfile by = ts.Council.Count > 0 ? NpcProfileStore.FindByKey(ts.Council[day % ts.Council.Count]) : null;
            if (by == null)
                return;
            foreach (string h in ts.History)
            {
                string[] f = h.Split('|');
                int when;
                if (f.Length < 3 || f[1] != "defence" || !int.TryParse(f[0], out when) || day - when < 2 || day - when > Term)
                    continue;
                if (ts.Festivals.Exists(x => x.Why == f[2]) || ts.Motions.Exists(m => m.Why == f[2]))
                    continue;
                string name = NpcFestivals.NameFor(f[2], t.Town);
                Put(ts, by, "festival", "Keep " + name + " every year, on the day it happened", name, FestivalCost, f[2], day);
                return;
            }
            foreach (NpcProfile held in folk)
                if (NpcCaptives.DaysHeld(held, day) >= RansomAfterDays && !ts.Motions.Exists(m => m.Kind == "ransom" && m.Target == held.Key && (day - m.Day < 10 || m.Status == "saving")))
                {
                    Put(ts, by, "ransom", "Pay " + RansomCost + " gold to buy " + held.Name + " back from " + held.AwayPlace, held.Key, RansomCost,
                        held.Name + " has been held for " + NpcCaptives.DaysHeld(held, day) + " days", day);
                    return;
                }
            int crimes = 0;
            foreach (string e in t.Events)
                if (e.Contains("stealing") || e.Contains("killed") || e.Contains("robbed") || e.Contains("stole"))
                    crimes++;
            // Reason: T5.15 safety customs; T3.09 folk lessons also call for funded watch.
            int crimeNeed = NpcCustoms.Top(ts) == NpcCustoms.Safety ? 1 : 2;
            int lessonWatch = NpcLessonChoice.WatchBoost(folk);
            if ((crimes >= crimeNeed || lessonWatch >= 28) && ts.GuardFund == 0 && !Recently(ts, "guards", day, 30))
            {
                string why = lessonWatch >= 28 && crimes < crimeNeed ? "folk learned the streets need more of the watch"
                    : crimes + " crimes of late";
                Put(ts, by, "guards", "Pay for more of the watch for a month (" + GuardCost + " gold)", "", GuardCost, why, day);
                return;
            }
            // Reason: T5.12 - a failing well/bridge comes before new monuments.
            if (NpcMaintain.Propose(t, ts, by, day))
                return;
            if (NpcPublicWorks.Propose(t, ts, folk, by, day))
                return;
            if (NpcTownFair.Propose(t, ts, by, day))
                return;
            int people = Mathf.Max(1, folk.Count), idle = folk.FindAll(p => SocietySim.CanAct(p) && NpcSimStore.Life(p).IdleDays > 0).Count;
            // Reason: tax rise only when purse is short and folk went unpaid (not every lean day).
            if (ts.Purse < 15 * people && idle * 4 >= people && ts.TaxPercent < 15 && !Recently(ts, "tax", day, 20))
                Put(ts, by, "tax", "Raise the tax to " + (ts.TaxPercent + 2) + "%", (ts.TaxPercent + 2).ToString(), 0,
                    idle + " of " + people + " people had no paid work because the town purse was nearly empty", day);
            else if (ts.Purse > 90 * people && ts.TaxPercent > 2 && !Recently(ts, "tax", day, 20))
                Put(ts, by, "tax", "Lower the tax to " + (ts.TaxPercent - 2) + "%", (ts.TaxPercent - 2).ToString(), 0, "the town purse is full", day);
        }

        static bool Recently(TownSim ts, string kind, int day, int days)
        {
            return ts.Motions.Exists(m => m.Kind == kind && (day - m.Day < days || m.Status == "saving"));
        }

        public static void Put(TownSim ts, NpcProfile by, string kind, string text, string target, int cost, string why, int day)
        {
            ts.Motions.Add(new CouncilMotion { Id = NpcSimStore.NextId(), Kind = kind, Text = text, ByKey = by.Key, ByName = by.Name, Target = target, Cost = cost, Day = day, Why = why });
            NpcProfileStore.AddMemory(by, "I put before the council: " + text + ".");
        }

        /// <summary>A builder's request for leave goes before the council like any other matter.</summary>
        public static void AskPermit(TownSim ts, Project pr, NpcProfile owner)
        {
            if (ts.Council.Count == 0)
            {
                NpcProperty.Permit(NpcWorldStore.Town(ts.Region, ts.Town), ts, pr, true);   // no council yet: nobody to ask
                return;
            }
            ts.Motions.Add(new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "permit", Text = "Allow " + owner.Name + " to build " + pr.Name, ByKey = owner.Key, ByName = owner.Name,
                Target = pr.Id.ToString(), Day = NpcWorldStore.Today(), Why = owner.Name + " wants to build",
            });
        }

        /// <summary>Hall session / tests: vote and carry out an open/heard motion now (same path as the daily Decide).</summary>
        public static void RuleNow(TownState t, TownSim ts, CouncilMotion m, System.Random rng)
        {
            if (m == null || (m.Status != "open" && m.Status != NpcPetition.Heard && m.Status != NpcPetition.Scheduled))
                return;
            Decide(t, ts, m, rng ?? new System.Random());
        }

        static void Decide(TownState t, TownSim ts, CouncilMotion m, System.Random rng)
        {
            if (ts.Council.Count == 0)
                return;
            m.Yes = m.No = 0;
            var ayes = new List<string>();
            int plainYes = 0;
            foreach (string key in ts.Council)
            {
                // Reason: OT-E3 - resolve the player seat; skip when they did not attend today.
                if (!NpcPlayerSeat.MayVote(t, ts, key))
                    continue;
                NpcProfile c = NpcPlayerSeat.ResolveCouncillor(t, ts, key);
                // Reason: OT-C2 - absent councillors do not cast a silent vote.
                if (c == null || !SocietySim.CanAct(c))
                    continue;
                bool? recorded = NpcPlayerSeat.RecordedVote(ts, m, key);
                // Reason: L16 / D22 - a seated player who cast no vote on a matter abstains; no vote is rolled for them.
                if (!recorded.HasValue && NpcPlayerCouncil.IsPlayerKey(key))
                    continue;
                // Reason: D21 - the mover's practised speech moves a councillor; "plain" is the same vote without it.
                int lean = recorded.HasValue ? (recorded.Value ? Pass + 1 : Pass) : Stance(c, m, ts) + rng.Next(-15, 16);
                bool yes = recorded.HasValue ? recorded.Value : lean + NpcSkillSpeech.Sway(c, m) > Pass;
                if (lean > Pass) plainYes++;
                if (yes) { m.Yes++; ayes.Add(c.Name); } else m.No++;
            }
            bool passed = m.Yes > m.No && (m.Cost == 0 || ts.Purse >= m.Cost);
            // Reason: agreed works on a lean day are saved for, not refused.
            bool save = m.Yes > m.No && !passed && m.Kind != "permit";
            m.Status = passed ? "passed" : save ? "saving" : "failed";
            string result = "The council " + (m.Yes > m.No ? "agreed" : "refused") + ": " + m.Text + " (" + m.Yes + " for, " + m.No + " against" +
                            (save ? " - the purse cannot pay for it yet, so coin will be set aside for it each day" : "") + ").";
            NpcWorldStore.AddEvent(t, result);
            NpcSimStore.Remember(ts, "law", result);
            // Reason: OT-C1 - rulings are posted on the hall notice board (same truth as History).
            NpcHallPlace.PostNotice(ts, result);
            NpcSkillSpeech.Spoke(t, m, plainYes);
            // #region agent log
            NpcHandover.Dbg("H104", "council decides", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"motion\":" + NpcHandover.Q(m.Text) + ",\"yes\":" + m.Yes + ",\"no\":" + m.No + ",\"passed\":" + NpcHandover.B(passed) + ",\"saving\":" + NpcHandover.B(save) + ",\"purse\":" + ts.Purse + ",\"cost\":" + m.Cost + "}");
            // #endregion
            if (!save)
                Execute(t, ts, m, passed);
        }

        /// <summary>A tenth of the purse a day goes aside for each agreed matter it could not pay; when the sum is there the
        /// matter is carried out, and after SaveDays the council gives up and the coin goes back to the purse.</summary>
        static void SaveFor(TownState t, TownSim ts, int day, List<NpcProfile> folk)
        {
            foreach (CouncilMotion m in ts.Motions)
            {
                if (m.Status != "saving")
                    continue;
                // Reason: F-saving-levy - Midtown festival Saved=0 Purse=0 while folk held gold.
                if (ts.Purse <= 0 && m.Saved < m.Cost) // F-saving-levy
                    NpcEconomyMarket.SavingLevy(ts, folk != null ? folk : NpcProfileStore.AllInTown(t.Region, t.Town), Mathf.Min(5, m.Cost - m.Saved));
                int rawPut = Mathf.Min(m.Cost - m.Saved, Mathf.Max(0, ts.Purse / 10)); // lean: put>=1
                int put = rawPut;
                if (put == 0 && ts.Purse > 0 && m.Saved < m.Cost)
                    put = 1;
                ts.Purse -= put;
                m.Saved += put;
                if (m.Saved >= m.Cost)
                {
                    ts.Purse += m.Saved;
                    m.Saved = 0;
                    m.Status = "passed";
                    NpcWorldStore.AddEvent(t, "The council of " + t.Town + " has set aside the " + m.Cost + " gold it needed: " + m.Text + ".");
                    Execute(t, ts, m, true);
                }
                // Reason: empty/partial/drip (Chesterwich +1 from purse=2) must fail after 20d / SaveDays.
                else if (day - m.Day > SaveDays || (m.Saved == 0 && day - m.Day > 10) ||
                         (put == 0 && ts.Purse == 0 && m.Saved < m.Cost && day - m.Day > 20) ||
                         (day - m.Day > 20 && rawPut == 0 && m.Saved < m.Cost))
                {
                    ts.Purse += m.Saved;
                    NpcWorldStore.AddEvent(t, "The council of " + t.Town + " gave up saving for: " + m.Text + " - only " + m.Saved + " of " + m.Cost + " gold was set aside, and it went back to the purse.");
                    m.Saved = 0;
                    m.Status = "failed";
                    // Reason: RecentFail cools from fail day, not the old propose day (long SaveFor ate the cool).
                    m.Day = day;
                    // Reason: fuller polity - failing to deliver a saved work hurts office standing.
                    NpcPolitics.PenalizeFailed(ts);
                }
                // #region agent log
                NpcHandover.Dbg("H143", "council saving", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"motion\":" + NpcHandover.Q(m.Text) + ",\"put\":" + put + ",\"saved\":" + m.Saved + ",\"cost\":" + m.Cost + ",\"status\":" + NpcHandover.Q(m.Status) + ",\"purse\":" + ts.Purse + "}");
                // #endregion
            }
        }

        /// <summary>How this councillor leans: their own nature, interests and ties, never the same for everyone.</summary>
        static int Stance(NpcProfile c, CouncilMotion m, TownSim ts)
        {
            LifeState l = NpcSimStore.Life(c);
            int raw;
            switch (m.Kind)
            {
                case "festival": // Reason: F-festival-trust — TiesRich tips beyond Why-name alone.
                case "fair":
                    raw = NpcCouncilLean.Festival(c, m, ts);
                    break;
                case "guards": // Reason: F-guards-trust — TiesRich tips beyond caution/mem alone.
                    raw = NpcCouncilLean.Guards(c, m);
                    break;
                case "tax": // Reason: F-tax-trust — TiesRich tips beyond caution/gold alone.
                    raw = NpcCouncilLean.Tax(c, m, ts);
                    break;
                case "ransom": // Reason: F-ransom-trust — TiesRich tips beyond Close alone.
                    raw = NpcCouncilLean.Ransom(c, NpcProfileStore.FindByKey(m.Target), ts, m.Cost);
                    break;
                case "permit": // Reason: F-permit-trust — TiesRich BallotLean tips beyond Close/Foe.
                    raw = NpcCouncilLean.Permit(c, NpcProfileStore.FindByKey(m.ByKey));
                    break;
                case "works": raw = NpcPublicWorks.Stance(c, m, ts); break;
                case "repair": raw = NpcMaintain.Stance(c, m, ts); break;
                case "citizen": // Reason: F-citizen-trust — TiesRich tips beyond empathy/need.
                    raw = NpcCouncilLean.Citizen(c, m, ts);
                    break;
                default:
                    raw = Pass;
                    break;
            }
            // Reason: T5.14 - honest / biased / corrupt conduct really changes how they vote.
            return NpcOfficial.VoteLean(c, m, ts, raw);
        }

        static void Execute(TownState t, TownSim ts, CouncilMotion m, bool passed)
        {
            if (m.Kind == "permit")
            {
                int id;
                Project pr = int.TryParse(m.Target, out id) ? ts.Projects.Find(x => x.Id == id) : null;
                if (pr != null && pr.Status == "permit")
                    NpcProperty.Permit(t, ts, pr, passed);
                // Reason: early return skipped the shared done close; City Open kept "Passed" permits forever.
                m.Status = passed ? "done" : "failed";
                return;
            }
            if (!passed)
                return;
            // Reason: council spends the purse on works/festival/guards - named sink, D10 boundary.
            if (m.Cost > 0)
                NpcLedger.PurseBoundary(t.Region, t.Town, ts, m.Cost, m.Kind, "council " + m.Kind);
            // Reason: T5.14 - corrupt officials may skim after a real spend; honest ones do not.
            NpcOfficial.AfterSpend(t, ts, m, true);
            switch (m.Kind)
            {
                case "festival":
                    NpcFestivals.Found(t, ts, m);
                    break;
                case "fair":
                    NpcTownFair.Found(t, ts, m);
                    break;
                case "works":
                    NpcPublicWorks.Start(t, ts, m);
                    break;
                case "repair":
                    NpcMaintain.Start(t, ts, m);
                    break;
                case "guards":
                    ts.GuardFund += GuardDays;
                    NpcWorldStore.AddEvent(t, "More of the watch walk the streets of " + t.Town + ", paid by the council.");
                    Hire(t);
                    break;
                case "tax":
                    int to;
                    if (int.TryParse(m.Target, out to))
                        ts.TaxPercent = Mathf.Clamp(to, 1, 20);
                    break;
                case "ransom":
                    NpcProfile p = NpcProfileStore.FindByKey(m.Target);
                    // Reason: freed some other way before the vote - the gold stays in the purse.
                    if (p == null || p.Status != "kidnapped")
                    {
                        ts.Purse += m.Cost;
                        break;
                    }
                    string den = p.AwayPlace;
                    NpcCaptives.Free(p, "was bought back by the council", t);
                    NpcProfileStore.AddMemory(p, "The council of " + t.Town + " paid " + m.Cost + " gold to my captors in " + den + ". I am home.");
                    NpcFeelings.Feel(p, 25, -10, -20, -10, 0, "my town paid my ransom");
                    NpcWorldStore.AddEvent(t, "The council paid " + m.Cost + " gold and " + p.Name + " came home from " + den + ".");
                    break;
                case "citizen":
                    // Reason: OT-C4 - approval starts linked works; rejection keeps History (NpcPetition.Rule).
                    NpcPetition.CarryOut(t, ts, m);
                    break;
            }
            m.Status = "done";
        }

        /// <summary>Someone brave without work joins the watch the council now pays for.</summary>
        static void Hire(TownState t)
        {
            foreach (NpcProfile p in NpcProfileStore.AllInTown(t.Region, t.Town))
            {
                if (!SocietySim.CanAct(p) || p.Protected || p.Occupation == "guard" || p.Occupation == "thief" || p.HasShop)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.IdleDays < 3 || l.Courage < 50 || l.Honesty < 40) continue;
                NpcProfileStore.AddMemory(p, "I had no work, so I joined the town watch the council pays for. I was " + NpcWords.A(p.Occupation) + ".");
                p.Occupation = "guard"; l.IdleDays = 0;
                NpcWorldStore.AddEvent(t, p.Name + " joined the town watch.");
                return;
            }
        }

        public static double CatchChance(string region, string town)
        { return NpcSimStore.Town(region, town).GuardFund > 0 ? 0.6 : 0.35; }

        public static string Names(TownSim ts)
        {
            var names = new List<string>();
            foreach (string k in ts.Council)
            {
                NpcProfile p = NpcProfileStore.FindByKey(k);
                if (p == null && NpcPlayerCouncil.IsPlayerKey(k))
                    names.Add(NpcPlayerCouncil.PlayerName());
                else if (p != null)
                    names.Add(p.Name);
            }
            return string.Join(", ", names.ToArray());
        }

        public static void Describe(System.Text.StringBuilder sb, NpcProfile p) { NpcCouncilTalk.Describe(sb, p); }
        public static void RunSaveFor(TownState t, TownSim ts, int day) { SaveFor(t, ts, day, null); }
        public static void RunSaveFor(TownState t, TownSim ts, int day, List<NpcProfile> folk) { SaveFor(t, ts, day, folk); }
    }
}
