// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npctalk" with "-continue" or "-loadsave N" checks that talk is grounded and quits.

using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-npctalk" (together with "-continue" or "-loadsave N"). After the save is in, the player is
    /// walked into real buildings of the town; three grown people found there - one glad to help, one on their
    /// guard, one at work - are asked "Describe the area." and then "I'm looking for the way out." through the
    /// brain a real talk uses. Every reply is read against the room's real things, the real door and the family on
    /// record. One "NPC talk" line per check goes to Player.log and "NpcMinds\talk_result.txt"; then the game quits.
    /// Reason: the living game is never changed by a test (copy of the town, no save), and nobody has to sit at
    /// the keyboard.
    /// </summary>
    public class LaunchNpcTalk : MonoBehaviour
    {
        public const string Switch = "-npctalk";

        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("NPC Talk Check");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcTalk>();
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += OnLoad;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= OnLoad;
        }

        void OnLoad(SaveData_v1 saveData)
        {
            if (started)
                return;
            started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // Reason: the town's people and buildings come in over the first seconds after a load
            yield return new WaitForSecondsRealtime(12f);
            if (GameManager.HasInstance && GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(3f);

            // Reason: a test window must never write a player's save, whatever reaches its keyboard. Ask for a save
            // the way the save menu does and see that nothing was written.
            const string probe = "test-run-guard";
            SaveLoadManager saves = SaveLoadManager.Instance;
            string who = GameManager.Instance.PlayerEntity.Name;
            saves.Save(who, probe);
            yield return new WaitForSecondsRealtime(2f);
            saves.EnumerateSaves();
            int written = saves.FindSaveFolderByNames(who, probe);
            string guard = "check 'a test window never writes a save': " + (written == -1 ? "PASS" : "FAIL") +
                           " - a save named '" + probe + "' was asked for as the save menu does; written=" + (written != -1);
            if (written != -1)
            {
                UnattendedRun.Allow(probe);
                saves.DeleteSaveFolder(written);
            }

            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            string result;
            if (!gps.CurrentLocation.Loaded)
                result = "Result: NOT RUN - the save does not stand in a town";
            else
            {
                NpcChordSandbox.Begin();
                NpcTalkCheck.Start(gps.CurrentRegionName, gps.CurrentLocation.Name);
                // Reason: a save made indoors starts in a room - the people there are asked first, then the street.
                var needs = new List<string> { NpcTalkCheck.Open, NpcTalkCheck.Wary, NpcTalkCheck.BusyWork };
                bool error = false;
                if (pee.IsPlayerInsideBuilding)
                {
                    IEnumerator here = Room(needs, NpcSiteDoors.IsResidence(pee.BuildingDiscoveryData.buildingKey));
                    while (Step(here, ref error))
                        yield return here.Current;
                    if (NpcTalkCheck.Leave())
                        yield return new WaitForSecondsRealtime(6f);
                }
                bool town = false;
                try
                {
                    NpcTalkCheck.Town();
                    town = NpcTalkCheck.Setup();
                }
                catch (System.Exception ex)
                {
                    error = true;
                    Debug.LogError("NPC talk: " + ex);
                }
                int entered = 0;
                for (int i = 0; town && !error && i < NpcTalkCheck.Stops && needs.Count > 0 && entered < NpcTalkCheck.MaxStops; i++)
                {
                    bool house = NpcTalkCheck.StopIsHouse(i);
                    // Reason: the open and the wary one are residents asked about their own house; the busy one is at a workplace.
                    bool wanted = house ? needs.Contains(NpcTalkCheck.Open) || needs.Contains(NpcTalkCheck.Wary) : needs.Contains(NpcTalkCheck.BusyWork);
                    if (!wanted || !NpcTalkCheck.Enter(i))
                        continue;
                    entered++;
                    yield return new WaitForSecondsRealtime(5f);
                    IEnumerator room = Room(needs, house);
                    while (Step(room, ref error))
                        yield return room.Current;
                    if (NpcTalkCheck.Leave())
                        yield return new WaitForSecondsRealtime(4f);
                }
                foreach (string left in needs)
                    NpcTalkCheck.Skip(null, "nobody was found to be the '" + left + "' one in the " + entered + " buildings entered");
                result = error ? NpcTalkCheck.Result() + "\nResult: FAILED with an error - see Player.log" : NpcTalkCheck.Result();
                NpcChordSandbox.End();
            }
            result = guard + "\n" + (written == -1 ? result : result.Replace("Result: ALL PASS", "Result: FAIL (the test window wrote a save)"));
            foreach (string line in result.Split('\n'))
                Debug.Log("NPC talk: " + line);
            string folder = Path.Combine(Application.persistentDataPath, "NpcMinds");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "talk_result.txt"), result);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        /// <summary>One step of a part of the run; an error in it ends that part and is told at the end.</summary>
        static bool Step(IEnumerator part, ref bool error)
        {
            try
            {
                return part.MoveNext();
            }
            catch (System.Exception ex)
            {
                error = true;
                Debug.LogError("NPC talk: " + ex);
                return false;
            }
        }

        /// <summary>The people standing in the building the player is in: each one still needed is asked the two questions.</summary>
        IEnumerator Room(List<string> needs, bool house)
        {
            foreach (NpcProfile p in NpcTalkCheck.PeopleHere())
            {
                // Reason: a resident is asked about their own house; somebody at a counter is asked while at work.
                List<string> fits = needs.FindAll(x => house ? x != NpcTalkCheck.BusyWork : x == NpcTalkCheck.BusyWork);
                if (fits.Count == 0)
                    yield break;
                NpcTalkCheck.Stand(p);
                yield return new WaitForSecondsRealtime(1f);
                string now = NpcTalkCheck.MannerNow(p);
                bool forced = !fits.Contains(now);
                string manner = forced ? fits[0] : now;
                if (forced)
                    NpcTalkCheck.Force(p, manner);
                NpcTalkCheck.Prompt(p, manner, forced);

                NpcReply first = null, second = null;
                bool got = false;
                if (!NpcTalkCheck.Ask(p, NpcTalkCheck.AskArea, delegate (NpcReply r) { first = r; got = true; }))
                {
                    NpcTalkCheck.Skip(p, "the AI is off, has no key, or is busy");
                    yield break;
                }
                for (float t = 0; t < 90f && !got; t += Time.unscaledDeltaTime)
                    yield return null;
                NpcTalkCheck.Note(p, NpcTalkCheck.AskArea, first);
                got = false;
                // Reason: the line is free again a moment after the answer is handed over.
                yield return new WaitForSecondsRealtime(1f);
                if (first != null && NpcTalkCheck.Ask(p, NpcTalkCheck.AskOut, delegate (NpcReply r) { second = r; got = true; }))
                    for (float t = 0; t < 90f && !got; t += Time.unscaledDeltaTime)
                        yield return null;
                NpcTalkCheck.Judge(p, manner, first, second);
                // The third question is the one that used to bring the same line about a family from everybody.
                NpcReply third = null;
                NpcTalkCheck.Note(p, NpcTalkCheck.AskOut, second);
                got = false;
                yield return new WaitForSecondsRealtime(1f);
                if (second != null && NpcTalkCheck.Ask(p, NpcTalkCheck.AskSelf, delegate (NpcReply r) { third = r; got = true; }))
                    for (float t = 0; t < 90f && !got; t += Time.unscaledDeltaTime)
                        yield return null;
                NpcTalkCheck.JudgeSelf(p, third);
                needs.Remove(manner);
                yield return new WaitForSecondsRealtime(1f);
            }
        }
    }
}
