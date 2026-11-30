// NPC Minds - living-society regression chord: the list of acceptance tests (split from NpcSocietyChord, 500-line cap).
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
    public static partial class NpcSocietyChord
    {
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
                " | localHelp: " + NpcQuestLocal.Test(t, ts, folk, day) +
                " | sweep: " + NpcTruthSweep.Test(folk) +
                " | month: " + NpcWorldSim.TestMonth(day) +
                " | ser: " + NpcLedger.TestCompact();
        }
    }
}
