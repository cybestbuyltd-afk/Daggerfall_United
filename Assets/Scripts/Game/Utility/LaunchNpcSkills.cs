// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npcskills" with "-continue" or "-loadsave N" checks the NPC skill book and quits.

using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-npcskills" (together with "-continue" or "-loadsave N"). After the save is in, it runs the
    /// skill book's checks - people learn from their work, a level changes what work yields, new skills begin by
    /// doing, the urge to learn, invented skills, learning by talking - on a copy of the town, writes one
    /// "NPC skills" line per check to Player.log and "NpcMinds\skills_result.txt", and quits.
    /// Reason: the living game is never changed by a test, and nobody has to sit at the keyboard.
    /// </summary>
    public class LaunchNpcSkills : MonoBehaviour
    {
        public const string Switch = "-npcskills";
        /// <summary>"-npcsoak": instead of the checks, four weeks of the whole town simulation are lived on a copy of
        /// the town and it is counted what people learned by themselves ("NpcMinds/skills_soak.txt").</summary>
        public const string SoakSwitch = "-npcsoak";

        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch) && !SceneControl.HasLaunchArg(SoakSwitch))
                return;
            GameObject go = new GameObject("NPC Skills Check");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcSkills>();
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
            string result;
            bool soak = SceneControl.HasLaunchArg(SoakSwitch);
            if (!gps.CurrentLocation.Loaded)
                result = "Result: NOT RUN - the save does not stand in a town";
            else if (soak)
            {
                try
                {
                    result = NpcSkillSoak.Run(gps.CurrentRegionName, gps.CurrentLocation.Name, 4);
                }
                catch (System.Exception ex)
                {
                    result = "Result: FAILED with an error - " + ex;
                }
            }
            else
            {
                // Reason: the one real AI request (a new skill's name) takes seconds, and the checks run in one go on a
                // copy of the town - so the answer is fetched first and handed to them.
                string answer = null;
                NpcSkillAi.TestSend(NpcSkillTest.AiMessages(gps.CurrentRegionName, gps.CurrentLocation.Name), delegate (string text) { answer = text; });
                for (float t = 0; t < 60f && answer == null; t += Time.unscaledDeltaTime)
                    yield return null;
                NpcSkillTest.AiAnswer = answer ?? "error: no answer within a minute";
                // The second real request: the player explains bee keeping to someone; the reply is kept, not applied.
                NpcReply taught = null;
                bool replied = false;
                if (NpcSkillTest.AskTaught(gps.CurrentRegionName, gps.CurrentLocation.Name, delegate (NpcReply r) { taught = r; replied = true; }))
                    for (float t = 0; t < 90f && !replied; t += Time.unscaledDeltaTime)
                        yield return null;
                NpcSkillTest.TaughtReply = taught;
                // The third real request: the player asks someone for a lesson; the reply is kept, not applied.
                NpcReply lesson = null;
                bool answered = false;
                if (NpcSkillTest.AskLesson(gps.CurrentRegionName, gps.CurrentLocation.Name, delegate (NpcReply r) { lesson = r; answered = true; }))
                    for (float t = 0; t < 90f && !answered; t += Time.unscaledDeltaTime)
                        yield return null;
                NpcSkillTest.LessonReply = lesson;
                try
                {
                    result = NpcSkillTest.Run(gps.CurrentRegionName, gps.CurrentLocation.Name);
                }
                catch (System.Exception ex)
                {
                    result = "Result: FAILED with an error - " + ex;
                }
            }
            result = guard + "\n" + (written == -1 ? result : result.Replace("Result: ALL PASS", "Result: FAIL (the test window wrote a save)"));
            foreach (string line in result.Split('\n'))
                Debug.Log((soak ? "NPC soak: " : "NPC skills: ") + line);
            string folder = Path.Combine(Application.persistentDataPath, "NpcMinds");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, soak ? "skills_soak.txt" : "skills_result.txt"), result);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }
    }
}
