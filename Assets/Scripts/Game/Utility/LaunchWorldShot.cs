// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-worldshot" on the command line saves pictures of the world after a save is loaded
//                  (use with "-continue") and quits.

using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-worldshot" (together with "-continue", which loads the most recent save). Once the save is
    /// in, it saves pictures of the view to "UiShots" in the game's data folder: level, looking up and looking
    /// straight up, each with the classic painted sky and with the live sky, then quits. Nothing is saved to the
    /// settings. Reason: the sky can be checked in the real game, on a monitor, without anyone playing.
    /// </summary>
    public class LaunchWorldShot : MonoBehaviour
    {
        public const string Switch = "-worldshot";

        // Degrees the view is tilted up for each picture
        static readonly int[] tilts = { 0, 25, 60 };

        bool loaded;
        float lookUp = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("World Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchWorldShot>();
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

            // The world, its textures and the sky need a moment after the load
            yield return new WaitForSecondsRealtime(8f);

            bool saved = DaggerfallUnity.Settings.LiveSky;
            for (int pass = 0; pass < 2; pass++)
            {
                bool live = pass == 1;
                DaggerfallUnity.Settings.LiveSky = live;
                for (int i = 0; i < tilts.Length; i++)
                {
                    lookUp = tilts[i];
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return new WaitForEndOfFrame();
                    string name = string.Format("world-{0}-up{1}.png", live ? "live" : "classic", tilts[i]);
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, name));
                    yield return new WaitForSecondsRealtime(0.6f);
                }
            }
            // Reason: the switch was only flipped for the pictures; the player's own choice must stay
            DaggerfallUnity.Settings.LiveSky = saved;
            lookUp = -1;

            Debug.Log("World shot: pictures saved to " + folder);
            Application.Quit();
        }

        // Reason: the game only turns the view from mouse input, which an unattended window never gets
        void LateUpdate()
        {
            if (lookUp < 0 || !GameManager.HasInstance || !GameManager.Instance.MainCamera)
                return;
            Transform view = GameManager.Instance.MainCamera.transform;
            Vector3 angles = view.localEulerAngles;
            view.localEulerAngles = new Vector3(-lookUp, angles.y, angles.z);
        }
    }
}
