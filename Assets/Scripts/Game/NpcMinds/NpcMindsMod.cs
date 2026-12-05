// NPC Minds - entry: AI conversation inside the vanilla talk window (SPEAK FREELY tab, in-window typing, G key),
// G on the map opens the talk window for the NPC you face, F10 opens settings
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public class NpcMindsMod : MonoBehaviour
    {
        public static NpcMindsMod Instance { get; private set; }

        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            var go = new GameObject(initParams.Mod.Title);
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NpcMindsMod>();
            NpcBrain.NewSessionTag();
            NpcMindsConfig.Load();
            NpcStoreTidy.Run();
            HookModSettings(initParams.Mod);
            WorldEvents.Hook();
            NpcPartnerLife.Hook();
            NpcLooks.Hook();
            NpcSiteLabels.Hook();
            NpcEmptyHomeDoor.Hook();
            NpcFighterTalk.Hook();
            NpcTalkKeys.Hook();
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnStartLoad += saveData =>
            {
                ResetSession();
                NpcSharedHome.OnLoad();
                // Reason: a save made before world ids uses the character's name only; a newer save names its own world.
                NpcProfileStore.LeaveForLoad();
            };
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnNewGame += () =>
            {
                ResetSession();
                NpcProfileStore.SetWorld(System.Guid.NewGuid().ToString("N").Substring(0, 8));
            };
            // Reason: a new character (or an imported classic save) has its name and clock only now; its NPC world
            // is new and empty, and this day is its day one.
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnStartGame += (sender, e) => NpcDays.Begin();
            initParams.Mod.SaveDataInterface = new NpcSaveSlot();
            // Reason: the VR build has no reference to this mod, so it reports its push-to-talk button by message.
            initParams.Mod.MessageReceiver = (message, data, callBack) =>
            {
                if (message == "PushToTalk" && data is bool)
                    NpcListen.SetHeld((bool)data);
            };
            initParams.Mod.IsReady = true;
            Debug.Log("NPC Minds ready. " + NpcMindsConfig.Settings.TalkKey + " = talk, hold " + NpcModSettings.VoiceKey + " = speak, " +
                      NpcMindsConfig.Settings.SettingsKey + " = settings. Files: " + NpcMindsConfig.Directory);
        }

        /// <summary>Forgets everything tied to the game that was running: a load or a new game replaces it.</summary>
        static void ResetSession()
        {
            // Reason: replies still on the wire answer a world the load replaced; they must never be applied.
            LlmClient.Invalidate();
            NpcBrain.Free();
            NpcLongMemory.Reset();
            NpcSkillCheck.Reset();
            NpcLooks.Reset();
            NpcHerbChoice.Reset();
            VanillaAnswers.Reset();
            NpcGreeting.Reset();
            NpcBrain.NewSessionTag();
            NpcCompanion.ResetAlly();
            NpcReactions.Reset();
            NpcApproach.Reset();
            NpcPartnerBody.Reset(); NpcChildPlay.Reset();
            NpcStreetChatter.Reset();
            NpcRoomTalk.Reset(); NpcTownAhead.Reset();
            NpcScenes.Reset();
            NpcNemesis.Reset();
            NpcPlanChoice.Reset();
            NpcCrisis.Clear();
            NpcLetters.Reset();
            NpcMonsterTalk.Reset();
            NpcStoryBook.Reset();
            NpcAlerts.Reset();
            NpcPlanParty.Clear();
            NpcPlanErrand.Clear();
            NpcWaypoint.Clear();
            NpcPlanner.Reset();
            NpcPlayerTask.Reset();
            NpcSurroundings.Reset();
            NpcRescue.Clear();
            NpcStreetViolence.Reset();
            NpcAlarm.Reset();
            NpcPlanTrack.Reset();
            NpcPlanOutcome.Reset();
            NpcWorldPlaces.Reset();
            NpcRealWorld.Reset();
            NpcPlanAct.Reset();
            NpcPeopleFinder.Reset();
            NpcSightings.Reset();
            NpcLeads.Reset();
            NpcCaptives.Reset();
            NpcHandover.Reset(); NpcSelfCorrect.Reset();
            NpcShop.Reset();
            NpcPlanFetch.Reset();
            NpcPlanOffer.Reset();
            NpcAttackNotice.Reset();
            NpcPlanBring.Reset();
            NpcPlanTalk.Reset();
            NpcGoods.Reset();
            NpcHeld.Reset();
            TownTalk.Reset();
            NpcTrail.Clear();
            if (Instance != null)
                Instance.lastSimDay = -1;
        }

        void OnGUI()
        {
            if (GameManager.HasInstance && DaggerfallUI.Instance != null && DaggerfallUI.UIManager != null)
            {
                NpcWaypoint.Draw();
                NpcPlanTrack.Draw();
            }
        }

        void Update()
        {
            if (!GameManager.HasInstance || DaggerfallUI.Instance == null || DaggerfallUI.UIManager == null)
                return;
            NpcJournalActions.Tick();
            try { NpcSiteMap.Tick(); }
            catch (System.Exception ex) { Debug.LogWarning("NPC Minds map: " + ex.Message); }
            // #region agent log
            NpcJournalActions.DbgMapTick();
            // #endregion

            NpcMindsSettings s = NpcMindsConfig.Settings;
            KeyCode talkKey = NpcMindsConfig.ParseKey(s.TalkKey, KeyCode.G);

            WorldEvents.Tick();
            TalkWindowBridge.Tick(talkKey);
            NpcTalkKeys.Hook();
            // Reason: registering once all mods have started, and again when play begins, keeps our journal on the journal key.
            bool inGame = GameManager.Instance.StateManager.CurrentState == StateManager.StateTypes.Game;
            if (journalRegistered == 0 || (journalRegistered == 1 && inGame))
            {
                journalRegistered = inGame ? 2 : 1;
                NpcJournalWindow.Register();
            }
            if (GameManager.Instance.PlayerEntity == null)
                return;
            // Reason: while a save loads, the clock and place are still the old ones; acting now would end outings and dates.
            if (DaggerfallWorkshop.Game.Serialization.SaveLoadManager.Instance != null &&
                DaggerfallWorkshop.Game.Serialization.SaveLoadManager.Instance.LoadInProgress)
                return;
            // Reason: J is read before the day's work, and while the HUD is up even if the state machine is still on UI.
            // A slow tick used to swallow the key, and a stuck window hid the journal after a talk.
            var topNow = DaggerfallUI.UIManager.TopWindow;
            if ((topNow == null || topNow is DaggerfallHUD) && Input.GetKeyDown(NpcMindsConfig.ParseKey(s.JournalKey, KeyCode.J)))
            {
                NpcTownJournal.Open();
                return;
            }
            if (!inGame)
                return;
            // #region agent log
            NpcTestWarp.Tick();
            // #endregion
            NpcReward.CheckOnce();
            NpcPlayerTask.CatchUp();
            if (cleanRequested)
            {
                cleanRequested = false;
                CleanMemory();
                NpcHud.Say("NPC Minds: everyone has forgotten " + NpcProfileStore.PlayerName() + ". Clean start.", 6f);
            }
            SimulateOnNewDay();
            if (ticks == null)
                ticks = new System.Action[]
                {
                    WorldPresence.Tick, NpcCompanion.Tick, NpcReactions.Tick, NpcSurroundings.Tick, NpcLooks.Tick, NpcSightings.Tick,
                    NpcEmptyHomeDoor.Tick,
                    NpcLeads.Tick, NpcRescue.Tick, TownTalk.Tick, NpcFamilyLife.Tick, NpcPartnerBody.Tick, NpcChildPlay.Tick, NpcPlan.Tick, NpcApproach.Tick,
                    NpcStreetChatter.Tick, NpcRoomTalk.Tick, NpcTownAhead.Tick, NpcTalkShow.Tick, NpcScenes.Tick, NpcNemesis.Tick, NpcCrisis.Tick, NpcLetters.Tick, NpcRenown.Tick,
                    NpcMorale.Tick, NpcAlerts.Tick, NpcStoryBook.Tick, NpcPlanTrack.Tick, NpcJobs.Tick, NpcWaypoint.Tick,
                    NpcPlanOutcome.Tick, NpcAttackNotice.Tick, NpcStreetPaths.Tick, NpcStreetViolence.Tick, SlowTick,
                };
            // Reason: one system that throws must not stop the others, nor the talk / journal / settings keys below.
            for (int i = 0; i < ticks.Length; i++)
            {
                try { if (NpcTickCost.On) NpcTickCost.Run(ticks, i); else ticks[i](); }
                catch (System.Exception ex)
                {
                    if (tickErrors.Add(i))
                        Debug.LogWarning("NPC Minds " + ticks[i].Method.DeclaringType.Name + "." + ticks[i].Method.Name + ": " + ex);
                }
            }

            var top = DaggerfallUI.UIManager.TopWindow;
            bool onHud = top == null || top is DaggerfallHUD;
            if (!onHud)
                return;

            // Reason: a player who never set the mod up (no key, AI on) would only get offline replies without knowing why.
            if (!setupPrompted && s.AiEnabled && !NpcMindsConfig.HasKey)
            {
                if (hudSince < 0f)
                    hudSince = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - hudSince >= 3f)
                {
                    setupPrompted = true;
                    NpcHud.Say("NPC Minds is not set up yet: copy your AI key, then click 'Paste key from clipboard'. " +
                                            "No key? Set 'AI replies' to OFF to play offline.", 10f);
                    DaggerfallUI.UIManager.PushWindow(new NpcMindsSettingsWindow(DaggerfallUI.UIManager));
                    return;
                }
            }

            // Reason: Ctrl+Alt+F10 is the homes-settle test; plain F10 still opens settings.
            bool modKey = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                          Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (!modKey && Input.GetKeyDown(NpcMindsConfig.ParseKey(s.SettingsKey, KeyCode.F10)))
            {
                DaggerfallUI.UIManager.PushWindow(new NpcMindsSettingsWindow(DaggerfallUI.UIManager));
                return;
            }

            if (Input.GetKeyDown(talkKey))
                OpenTalkWithFaced(s.TalkKey);
            else if (NpcListen.KeyDown)
                OpenTalkWithFaced(NpcModSettings.VoiceKey.ToString());
        }

        static System.Action[] ticks;
        static int journalRegistered;                     // 0 not yet, 1 at start, 2 again once play began
        static readonly System.Collections.Generic.HashSet<int> tickErrors = new System.Collections.Generic.HashSet<int>();

        static void SlowTick()
        {
            if (Time.realtimeSinceStartup < nextRescueCheck)
                return;
            nextRescueCheck = Time.realtimeSinceStartup + 2.5f;
            // Reason: standstill freeze/unfreeze - time each SlowTick piece so Player.log names the offender.
            long mark = SlowMs();
            NpcCaptives.Tick(); long captives = SlowMs() - mark; mark = SlowMs();
            NpcSharedHome.Check(); long home = SlowMs() - mark; mark = SlowMs();
            NpcDates.Check(); long dates = SlowMs() - mark; mark = SlowMs();
            NpcTownJournal.Seed(); long journal = SlowMs() - mark; mark = SlowMs();
            NpcSaga.Tick(); long saga = SlowMs() - mark; mark = SlowMs();
            DailyChecks(); long daily = SlowMs() - mark; mark = SlowMs();
            NpcAgentTick.Tick(); long agent = SlowMs() - mark; mark = SlowMs();
            NpcDayLife.Tick(); long dayLife = SlowMs() - mark; mark = SlowMs();
            NpcSitePlots.HealUnset(); long heal = SlowMs() - mark; mark = SlowMs();
            NpcSites.Tick(); long sites = SlowMs() - mark; mark = SlowMs();
            // Reason: one dirty store per SlowTick (round-robin). Skip when heal/sites already heavy so
            // a 300ms serialize does not stack on the same freeze (throttle clocks stay put).
            long save = 0;
            int turn = saveTurn++ % 4;
            long preSave = captives + home + dates + journal + saga + daily + agent + dayLife + heal + sites;
            if (preSave < 20)
            {
                if (turn == 0) { NpcWorldStore.SaveIfDirty(); save = SlowMs() - mark; }
                else if (turn == 1) { NpcHabits.SaveIfDirty(); save = SlowMs() - mark; }
                else if (turn == 2) { NpcSimStore.SaveIfDirty(); save = SlowMs() - mark; }
                else { NpcProfileStore.SaveIfDirty(); save = SlowMs() - mark; }
            }
            long total = captives + home + dates + journal + saga + daily + agent + dayLife + heal + sites + save;
            if (total >= 25)
                Debug.LogWarning("NPC Minds SlowTick hitch " + total + " ms captives=" + captives + " home=" + home +
                                 " dates=" + dates + " journal=" + journal + " saga=" + saga + " daily=" + daily +
                                 " agent=" + agent + " dayLife=" + dayLife + " heal=" + heal + " sites=" + sites +
                                 " save=" + save + " saveTurn=" + turn);
        }

        static int saveTurn;

        static readonly System.Diagnostics.Stopwatch slowClock = System.Diagnostics.Stopwatch.StartNew();
        static long SlowMs() { return slowClock.ElapsedMilliseconds; }

        static bool cleanRequested;
        static bool setupPrompted;
        static float hudSince = -1f;
        static float nextRescueCheck;

        /// <summary>Wipes this character's NPC data (profiles and world) after backing it up. Used by F10 and mod settings.</summary>
        public static void CleanMemory()
        {
            NpcSession.End();
            NpcCompanion.ResetAlly();
            NpcReactions.Reset();
            NpcApproach.Reset();
            NpcPartnerBody.Reset(); NpcChildPlay.Reset();
            NpcStreetChatter.Reset();
            NpcRoomTalk.Reset(); NpcTownAhead.Reset();
            NpcScenes.Reset();
            NpcNemesis.Reset();
            NpcPlanChoice.Reset();
            NpcCrisis.Clear();
            NpcLetters.Reset();
            NpcMonsterTalk.Reset();
            NpcStoryBook.Reset();
            NpcAlerts.Reset();
            NpcPlanParty.Clear();
            NpcPlanErrand.Clear();
            NpcProfileStore.ForgetAll();
            NpcWorldStore.ForgetAll();
            NpcHabits.ForgetAll();
            NpcSimStore.ForgetAll();
            NpcDayLife.Reset();
            NpcSites.Clear();
            NpcStreetPaths.ReleaseAll();
        }

        /// <summary>
        /// The "Clean memory" box in the game's mod settings (pause menu or MODS screen).
        /// Reason: a character must be loaded to know whose memory to wipe, so the wipe waits for game play.
        /// </summary>
        static void HookModSettings(Mod m)
        {
            // Reason: the start screen's MODS menu saves without calling the mod, so Hook also reads them once now.
            NpcModSettings.Hook(m, () => cleanRequested = true);
        }

        int lastSimDay = -1;
        string lastSimTown;

        /// <summary>Once per game day for this character, wherever they are: overdue promises and far-away lovers' feelings.</summary>
        static void DailyChecks()
        {
            WorldState w = NpcWorldStore.World;
            int today = NpcProfileStore.CurrentDay();
            if (w.LastDailyDay == today)
                return;
            w.LastDailyDay = today;
            try
            {
                NpcLongMemory.Daily(today);
                // Reason: CONNECT §23 — LifeState.Vows overdue without a deed become broken.
                NpcVow.Daily(today);
                NpcFeelings.DailyBonded(today);
                NpcMystery.Daily(today);
                NpcRival.Daily(today);
                NpcLetters.Daily(today);
                NpcInvest.Daily(today);
                NpcStoryBook.Daily(today);
                NpcFalseWitness.Daily(today);
                NpcSaveSlot.FreeStray();
                NpcMigration.Travel();
                NpcTrips.Daily();
                NpcWorldSim.Daily(today);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds daily checks: " + ex.Message);
            }
            // Reason: daily travel/trips/catch-up already MarkDirty; forced Save was a Profiles hitch on day roll.
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>The town you stand in lives on day by day, even if you never talk to anyone.</summary>
        void SimulateOnNewDay()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded || GameManager.IsGamePaused)
                return;
            int day = NpcProfileStore.CurrentDay();
            string town = gps.CurrentLocation.Name;
            if (day == lastSimDay && town == lastSimTown)
                return;
            lastSimDay = day;
            lastSimTown = town;
            try
            {
                NpcTownJournal.Arrive(gps.CurrentRegionName, town);
                NpcStoryLog.Arrived(gps.CurrentRegionName, town);
                SocietySim.Simulate(gps.CurrentRegionName, town);
                NpcHelp.Hint();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds society: " + ex.Message);
            }
        }

        /// <summary>Opens the vanilla talk window for the NPC in front of the player.</summary>
        static void OpenTalkWithFaced(string keyName)
        {
            NpcTarget target = NpcTarget.FindFaced();
            if (target == null)
            {
                if (NpcMonsterTalk.TryTalk())
                    return;
                NpcHud.Say("Face someone nearby and press " + keyName + " to talk.");
                return;
            }
            TalkManager tm = GameManager.Instance.TalkManager;
            NpcGreeting.ClearRejection();
            TalkWindowBridge.RequestAiMode();
            if (target.Mobile != null)
                tm.TalkToMobileNPC(target.Mobile);
            else if (target.Static != null)
                tm.TalkToStaticNPC(target.Static);
        }
    }
}
