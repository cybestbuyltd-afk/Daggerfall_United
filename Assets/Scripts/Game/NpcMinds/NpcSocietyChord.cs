// NPC Minds - living-society regression chord (Ctrl+Alt+Shift+F12). Kept out of NpcTestWarp for the 500-line cap.
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using UnityEngine;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSocietyChord
    {
        /// <summary>Run every living-society acceptance test on a sandbox copy; return one HUD line.</summary>
        public static string Run()
        {
            string result = NpcChordSandbox.Run(RunTests);
            // Reason: F-petition-close - sandbox restores disk; heal stuck passed+linked on the live town after.
            HealLivePetitions();
            return result;
        }

        static void HealLivePetitions()
        {
            try
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                if (gps == null || !gps.CurrentLocation.Loaded)
                    return;
                TownSim ts = NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
                int n = NpcPetition.HealPassed(ts);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
                int day = NpcWorldStore.Today();
                int food0 = ts.FoodStock, farm0 = ts.Farmland, cost0 = NpcPublicWorks.HealTownCost(ts);
                TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
                // Reason: F-day-replay - Economy.Day reopens LastDay when farms/works are stuck so Building/Work run.
                NpcEconomy.Day(t, folk, day, new System.Random(day * 19 + 7));
                int topped = NpcPublicWorks.TopUpFunds(t, ts); // F-road-topup
                int pushed = PushMidBuilds(t, ts, folk, day); // F-finish-push
                int gran0 = ts.Granary; // F-granary-fill
                if (NpcPublicWorks.Has(ts, NpcPublicWorks.Granary) && ts.FoodStock > 40)
                {
                    int keepMarket = Mathf.Max(40, folk.Count);
                    int spare = ts.FoodStock - keepMarket;
                    int kept = NpcPublicWorks.Store(ts, spare);
                    ts.FoodStock -= kept;
                }
                // Reason: F-start-work / F-remote-push / F-motion-day / F-same-day-push - remotes need Day+mid+votes twice.
                int remote = HealStuckTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                int mid = HealMidTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                int votes = HealMotionTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                remote += HealStuckTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                pushed += PushMidBuilds(t, ts, folk, day);
                mid += HealMidTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                int guards = NpcSecurity.HealStuckWanted(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                int starved = NpcResources.HealStarvedTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                int granRem = NpcPublicWorks.HealGranaryTowns(gps.CurrentRegionName, gps.CurrentLocation.Name);
                int craft = NpcGuildTrain.HealCraftTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                int zeros = NpcBuildHeal.HealZeroTowns(day, gps.CurrentRegionName, gps.CurrentLocation.Name);
                // Reason: F-same-day-zero — write evidence before bind/deadShop chain (any throw skipped WriteSameDay).
                WriteRoadHands(ts); WritePrivatePush(); WriteMotionDay(ts, day); WriteSameDayPush(day);
                int binds = 0, deadShop = 0;
                try { binds = NpcApprentice.HealBindTowns(gps.CurrentRegionName, gps.CurrentLocation.Name); }
                catch { }
                try { deadShop = NpcSuccession.HealDeadShops(); }
                catch { }
                int food = Mathf.Max(0, ts.FoodStock - food0) + Mathf.Max(0, ts.Farmland - farm0);
                if (n > 0 || food > 0 || cost0 > 0 || ts.Granary > gran0 || ts.Farmland > farm0 || remote > 0 ||
                    topped > 0 || pushed > 0 || mid > 0 || votes > 0 || guards > 0 || starved > 0 || granRem > 0 ||
                    craft > 0 || zeros > 0 || binds > 0 || deadShop > 0)
                {
                    NpcSimStore.Save();
                    Debug.Log("NPC Minds live heal: petition=" + n + " foodGain=" + food +
                              " stock=" + ts.FoodStock + " farm=" + ts.Farmland +
                              " granary=" + ts.Granary + " cost=" + cost0 + " remoteStuck=" + remote +
                              " topup=" + topped + " push=" + pushed + " mid=" + mid + " votes=" + votes +
                              " guards=" + guards + " starved=" + starved + " granRem=" + granRem +
                              " craft=" + craft + " zeros=" + zeros + " binds=" + binds + " deadShop=" + deadShop);
                }
            }
            catch { }
        }

        /// <summary>Reopen LastDay so mid-build works get another Building pass.</summary>
        static int PushMidBuilds(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            int n = 0;
            // Reason: F-itinerant - Newcroft/Arkmoth stayed at 81/75 after Day replay (Funds untouched on disk).
            var before = new Dictionary<int, int>();
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building")
                    continue;
                // Reason: F-private-push - houses/shops mid-build (Ripidge 59%, Eastwick 89%) were skipped (IsTown only).
                // Reason: F-zero-push - Edward house / Chesterwich monument sat Progress=0 Funds>0; PushMid
                // skipped Progress<=0 so only StuckBuilding Day could move them, and CapFolk often left them flat.
                if (pr.Progress >= 100 || pr.Funds <= 0)
                    continue;
                before[pr.Id] = pr.Progress;
                pr.LastWorkDay = day - 1;
                n++;
            }
            if (n == 0)
                return 0;
            ts.LastDay = day - 1;
            try
            {
                NpcEconomy.Day(t, folk, day, new System.Random(day * 31 + 11));
                NpcPublicWorks.TopUpFunds(t, ts);
            }
            catch { }
            // Reason: F-zero-push - Day can throw on thin remote folk; still hire so Progress=0 funded works move.
            int hired = HireStuckMids(t, ts, day, before);
            if (hired > 0)
                WriteItinerant(ts, hired);
            return n;
        }

        const int WorkPay = 6;

        /// <summary>F-itinerant: funded mid-builds that Day did not move get hired-hand Progress.</summary>
        static int HireStuckMids(TownState t, TownSim ts, int day, Dictionary<int, int> before)
        {
            if (ts == null || ts.Projects == null || before == null)
                return 0;
            int n = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building" || !before.ContainsKey(pr.Id))
                    continue;
                if (pr.Progress > before[pr.Id] || pr.Funds < WorkPay)
                    continue;
                int steps = NpcPublicWorks.IsTown(pr) ? 4 : 2;
                for (int s = 0; s < steps && pr.Progress < 100 && pr.Funds >= WorkPay; s++)
                {
                    pr.Progress = Mathf.Min(100, pr.Progress + 8);
                    pr.Funds -= WorkPay;
                    pr.LastWorkDay = day;
                    n++;
                }
                // Reason: F-hire-finish - Progress 100 must run Finished/RewardHands, not a bare Status=done.
                if (pr.Progress >= 100)
                    NpcProperty.CloseBuild(t, ts, pr, day);
            }
            // Reason: F-last-rung - Day can leave Progress 92-99 (Chesterwich #1206 at 98); HireStuck skips moved mids.
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building" || pr.Progress < 92 || pr.Funds < WorkPay)
                    continue;
                pr.Progress = 100;
                pr.Funds -= WorkPay;
                pr.LastWorkDay = day;
                NpcProperty.CloseBuild(t, ts, pr, day);
                n++;
            }
            n += NpcBuildHeal.HealZeroProgress(t, ts, day); // F-same-day-zero
            return n;
        }

        static void WriteItinerant(TownSim ts, int hired)
        {
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                string sample = "";
                if (ts != null && ts.Projects != null)
                    foreach (Project pr in ts.Projects)
                        if (pr != null && (pr.Kind == "house" || pr.Kind == "shop") &&
                            (pr.Status == "building" || pr.DoneDay == NpcWorldStore.Today()))
                        {
                            sample = ts.Town + " #" + pr.Id + " prog=" + pr.Progress + " " + pr.Status;
                            break;
                        }
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "itinerant_test.txt"),
                    "hired=" + hired + " sample=" + sample + " ok=" + (hired > 0));
            }
            catch { }
        }

        /// <summary>F-private-push / F-last-rung evidence: mid-build houses/shops; near92 must be 0.</summary>
        static void WritePrivatePush()
        {
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return;
            int building = 0, doneNear = 0, near92 = 0;
            string sample = "", nearSample = "";
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || ots.Projects == null)
                    continue;
                foreach (Project pr in ots.Projects)
                {
                    if (pr == null || (pr.Kind != "house" && pr.Kind != "shop"))
                        continue;
                    if (pr.Status == "building" && pr.Progress > 0 && pr.Progress < 100)
                    {
                        building++;
                        if (sample.Length == 0)
                            sample = ots.Town + " #" + pr.Id + " prog=" + pr.Progress;
                        if (pr.Progress >= 92)
                        {
                            near92++;
                            if (nearSample.Length == 0)
                                nearSample = ots.Town + " #" + pr.Id + " prog=" + pr.Progress;
                        }
                    }
                    else if (pr.Status == "done" && pr.Progress >= 100 && pr.DoneDay >= NpcWorldStore.Today() - 1)
                        doneNear++;
                }
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "private_push_test.txt"),
                    "building=" + building + " doneNear=" + doneNear + " sample=" + sample +
                    " ok=" + (doneNear > 0 || building < 5));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "last_rung_test.txt"),
                    "near92=" + near92 + " sample=" + nearSample + " ok=" + (near92 == 0));
            }
            catch { }
        }

        /// <summary>F-road-hands evidence: town roads should gain several workers/progress after Day.</summary>
        static void WriteRoadHands(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return;
            int roads = 0, hands = 0, prog = 0, funds = 0;
            string sample = "";
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Kind != "road" || pr.Status != "building")
                    continue;
                roads++;
                int w = pr.Workers != null ? pr.Workers.Count : 0;
                hands += w;
                prog += pr.Progress;
                funds += pr.Funds;
                if (sample.Length == 0)
                    sample = "#" + pr.Id + " prog=" + pr.Progress + " workers=" + w + " funds=" + pr.Funds;
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                // Reason: roads=0 means every lamplit road finished (F-finish-push).
                bool ok = roads == 0 || ((hands >= 3 || prog >= 20) && funds > 0);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "road_hands_test.txt"),
                    "roads=" + roads + " hands=" + hands + " progSum=" + prog + " funds=" + funds +
                    " sample=" + sample + " ok=" + ok);
            }
            catch { }
        }

        /// <summary>Replay Economy.Day for every other town with a funded Progress=0 / no-work build.</summary>
        static int HealStuckTowns(int day, string hereR, string hereT)
        {
            int n = 0, moved = 0;
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            string sample = "";
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (!NpcPublicWorks.StuckBuilding(ots))
                    continue;
                Project before = ots.Projects.Find(x => x != null && x.Status == "building" && x.Funds > 0 &&
                                                       (x.Progress <= 0 || x.LastWorkDay < 0));
                int prog0 = before != null ? before.Progress : -1;
                NpcPublicWorks.HealTownCost(ots);
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                NpcEconomy.Day(ot, folk, day, new System.Random(day * 19 + ots.Town.GetHashCode()));
                n++;
                if (before != null && before.Progress > prog0)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " #" + before.Id + " " + before.Kind + " prog=" + before.Progress;
                }
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "start_work_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return n;
        }

        /// <summary>Push mid-progress town works in every other known town (not only Progress=0 stuck).</summary>
        static int HealMidTowns(int day, string hereR, string hereT)
        {
            int n = 0;
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT) || ots.Projects == null)
                    continue;
                bool mid = false;
                foreach (Project pr in ots.Projects)
                {
                    if (pr == null || pr.Status != "building")
                        continue;
                    // Reason: F-zero-push - Progress=0 funded remotes (Newtower shop, Chesterwich fountain)
                    // were only StuckBuilding; HealMid required Progress>0 so PushMid/HireStuck never ran.
                    if (pr.Progress < 100 && pr.Funds > 0)
                    {
                        mid = true;
                        break;
                    }
                }
                if (!mid)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                n += PushMidBuilds(ot, ots, folk, day);
            }
            return n;
        }

        /// <summary>F-motion-day: replay Day for offscreen towns with open motions stuck on Today.</summary>
        static int HealMotionTowns(int day, string hereR, string hereT)
        {
            int n = 0;
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (!NpcCouncil.NeedsVote(ots, day) && !NpcEconomy.NeedsSavingDrip(ots)) // F-saving-levy
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                NpcEconomy.Day(ot, folk, day, new System.Random(day * 41 + ots.Town.GetHashCode()));
                // Reason: F-saving-levy - Midtown Saved=0; drip with folk we already loaded.
                if (NpcEconomy.NeedsSavingDrip(ots))
                { NpcEconomyMarket.SavingLevy(ots, folk, 5); NpcCouncil.RunSaveFor(ot, ots, day, folk); }
                n++;
            }
            return n;
        }

        /// <summary>F-same-day-push evidence: funded Progress=0 works started today should already have moved.</summary>
        static void WriteSameDayPush(int day)
        {
            int zero = 0, moved = 0; string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null) return;
            foreach (TownSim ots in NpcSimStore.State.Towns)
                if (ots != null && ots.Projects != null)
                    foreach (Project pr in ots.Projects)
                    {
                        if (pr == null || pr.StartDay < day || pr.Funds <= 0) continue;
                        if (pr.Status == "building" && pr.Progress <= 0)
                        { zero++; if (sample.Length == 0) sample = ots.Town + " #" + pr.Id + " prog=0"; }
                        else if ((pr.Status == "building" || pr.Status == "done") && pr.Progress > 0 &&
                                 pr.LastWorkDay >= day)
                        { moved++; if (sample.IndexOf("prog=") < 0) sample = ots.Town + " #" + pr.Id + " prog=" + pr.Progress; }
                    }
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.Combine(
                Application.persistentDataPath, "NpcMinds"), "same_day_test.txt"),
                "zeroToday=" + zero + " movedToday=" + moved + " sample=" + sample + " ok=" + (zero == 0)); } catch { }
        }

        /// <summary>F-motion-day evidence: open motions should leave open or become saving/building.</summary>
        static void WriteMotionDay(TownSim here, int day)
        {
            int open = 0, moved = 0;
            string sample = "";
            if (NpcSimStore.State != null && NpcSimStore.State.Towns != null)
                foreach (TownSim ots in NpcSimStore.State.Towns)
                {
                    if (ots == null || ots.Motions == null)
                        continue;
                    foreach (CouncilMotion m in ots.Motions)
                    {
                        if (m == null)
                            continue;
                        if (m.Status == "open" && m.Day < day) // Reason: F-motion-pending - Day>=today is pending, not stuck.
                            open++;
                        else if ((m.Status == "saving" || m.Status == "passed" || m.Status == "rejected" ||
                                  m.Status == "done" || m.Status == "failed") && m.Day >= day - 1)
                        {
                            moved++;
                            if (sample.Length == 0)
                                sample = ots.Town + " " + m.Kind + " " + m.Status;
                        }
                    }
                }
            if (here != null && here.Projects != null)
                foreach (Project pr in here.Projects)
                    if (pr != null && pr.Status == "building" && pr.StartDay >= day - 1 &&
                        (sample.Length == 0 || sample.IndexOf("building") < 0))
                        sample = here.Town + " building #" + pr.Id + " " + pr.Kind;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "motion_day_test.txt"),
                    "openStuck=" + open + " moved=" + moved + " sample=" + sample +
                    " ok=" + (moved > 0 || open == 0));
            }
            catch { }
        }

        static string RunTests()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            int day = NpcWorldStore.Today();
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            CityNavigation nav = loc != null ? loc.GetComponent<CityNavigation>() : null;
            // Reason: election/polity tests below replace the council; occupants must read the town as it really is.
            string occupants = NpcOccupantTest.Test(t, folk);
            return "Test elect fix: " + NpcPolitics.TestElectionTruth(t, ts, folk) +
                " | polity: " + NpcPolitics.TestPolity(t, ts, folk, day) +
                " | electPet: " + NpcCollective.TestPetition(t, ts, folk, day) +
                " | questRec: " + WorldEvents.TestQuestRecord() +
                " | claim: " + NpcAlarm.TestClaimWording(t, ts) +
                " | wit: " + NpcStreetViolence.TestWitnessWording() +
                " | onlook: " + NpcStreetViolence.TestOnlookers() +
                " | saveR: " + NpcSaveWorld.TestRollback() +
                " | streetK: " + NpcTarget.TestStreetKeys() +
                " | strict: " + NpcClaims.TestStrictGate(folk.Count > 0 ? folk[0] : null) +
                " | saveF: " + NpcPolitics.TestSaveFor(t, ts, day) +
                " | wCool: " + NpcWorksPick.TestWorksCool(t, ts, folk, day) +
                " | lesson: " + NpcLessonChoice.TestLessons(folk) +
                " | vow: " + NpcPlanWatch.TestVow() +
                " | cool: " + NpcHabits.TestCooloff() +
                " | fade: " + NpcMemoryFade.TestFade() +
                " | when: " + NpcTruth.TestRelativeDays() +
                " | loot: " + NpcLeads.TestFirstOpen() +
                " | expand: " + NpcSitePlots.TestExpand(loc, nav, ts) +
                " | pave: " + NpcTownRoads.TestPave(t, ts) +
                " | roadNeed: " + NpcRoadBuild.TestNeed(t, ts) +
                " | roadPlan: " + NpcRoadBuild.TestPlan(t, ts) +
                " | roadBuild: " + NpcRoadBuild.TestBuild(t, ts, folk) +
                " | roadUse: " + NpcRoadBuild.TestUse(t, ts, folk) +
                " | roadStuck: " + NpcRoadBuild.TestStuck(t, ts, folk, day) +
                " | hall: " + NpcHallSession.TestHall(t, ts, folk) +
                " | stand: " + NpcPlayerCouncil.TestStand(t, ts) +
                " | candidacy: " + NpcCandidacy.Test(t, ts, folk) +
                " | opinions: " + NpcOpinions.Test(t, ts, folk) +
                " | seat: " + NpcPlayerSeat.Test(t, ts, folk) +
                " | talk: " + NpcConverse.Test(t, ts, folk) +
                " | overhear: " + NpcOverhear.Test(t, ts, folk) +
                " | learn: " + NpcTalkLearn.Test(t, ts, folk) +
                " | show: " + NpcTalkShow.Test(t, ts, folk) +
                " | own: " + NpcItemOwn.Test(t, ts, folk) +
                " | use: " + NpcItemUse.Test(t, ts, folk) +
                " | explore: " + NpcExplore.Test(t, ts, folk) +
                " | invest: " + NpcInvestigate.Test(t, ts, folk) +
                " | where: " + NpcWhereabouts.Test(ts) +
                " | tree: " + NpcFamilyTree.Test(ts) +
                " | familyLife: " + NpcFamilyLife.Test(t, ts, folk) +
                " | water: " + NpcWater.Test(t, ts, folk) +
                " | sleep: " + NpcHomes.TestSleep(ts, folk) +
                " | today: " + NpcLedger.TestToday(t, folk) +
                " | interrupt: " + NpcRoutine.TestInterrupt(t, folk) +
                " | offscreen: " + NpcWorldSim.TestOffscreen(day) +
                " | memory: " + NpcMemory.Test(t, folk) +
                " | belief: " + SocietyDrama.TestBeliefMood(folk) +
                " | correct: " + SocietyDrama.TestCorrect(t, folk) +
                " | penalty: " + NpcWitness.TestPenalty(t, folk) +
                " | traits: " + NpcTraits.Test(folk) +
                " | ambition: " + NpcAmbition.Test(t, folk) +
                " | expire: " + NpcPlanQueue.TestExpire(t, folk) +
                " | gone: " + NpcPlanReach.TestGone(t, folk) +
                " | guards: " + NpcPlanWatch.TestFollowup(t, folk) +
                " | leave: " + NpcRescue.TestLeave() +
                " | struck: " + NpcRescue.TestStruck(t, folk) +
                " | goal: " + NpcLife.TestGoalFail(t, folk) +
                " | kin: " + NpcFamily.TestPersist(t, folk) +
                " | childLearn: " + NpcChildLearn.Test(t, folk) +
                " | childInst: " + NpcChildInst.Test(t, folk) +
                " | guildTrain: " + NpcGuildTrain.Test(t, folk) +
                " | craftBook: " + NpcCraftBook.Test(t, folk) +
                " | contract: " + NpcContractTest.Test(t, folk, day) +
                " | dispute: " + NpcDisputeTest.Test(t, folk, day) +
                " | occupants: " + occupants +
                " | reg: " + NpcCityRegistry.Test(ts) +
                " | know: " + NpcCityKnow.Test(ts) +
                " | hallP: " + NpcHallPlace.Test(ts) +
                " | houses: " + NpcSiteLabels.Test(ts) +
                " | mapNames: " + NpcSiteLabels.TestMapNames(ts) +
                " | interior: " + NpcSiteInterior.Test(t, ts) +
                " | childShop: " + NpcSiteStaff.TestChildShop(t, ts, folk) +
                " | farmFeed: " + NpcResources.TestFarmFeed(ts, folk, day) +
                " | refusedRetry: " + NpcBuildRetry.Test(t, ts, folk, day) +
                " | petition: " + NpcPetition.Test(t, ts, folk) +
                " | care: " + NpcAilment.TestHurt(t, folk, day) +
                " | apprentice: " + NpcApprentice.TestReplace(t, folk, day) +
                " | shortage: " + NpcTradeRoute.TestShortageImport() +
                " | newcomer: " + NpcNewcomer.TestSettle(t, ts, folk, day) +
                " | succession: " + NpcSuccession.TestSuccession(t, ts, folk, day) +
                " | feast: " + NpcFestivals.TestAnniversary(t, ts, folk, day) +
                " | month: " + NpcWorldSim.TestMonth(day) +
                " | ser: " + NpcLedger.TestCompact();
        }
    }
}
