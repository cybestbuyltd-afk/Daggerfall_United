// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npcjournal" (with "-continue" or "-loadsave N") saves pictures of every spread of
//                  the NPC Minds journal and quits.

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
    /// Once the save is in, opens the journal and saves a picture of the Contents and of every chapter - its list,
    /// its first entries opened page by page, a link followed, a narrowed list and a search - to "UiShots" in the
    /// game's data folder ("journal-*.png"). Nothing is saved
    /// to the game or to the NPC world. Reason: the journal is a hand-drawn window; whether it reads well can only
    /// be judged by looking at it, and nobody has to play for that.
    /// </summary>
    public class LaunchNpcJournal : MonoBehaviour
    {
        public const string Switch = "-npcjournal";
        // With it the pictures are taken in a small window, where the book shows one page at a time
        public const string SmallSwitch = "-npcjournalsmall";

        // Entries opened per chapter (the first ones of its list)
        const int EntriesShown = 2;
        // Pages shot of each opened entry (long entries run over more)
        const int PagesShown = 6;

        // The window size the pictures are taken at
        static int wantWidth = 1600, wantHeight = 900;

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("NPC Journal Shots");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcJournal>();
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
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Shoot());
        }

        IEnumerator Shoot()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "journal-*.png"))
                File.Delete(old);

            yield return new WaitForSecondsRealtime(6f);
            // Reason: the test window is small; the journal is judged at a size close to a real screen
            if (SceneControl.HasLaunchArg(SmallSwitch))
            {
                wantWidth = 760;
                wantHeight = 640;
            }
            Screen.SetResolution(wantWidth, wantHeight, false);
            yield return new WaitForSecondsRealtime(1.5f);
            if (GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();

            NpcJournalWindow.Open();
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log("NPC journal shot: " + NpcProfileStore.PlayerName() + ", " + NpcDays.Full(NpcProfileStore.CurrentDay()) +
                      " - " + NpcJournalWindow.TestCounts());
            yield return Shot(folder, "journal-0-contents", NpcJournalWindow.TestShow(0, -1, -1));
            for (int chapter = 1; chapter < NpcJournalText.CatNames.Length; chapter++)
            {
                int all = NpcJournalWindow.TestAll(chapter);
                yield return Shot(folder, "journal-" + chapter + "-list", NpcJournalWindow.TestShow(chapter, all, -1));
                for (int row = 0; row < EntriesShown; row++)
                {
                    string shown = NpcJournalWindow.TestShow(chapter, all, row);
                    if (!shown.Contains(" entry='"))
                        break;
                    yield return Shot(folder, "journal-" + chapter + "-entry" + row, shown);
                    // The later pages of a long entry (the page count is known once it was drawn)
                    int pages = Mathf.Min(NpcJournalWindow.TestPages(), PagesShown);
                    for (int page = 1; page < pages; page++)
                        yield return Shot(folder, "journal-" + chapter + "-entry" + row + "-page" + (page + 1), NpcJournalWindow.TestPage(page));
                    if (row == 0)
                    {
                        // A line that names another entry opens it, and going back returns here
                        string followed = NpcJournalWindow.TestFollow();
                        if (followed.Length > 0)
                        {
                            yield return Shot(folder, "journal-" + chapter + "-entry0-link", "followed " + followed);
                            Debug.Log("NPC journal shot: back - " + NpcJournalWindow.TestBack());
                        }
                    }
                }
            }
            yield return Shot(folder, "journal-9-events-town-topic", NpcJournalWindow.TestNarrow(0, 2));
            yield return Shot(folder, "journal-9-search", NpcJournalWindow.TestSearch("bandits"));

            Debug.Log("NPC journal shot: pictures saved to " + folder);
            Application.Quit();
        }

        static IEnumerator Shot(string folder, string name, string shown)
        {
            // Reason: a page turn is animated; the picture is taken once the page lies flat
            // Reason: a window that was resized or maximised in the middle of a run (it happened) would give
            // pictures of another layout than the one under test - put it back, and say so in the log.
            if (Screen.width != wantWidth || Screen.height != wantHeight)
            {
                Debug.Log("NPC journal shot: the window became " + Screen.width + "x" + Screen.height + " (" + Screen.fullScreenMode + "), set back to " + wantWidth + "x" + wantHeight);
                Screen.SetResolution(wantWidth, wantHeight, false);
                yield return new WaitForSecondsRealtime(1f);
            }
            int frame = Time.frameCount;
            float began = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(0.9f);
            // Frames drawn while the spread was up: a journal that is slow to draw shows here
            float fps = (Time.frameCount - frame) / Mathf.Max(0.01f, Time.realtimeSinceStartup - began);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            Debug.Log("NPC journal shot: " + name + " - " + shown + " [" + fps.ToString("0") + " fps]");
            yield return new WaitForSecondsRealtime(0.4f);
        }
    }
}
