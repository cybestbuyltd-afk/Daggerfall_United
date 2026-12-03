// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-guildshot" (with "-loadsave N") walks into the Fighters Guild of the town, writes what
//                  each officer knows of their post, talks to the quest giver and asks for work, and checks that the
//                  game's own quest offer opens over the talk and that accepting it starts a real quest.

using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Reason: a guild's quest giver spoke of made-up tasks and did not know the player was a member. This run reads
    /// the facts each officer is given and takes one real contract through the talk.
    /// </summary>
    public class LaunchGuildShot : MonoBehaviour
    {
        public const string Switch = "-guildshot";
        static readonly MethodInfo Press = typeof(DaggerfallMessageBox).GetMethod("RaiseOnButtonClickEvent", BindingFlags.NonPublic | BindingFlags.Instance);

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Guild Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchGuildShot>();
        }

        void OnEnable() { SaveLoadManager.OnLoad += OnLoad; }
        void OnDisable() { SaveLoadManager.OnLoad -= OnLoad; }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "guild-*.png"))
                File.Delete(old);
            yield return new WaitForSecondsRealtime(14f);
            Screen.SetResolution(1600, 900, false);
            if (GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            GuildManager guilds = GameManager.Instance.GuildManager;

            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            bool entered = false;
            if (loc != null)
                foreach (DaggerfallStaticDoors doors in loc.GetComponentsInChildren<DaggerfallStaticDoors>(true))
                {
                    if (entered || doors == null || doors.Doors == null)
                        continue;
                    foreach (StaticDoor door in doors.Doors)
                    {
                        if (door.doorType != DoorTypes.Building)
                            continue;
                        gps.DiscoverBuilding(door.buildingKey);
                        PlayerGPS.DiscoveredBuilding found;
                        if (!gps.GetDiscoveredBuilding(door.buildingKey, out found) || found.buildingType != DFLocation.BuildingTypes.GuildHall ||
                            guilds.GetGuildGroup(found.factionID) != FactionFile.GuildGroups.FightersGuild)
                            continue;
                        PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                        pee.BuildingDiscoveryData = found;
                        pee.IsPlayerInsideTavern = false;
                        pee.IsPlayerInsideResidence = false;
                        pee.TransitionInterior(doors.transform, door, true, false);
                        entered = true;
                        break;
                    }
                }
            if (!entered)
            {
                Debug.Log("Guild shot: FAIL - no Fighters Guild door in " + gps.CurrentLocation.Name);
                Application.Quit();
                yield break;
            }
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && FindObjectsOfType<StaticNPC>().Length == 0)
                yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(4f);

            StaticNPC giver = null;
            string facts = "";
            string smith = "";
            foreach (StaticNPC npc in FindObjectsOfType<StaticNPC>())
            {
                if (npc == null || !npc.gameObject.activeInHierarchy)
                    continue;
                Debug.Log("Guild shot: " + npc.DisplayName + " faction " + npc.Data.factionID + " - " + NpcOfficeTalk.TestBlock(npc));
                if (facts.Length == 0)
                    facts = NpcOfficeFacts.Test();
                if (npc.Data.factionID == (int)GuildNpcServices.FG_Quests)
                    giver = npc;
                if (npc.Data.factionID == (int)GuildNpcServices.FG_Repair)
                    smith = npc.DisplayName;
            }
            Debug.Log("Guild shot: in this building - " + facts);
            IGuild fg = guilds.GetGuild(FactionFile.GuildGroups.FightersGuild);
            Debug.Log("Guild shot: the player is " + (fg.IsMember() ? "a member, rank " + fg.Rank : "not a member") + " of the Fighters Guild; running quests " +
                      QuestMachine.Instance.GetAllActiveQuests().Length);
            if (giver == null)
            {
                Debug.Log("Guild shot: FAIL - no quest giver stands in this hall");
                Application.Quit();
                yield break;
            }

            // Reason: the game may also have picked this person for a townsman's errand, which it offers before any talk.
            GameManager.Instance.TalkManager.RemoveNpcQuestor(giver.Data.nameSeed);
            bool classic = NpcMindsConfig.Settings.ClassicTalk;
            NpcMindsConfig.Settings.ClassicTalk = false;
            QuestMachine.Instance.LastNPCClicked = giver;
            GameManager.Instance.TalkManager.TalkToStaticNPC(giver, false);
            yield return new WaitForSecondsRealtime(3f);
            yield return WaitAnswer();
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            Debug.Log("Guild shot: talking to " + (p == null ? "nobody" : p.Name + " - role [" + p.Role + "] office [" + p.Office + "]") + " - greeting: " + NpcTalkScreen.TestSpeech());
            yield return Shot(folder, "guild-1-greeting", ui);

            TalkWindowBridge.Say("Do you know who I am to this guild? And what is your own work in this hall?");
            yield return WaitAnswer();
            Debug.Log("Guild shot: asked who they are - " + NpcTalkScreen.TestSpeech());

            // Reason: a hall-mate was sent to "House2" while standing in the same room (user, Dec 2).
            if (smith.Length > 0)
            {
                TalkWindowBridge.Say("Where can I find " + smith + "?");
                yield return WaitAnswer();
                Debug.Log("Guild shot: asked where the smith is - " + NpcTalkScreen.TestSpeech());
            }

            if (!fg.IsMember())
            {
                TalkWindowBridge.Say("I want to join the Fighters Guild.");
                yield return WaitAnswer();
                Debug.Log("Guild shot: asked to join - " + NpcTalkScreen.TestSpeech());
                yield return new WaitForSecondsRealtime(4f);
                yield return Shot(folder, "guild-2-join", ui);
                yield return Answer(ui, true, "join");
                yield return Answer(ui, true, "welcome");
                fg = guilds.GetGuild(FactionFile.GuildGroups.FightersGuild);
                Debug.Log("Guild shot: after joining the player is " + (fg.IsMember() ? "a member, rank " + fg.Rank : "not a member"));
            }

            Debug.Log("Guild shot: known to the hall - " + NpcOfficeFacts.Test());
            TalkWindowBridge.Say("Which guilds have I joined, and what is my rank?");
            yield return WaitAnswer();
            Debug.Log("Guild shot: asked their standing - " + NpcTalkScreen.TestSpeech());

            int before = QuestMachine.Instance.GetAllActiveQuests().Length;
            TalkWindowBridge.Say("I am ready for work. Give me a contract from the guild.");
            yield return WaitAnswer();
            Debug.Log("Guild shot: asked for work - " + NpcTalkScreen.TestSpeech());
            yield return new WaitForSecondsRealtime(4f);
            yield return Shot(folder, "guild-3-offer", ui);
            yield return Answer(ui, true, "offer");
            yield return Shot(folder, "guild-4-accepted", ui);
            yield return Answer(ui, true, "accepted");
            yield return new WaitForSecondsRealtime(1.5f);
            int after = QuestMachine.Instance.GetAllActiveQuests().Length;
            Debug.Log("Guild shot: running quests " + before + " -> " + after + "; top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") +
                      "; the giver's tasks now: " + NpcOfficeTalk.TestBlock(giver));
            if (p != null && p.Memories.Count > 0)
                Debug.Log("Guild shot: their last memory - " + p.Memories[p.Memories.Count - 1]);
            yield return Shot(folder, "guild-5-back-in-talk", ui);

            TalkWindowBridge.Say("Tell me again: what exactly is the task you just gave me?");
            yield return WaitAnswer();
            Debug.Log("Guild shot: asked about the task - " + NpcTalkScreen.TestSpeech());
            yield return new WaitForSecondsRealtime(3f);
            Debug.Log("Guild shot: after a question only - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") + ", " + ui.WindowCount + " open");

            // A report on the running task is the quest's own business: the click is given and the talk ends
            TalkWindowBridge.Say("I am back to report on the task you gave me. What do I get for it?");
            yield return WaitAnswer();
            Debug.Log("Guild shot: reported - " + NpcTalkScreen.TestSpeech());
            yield return new WaitForSecondsRealtime(7f);
            Debug.Log("Guild shot: after the report - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") + ", " + ui.WindowCount + " open, last clicked " +
                      (QuestMachine.Instance.LastNPCClicked != null ? QuestMachine.Instance.LastNPCClicked.DisplayName : "nobody"));
            for (int n = 0; n < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); n++)
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(1.5f);

            // Another officer of the same hall: their one service is the game's own page too
            StaticNPC trainer = null;
            foreach (StaticNPC npc in FindObjectsOfType<StaticNPC>())
                if (npc != null && npc.gameObject.activeInHierarchy && npc.Data.factionID == (int)GuildNpcServices.FG_Training)
                    trainer = npc;
            if (trainer != null)
            {
                GameManager.Instance.TalkManager.RemoveNpcQuestor(trainer.Data.nameSeed);
                QuestMachine.Instance.LastNPCClicked = trainer;
                GameManager.Instance.TalkManager.TalkToStaticNPC(trainer, false);
                yield return new WaitForSecondsRealtime(3f);
                yield return WaitAnswer();
                Debug.Log("Guild shot: the trainer greets - " + NpcTalkScreen.TestSpeech());
                TalkWindowBridge.Say("Do you have a contract for me?");
                yield return WaitAnswer();
                Debug.Log("Guild shot: the trainer asked for a contract - " + NpcTalkScreen.TestSpeech());
                yield return new WaitForSecondsRealtime(3f);
                TalkWindowBridge.Say("I want to train with you now. Show me what you teach.");
                yield return WaitAnswer();
                Debug.Log("Guild shot: asked to train - " + NpcTalkScreen.TestSpeech());
                yield return new WaitForSecondsRealtime(4f);
                yield return Shot(folder, "guild-6-training", ui);
            }
            Debug.Log("Guild shot: at the end - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") + ", " + ui.WindowCount + " open");
            NpcMindsConfig.Settings.ClassicTalk = classic;
            Application.Quit();
        }

        /// <summary>Answers the game's box on top as a player would: yes or no on a question, a click on a notice.</summary>
        static IEnumerator Answer(UserInterfaceManager ui, bool yes, string what)
        {
            yield return new WaitForSecondsRealtime(1f);
            DaggerfallMessageBox box = ui.TopWindow as DaggerfallMessageBox;
            if (box == null)
            {
                Debug.Log("Guild shot: no game box for [" + what + "] - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none"));
                yield break;
            }
            bool question = box.GetDefaultButton() != null || !box.ClickAnywhereToClose;
            Debug.Log("Guild shot: the game's box for [" + what + "] is open (" + (question ? "a question" : "a notice") + "), behind it: " +
                      (box.PreviousWindow != null ? box.PreviousWindow.GetType().Name : "nothing"));
            if (question && Press != null)
                Press.Invoke(box, new object[] { box, yes ? DaggerfallMessageBox.MessageBoxButtons.Yes : DaggerfallMessageBox.MessageBoxButtons.No });
            else
                box.CloseWindow();
            yield return new WaitForSecondsRealtime(1f);
        }

        static IEnumerator WaitAnswer()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            float from = Time.realtimeSinceStartup;
            while (NpcBrain.Busy && Time.realtimeSinceStartup - from < 40f)
                yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
        }

        static IEnumerator Shot(string folder, string name, UserInterfaceManager ui)
        {
            yield return new WaitForSecondsRealtime(0.9f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            Debug.Log("Guild shot: " + name + " - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") + ", " + ui.WindowCount + " open");
            yield return new WaitForSecondsRealtime(0.4f);
        }
    }
}
