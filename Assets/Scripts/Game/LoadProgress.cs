// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:
// The bar on the start screen while a saved game is opening.

using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Loading bar drawn over the start screen. The fraction comes from the load itself.
    /// </summary>
    public static class LoadProgress
    {
        public static bool Active;
        public static float Value;
        public static string Caption = "Loading";

        static Texture2D pixel;
        static Texture2D saveBackdrop;
        static Texture2D playBackdrop;
        static bool backdropTried;
        static int loggedTenth = -1;
        static float hideAt;
        static int shots;
        static bool openingScene;
        static int lineIndex;
        static float lineAt;
        static float creepAt;

        static readonly string[] lines = new string[]
        {
            "Loading people",
            "Loading beast behaviours",
            "Waking guards who were not asleep",
            "Counting the chickens twice",
            "Assigning each rat an alley",
            "Asking the mud to stay put",
            "Loading the tavern's best lies",
            "Sharpening today's gossip",
            "Reminding the horses they work here",
            "Hiding the good loot",
            "Loading family arguments",
            "Posting guards on the right gate",
            "Unfolding the dungeon map",
            "Loading shop prices, already fixed",
            "Warming up the thunder",
            "Putting spiders back in the corners",
            "Loading the castle's memory",
            "Telling the dogs who is friendly",
            "Sorting graves by who still complains",
            "Loading rain, by request of the sky",
            "Checking that every door creaks",
            "Loading a mage argument",
            "Bribing the dark to wait outside",
            "Loading pilgrims and one honest man",
            "Teaching wolves about lunch",
            "Loading beast habits",
            "Polishing a statue that will not help",
            "Loading overheard sentences",
            "Asking the well what it saw",
            "Loading children who should be inside",
            "Setting the bats' evening route",
            "Loading old grudges",
            "Finding the cat who runs the fishery",
            "Loading armour with a past",
            "Telling the river its course",
            "Loading priests and poor decisions",
            "Waking the blacksmith's fire",
            "Loading the forest's bad ideas",
            "Counting arrows that will miss",
            "Loading neighbours who remember",
            "Lighting windows along the road",
            "Loading the guild's careful welcome",
            "Teaching skeletons to wait",
            "Loading soup and a spare key",
            "Asking the moon to look ominous",
            "Loading travellers who will not leave",
            "Dusting a throne nobody uses",
            "Loading the bridge's reputation",
            "Reminding the town of its name",
            "Loading one last rumour",
        };

        public static void Begin(string caption)
        {
            Active = true;
            openingScene = false;
            Value = 0.02f;
            Caption = string.IsNullOrEmpty(caption) ? "Loading" : caption;
            hideAt = 0f;
            loggedTenth = -1;
            shots = 0;
            lineIndex = 0;
            lineAt = 0f;
            creepAt = 0f;
            Note();
        }

        /// <summary>
        /// The Daggerfall United Play button. The painting and the bar stay up while the game scene opens.
        /// </summary>
        public static void OpenGameScene(MonoBehaviour host, int sceneIndex)
        {
            Begin("Opening the game");
            openingScene = true;
            if (host != null)
                host.StartCoroutine(OpenScene(sceneIndex));
        }

        static IEnumerator OpenScene(int sceneIndex)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneIndex);
            if (op == null)
            {
                Hide();
                yield break;
            }
            // Reason: Unity reports the scene as almost done at once. The bar stays low and walks up instead.
            op.allowSceneActivation = false;
            float shown = 0.04f;
            while (op.progress < 0.9f)
            {
                shown += 0.05f;
                if (shown > 0.4f)
                    shown = 0.4f;
                Set(shown, "Opening the game");
                openingScene = true;
                yield return null;
            }
            if (Value > 0.4f)
                Value = 0.4f;
            openingScene = true;
            op.allowSceneActivation = true;
            yield return null;
        }

        /// <summary>
        /// The intro video or the game menu is about to show. The Play screen leaves first.
        /// </summary>
        public static void DismissOpening()
        {
            if (!openingScene)
                return;
            openingScene = false;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager saves = null;
            if (GameManager.Instance != null)
                saves = GameManager.Instance.SaveLoadManager;
            if (saves != null && saves.LoadInProgress)
                return;
            Hide();
        }

        /// <summary>
        /// The game scene's own menu is up. The Play screen leaves unless a save is already loading.
        /// </summary>
        public static void ReleaseOpening()
        {
            DismissOpening();
        }

        public static void Set(float value, string caption)
        {
            if (!Active)
            {
                Active = true;
                Value = 0f;
                hideAt = 0f;
                loggedTenth = -1;
            }
            if (!string.IsNullOrEmpty(caption))
                Caption = caption;
            if (value > Value)
                Value = value > 1f ? 1f : value;
            Note();
        }

        // Reason: the town ring is built first. The ground past it is the rest of the wait.
        public static void Terrain(int done, int total)
        {
            if (total < 1)
                return;
            float frac = (float)done / (float)total;
            Set(0.42f + 0.26f * frac, "Building the town");
        }

        public static void Farther(int done, int total)
        {
            if (total < 1)
                return;
            float frac = (float)done / (float)total;
            Set(0.70f + 0.26f * frac, "Laying the ground");
        }

        public static void Finish()
        {
            if (!Active)
                return;
            Value = 1f;
            Caption = "Ready";
            hideAt = Time.realtimeSinceStartup + 0.45f;
            Note();
            Debug.Log("Loading bar: ready");
        }

        public static void Hide()
        {
            Active = false;
            openingScene = false;
            hideAt = 0f;
        }

        static void Note()
        {
            int tenth = (int)(Value * 10f);
            if (tenth == loggedTenth)
                return;
            loggedTenth = tenth;
            int percent = (int)(Value * 100f);
            if (percent > 100)
                percent = 100;
            Debug.Log(string.Format("Loading bar: {0}% {1}", percent, Caption));
        }

        static void EnsureBackdrop()
        {
            if (backdropTried)
                return;
            backdropTried = true;
            saveBackdrop = Resources.Load<Texture2D>("LoadingScreen");
            playBackdrop = Resources.Load<Texture2D>("LoadingPlay");
        }

        static string NextLine()
        {
            if (lines.Length == 0)
                return "Loading";
            if (lineAt <= 0f || Time.realtimeSinceStartup >= lineAt)
            {
                if (lineAt > 0f)
                    lineIndex = (lineIndex + 1) % lines.Length;
                lineAt = Time.realtimeSinceStartup + 0.7f;
                Debug.Log("Loading line: " + lines[lineIndex]);
            }
            return lines[lineIndex];
        }

        public static void Paint()
        {
            if (!Active)
                return;
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;
            if (hideAt > 0f && Time.realtimeSinceStartup >= hideAt)
            {
                Active = false;
                return;
            }

            if (pixel == null)
            {
                pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                pixel.SetPixel(0, 0, Color.white);
                pixel.Apply();
                pixel.hideFlags = HideFlags.HideAndDontSave;
            }

            float w = Screen.width;
            float h = Screen.height;

            // Reason: Play uses the night road. A save uses the rainy gate. They are not the same picture.
            EnsureBackdrop();
            Texture2D picture = openingScene ? playBackdrop : saveBackdrop;
            if (openingScene && Time.realtimeSinceStartup >= creepAt && Value < 0.88f)
            {
                Value += 0.04f;
                creepAt = Time.realtimeSinceStartup + 0.45f;
            }
            string line = NextLine();
            if (picture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(0f, 0f, w, h), picture, ScaleMode.ScaleAndCrop);
            }
            else
            {
                GUI.color = new Color(0.04f, 0.03f, 0.02f, 1f);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), pixel);
            }

            GUI.color = Color.white;
            float fill = Mathf.Clamp01(Value);
            // Reason: the bar is drawn with the same brass frame and serif lettering as the rest of the game's windows.
            LoadProgressArt.Draw(w, h, line, fill);

            // Reason: a -loadsave test keeps a picture of the loading screen. A real play does not.
            if (SceneControl.HasLaunchArg("-loadsave") &&
                (shots == 0 || (shots == 1 && fill >= 0.55f) || (shots == 2 && fill >= 0.85f)))
            {
                shots++;
                string path = @"C:\Users\cybes\DAGGERFALL\tools\_lw\shots\loadingbar" + shots + ".png";
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("Loading bar: shot " + path);
            }
        }
    }
}
