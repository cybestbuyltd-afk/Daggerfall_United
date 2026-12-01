// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npcproof1/2/3" with "-continue" prove that the NPC world follows the game save.

using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Three unattended runs, each started together with "-continue" (which loads the most recent save):
    ///  -npcproof1  marks the NPC world (A), saves the game as "npc-proof", marks again without saving (B), loads the
    ///              save in the same session (only A may remain), marks once more (C) and quits without saving.
    ///  -npcproof2  after the restart "-continue" loads "npc-proof": only A may remain. The test save is then deleted.
    ///  -npcproof3  the most recent save is the player's own again: none of the marks may be there.
    /// Reason: NPC memories that outlive an unsaved game can only be shown by really saving, quitting and loading.
    /// Every result is one "NPC proof" line in Player.log.
    /// </summary>
    public class LaunchNpcProof : MonoBehaviour
    {
        const string SaveName = "npc-proof";
        const string Tags = "A,B,C";

        int stage;
        int loads;
        bool saved;
        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            int stage = SceneControl.HasLaunchArg("-npcproof1") ? 1 :
                        SceneControl.HasLaunchArg("-npcproof2") ? 2 :
                        SceneControl.HasLaunchArg("-npcproof3") ? 3 : 0;
            if (stage == 0)
                return;
            UnattendedRun.Allow(SaveName);   // Reason: the one save this test writes and removes itself
            GameObject go = new GameObject("NPC Proof");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcProof>().stage = stage;
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += OnLoad;
            SaveLoadManager.OnSave += OnSave;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= OnLoad;
            SaveLoadManager.OnSave -= OnSave;
        }

        void OnSave(SaveData_v1 saveData)
        {
            saved = true;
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
            string who = GameManager.Instance.PlayerEntity.Name;
            Say("loaded for " + who + ": " + NpcSaveProof.Report(Tags));

            if (stage == 1)
            {
                Say("check 'a save with no NPC state starts clean': " + Verdict(""));
                NpcSaveProof.Mark("A");
                saves.Save(who, SaveName);
                for (float t = 0; t < 60f && !saved; t += Time.unscaledDeltaTime)
                    yield return null;
                yield return new WaitForSecondsRealtime(1f);
                Say("saved=" + saved + ": " + NpcSaveProof.Report(Tags));

                NpcSaveProof.Mark("B");
                Say("played on without saving: " + NpcSaveProof.Report(Tags));

                int before = loads;
                saves.Load(who, SaveName);
                for (float t = 0; t < 90f && loads == before; t += Time.unscaledDeltaTime)
                    yield return null;
                yield return Settle();
                Say("check 'loading the save in the same session keeps A and loses B': " + Verdict("A"));

                NpcSaveProof.Mark("C");
                Say("played on without saving, quitting now: " + NpcSaveProof.Report(Tags));
            }
            else if (stage == 2)
            {
                Say("check 'after a restart the save keeps A and loses B and C': " + Verdict("A"));
                int key = saves.FindSaveFolderByNames(who, SaveName);
                if (key >= 0)
                    saves.DeleteSaveFolder(key);
                Say("test save removed: " + (key >= 0));
            }
            else
                Say("check 'the player's own save knows none of it': " + Verdict(""));

            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        static string Verdict(string want)
        {
            return (NpcSaveProof.Holds(Tags, want) ? "PASS" : "FAIL") + " - " + NpcSaveProof.Report(Tags);
        }

        void Say(string line)
        {
            Debug.Log("NPC proof " + stage + ": " + line);
        }

        /// <summary>Waits for the loaded game to stand still, unpaused and with no window over the HUD.</summary>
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
