// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npcnewgame" with "-continue" proves that a new game has an NPC world of its own.

using System;
using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// One unattended run, started together with "-continue" (which loads the player's most recent save):
    ///  1. notes what the player's game holds;
    ///  2. starts a new character ("NewGameProof") the way the start menu does: its NPC world must be new, empty
    ///     and on day 1;
    ///  3. marks that new world (G) and saves the new game;
    ///  4. loads the player's save: its own world must be back as it was, without the mark;
    ///  5. loads the new game's save: its world, the mark and its day count must be back;
    ///  6. removes the test save and the test world's files.
    /// Reason: "every game has its own NPC data" can only be shown by really starting, saving and loading games.
    /// Every result is one "NPC new game" line in Player.log.
    /// </summary>
    public class LaunchNpcNewGame : MonoBehaviour
    {
        const string Hero = "NewGameProof";
        const string SaveName = "npc-newgame";
        const string Tags = "G";

        int loads;
        bool saved;
        bool started;
        bool begun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg("-npcnewgame"))
                return;
            UnattendedRun.Allow(SaveName);   // Reason: the one save this test writes and removes itself
            GameObject go = new GameObject("NPC New Game Proof");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcNewGame>();
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += OnLoad;
            SaveLoadManager.OnSave += OnSave;
            StartGameBehaviour.OnStartGame += OnStartGame;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= OnLoad;
            SaveLoadManager.OnSave -= OnSave;
            StartGameBehaviour.OnStartGame -= OnStartGame;
        }

        void OnSave(SaveData_v1 saveData)
        {
            saved = true;
        }

        void OnStartGame(object sender, EventArgs e)
        {
            begun = true;
        }

        void OnLoad(SaveData_v1 saveData)
        {
            loads++;
            if (started)
                return;
            started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return Settle();
            SaveLoadManager saves = GameManager.Instance.SaveLoadManager;
            string player = GameManager.Instance.PlayerEntity.Name;
            // Reason: with "-loadsave N" the game that was loaded need not be the most recent one - go back to that one
            int playerSave;
            if (!int.TryParse(SceneControl.LaunchArgValue("-loadsave"), out playerSave))
                playerSave = saves.FindMostRecentSave();
            string playerWorld = NpcProfileStore.WorldId ?? "";
            string before = Stable();
            Say("the player's game (" + player + "): " + NpcSaveProof.Summary());

            // 2. A new character, started the way the start menu's wizard does it
            StartGameBehaviour start = GameManager.Instance.StartGameBehaviour;
            CharacterDocument hero = new CharacterDocument();
            hero.name = Hero;
            // Reason: the wizard always writes a backstory; saving a character without one fails
            hero.backStory = new System.Collections.Generic.List<string> { "A traveller made for a test." };
            start.CharacterDocument = hero;
            start.StartMethod = StartGameBehaviour.StartMethods.NewCharacter;
            for (float t = 0; t < 90f && !begun; t += Time.unscaledDeltaTime)
                yield return null;
            yield return Settle();
            string newWorld = NpcProfileStore.WorldId ?? "";
            string notFresh = NpcSaveProof.NotFresh();
            bool clean = begun && notFresh.Length == 0 && newWorld.Length > 0 && newWorld != playerWorld && NpcSaveProof.Holds(Tags, "");
            Say("the new game (" + GameManager.Instance.PlayerEntity.Name + "): " + NpcSaveProof.Summary());
            Say("check 'a new game has a new, empty NPC world on day 1': " + (clean ? "PASS" : "FAIL - " + notFresh) +
                " - it is " + NpcDays.Full(NpcProfileStore.CurrentDay()));

            // 3. Mark it and save it
            NpcSaveProof.Mark("G");
            saves.Save(Hero, SaveName);
            for (float t = 0; t < 60f && !saved; t += Time.unscaledDeltaTime)
                yield return null;
            yield return new WaitForSecondsRealtime(1f);
            Say("the new game is saved=" + saved + ": " + NpcSaveProof.Report(Tags));

            // 4. Back to the player's own game
            int count = loads;
            saves.Load(playerSave);
            for (float t = 0; t < 120f && loads == count; t += Time.unscaledDeltaTime)
                yield return null;
            yield return Settle();
            string after = Stable();
            bool back = (NpcProfileStore.WorldId ?? "") == playerWorld && after == before && NpcSaveProof.Holds(Tags, "");
            Say("the player's game again: " + NpcSaveProof.Summary());
            Say("check 'the old game has its own data back, untouched by the new game': " + (back ? "PASS" : "FAIL") +
                " - before [" + before + "] after [" + after + "] " + NpcSaveProof.Report(Tags));

            // 5. And to the new game once more
            count = loads;
            if (saved)
                saves.Load(Hero, SaveName);
            for (float t = 0; saved && t < 120f && loads == count; t += Time.unscaledDeltaTime)
                yield return null;
            yield return Settle();
            bool kept = saved && loads > count && (NpcProfileStore.WorldId ?? "") == newWorld && NpcSaveProof.Holds(Tags, "G") && NpcDays.Today == 1;
            Say("the new game again: " + NpcSaveProof.Summary());
            Say("check 'the new game's save holds its own world, still on day 1': " + (kept ? "PASS" : "FAIL") + " - " +
                NpcSaveProof.Report(Tags));

            // 6. Leave nothing of the test behind
            int key = saves.FindSaveFolderByNames(Hero, SaveName);
            if (key >= 0)
                saves.DeleteSaveFolder(key);
            string[] files = NpcSaveProof.Files();
            NpcProfileStore.LeaveForLoad();
            int removed = 0;
            foreach (string file in files)
            {
                string folder = Path.GetDirectoryName(file);
                if (!Directory.Exists(folder))
                    continue;
                foreach (string own in Directory.GetFiles(folder, Hero + "*.json"))
                {
                    File.Delete(own);
                    removed++;
                }
            }
            Say("test save removed: " + (key >= 0) + ", test world files removed: " + removed +
                ". Result: " + (clean && back && kept ? "ALL PASS" : "FAILED"));
            Application.Quit();
        }

        /// <summary>What must be the same before and after: the world, its day and what the save itself keeps.</summary>
        static string Stable()
        {
            WorldState w = NpcWorldStore.World;
            int met = 0;
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p.TimesMet > 0)
                    met++;
            return "world=" + (NpcProfileStore.WorldId ?? "") + " day=" + NpcDays.Today + " met=" + met +
                   " chapters=" + w.Book.Count + " deeds=" + w.Deeds.Count + " done=" + w.QuestsDone + " failed=" + w.QuestsFailed;
        }

        void Say(string line)
        {
            Debug.Log("NPC new game: " + line);
        }

        /// <summary>Waits for the game to stand still, unpaused and with no window over the HUD.</summary>
        static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(5f);
            // Reason: a window that is not focused often pauses the game
            if (GameManager.HasInstance && GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();
        }
    }
}
