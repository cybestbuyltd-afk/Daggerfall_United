// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npclife" with "-loadsave N" checks how townspeople are born, grow up, age and die.
//                  Add "-builthouse" and the family of the street checks lives in a house the town built.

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
    /// Started with "-npclife" (together with "-loadsave N" or "-continue"). After the save is in, it runs the checks
    /// of a whole life - a birth makes a person, a child comes of age, the old and the sick can die, a person keeps
    /// one body - on a copy of the town, writes one "NPC life" line per check to Player.log and
    /// "NpcMinds\life_result.txt", and quits.
    /// Reason: the living game is never changed by a test, and nobody has to sit at the keyboard.
    /// </summary>
    public class LaunchNpcLife : MonoBehaviour
    {
        public const string Switch = "-npclife";

        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("NPC Life Check");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcLife>();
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

            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string result;
            if (!gps.CurrentLocation.Loaded)
                result = "Result: NOT RUN - the save does not stand in a town";
            else
            {
                try
                {
                    result = NpcLifeTest.Run(gps.CurrentRegionName, gps.CurrentLocation.Name);
                }
                catch (System.Exception ex)
                {
                    result = "Result: FAILED with an error - " + ex;
                }
            }
            // Reason: the second part needs the world itself - bodies in the street take some frames to appear.
            if (gps.CurrentLocation.Loaded && result.Contains("Result: "))
            {
                string live;
                if (GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                    live = "the checks in the street and in the house were NOT RUN - the save stands indoors\nResult: NOT RUN";
                else
                {
                    string shots = Path.Combine(Application.persistentDataPath, "UiShots");
                    Directory.CreateDirectory(shots);
                    NpcChordSandbox.Begin();
                    NpcLifeLive.BuiltHouse = SceneControl.HasLaunchArg("-builthouse");
                    if (NpcLifeLive.Setup(gps.CurrentRegionName, gps.CurrentLocation.Name))
                    {
                        yield return new WaitForSecondsRealtime(6f);
                        NpcLifeLive.CheckOut();
                        viewHome = GameManager.Instance.MainCamera.transform.localPosition;
                        lookAt = NpcLifeLive.PlayAt();
                        lookFrom = NpcLifeLive.PlayFrom();
                        if (lookAt != Vector3.zero)
                        {
                            yield return new WaitForSecondsRealtime(1f);
                            yield return new WaitForEndOfFrame();
                            ScreenCapture.CaptureScreenshot(Path.Combine(shots, "life-children.png"));
                            yield return new WaitForSecondsRealtime(0.6f);
                        }
                        lookAt = Vector3.zero;
                        GameManager.Instance.MainCamera.transform.localPosition = viewHome;
                        NpcLifeLive.SendHome();
                        yield return new WaitForSecondsRealtime(5f);
                        NpcLifeLive.CheckIn();
                    }
                    // Reason: the children above were made for the check - one the town itself has is looked for too.
                    if (NpcLifeBorn.Go())
                    {
                        yield return new WaitForSecondsRealtime(6f);
                        NpcLifeBorn.Check();
                        viewHome = GameManager.Instance.MainCamera.transform.localPosition;
                        lookAt = NpcLifeBorn.At();
                        lookFrom = NpcLifeBorn.ViewFrom();
                        if (lookAt != Vector3.zero && lookFrom != Vector3.zero)
                        {
                            yield return new WaitForSecondsRealtime(1f);
                            yield return new WaitForEndOfFrame();
                            ScreenCapture.CaptureScreenshot(Path.Combine(shots, "life-townchild.png"));
                            yield return new WaitForSecondsRealtime(0.6f);
                        }
                        lookAt = Vector3.zero;
                        GameManager.Instance.MainCamera.transform.localPosition = viewHome;
                        NpcLifeBorn.Back();
                        yield return new WaitForSecondsRealtime(3f);
                    }
                    NpcLifeLive.Bodies();
                    yield return new WaitForSecondsRealtime(1.5f);
                    yield return new WaitForEndOfFrame();
                    NpcLifeLive.Fighters();
                    ScreenCapture.CaptureScreenshot(Path.Combine(shots, "life-fighters.png"));
                    yield return new WaitForSecondsRealtime(0.6f);
                    // Reason: the same children are followed home - the house is entered by its own door.
                    if (NpcLifeIndoor.Enter())
                    {
                        for (int i = 0; i < 16; i++)
                        {
                            NpcLifeIndoor.Hold();
                            yield return new WaitForSecondsRealtime(0.5f);
                        }
                        NpcLifeIndoor.Check();
                        // Reason: the door and the people standing in the house are asked while still inside.
                        NpcLifePresence.Check();
                        Vector3 girlAt = NpcLifeIndoor.LookAt();
                        if (girlAt != Vector3.zero)
                        {
                            viewHome = GameManager.Instance.MainCamera.transform.localPosition;
                            lookFrom = GameManager.Instance.MainCamera.transform.position;
                            lookAt = girlAt;
                            yield return new WaitForSecondsRealtime(1f);
                            yield return new WaitForEndOfFrame();
                            ScreenCapture.CaptureScreenshot(Path.Combine(shots, "life-home.png"));
                            yield return new WaitForSecondsRealtime(0.6f);
                            lookAt = Vector3.zero;
                            GameManager.Instance.MainCamera.transform.localPosition = viewHome;
                        }
                        // Reason: the picture of a person not seen yet is read from the town's layout - checked against
                        // the people the game really puts up in the nearest building that has some.
                        if (NpcLifeIndoor.Leave())
                        {
                            yield return new WaitForSecondsRealtime(4f);
                            if (NpcLifeIndoor.EnterPeopled())
                            {
                                yield return new WaitForSecondsRealtime(4f);
                                NpcLifeIndoor.CheckLayout();
                            }
                        }
                    }
                    // Reason: a house whose plan a built house borrowed keeps its own door, name and family.
                    if (NpcLifeIndoor.Leave())
                        yield return new WaitForSecondsRealtime(4f);
                    if (NpcLifeLender.Enter())
                    {
                        yield return new WaitForSecondsRealtime(5f);
                        NpcLifeLender.Check();
                    }
                    // Reason: a built house is its family's own - the town never hands it out as an empty house.
                    NpcLifeBuiltHome.Check();
                    // Reason: the name on a house is the name of the household living in it now.
                    NpcLifeHouseName.Check();
                    // Reason: a house nobody is left in is let by the town - no councillor is moved into it.
                    NpcLifeVacant.Check();
                    // Reason: the family of a finished house that does not stand yet is not made homeless day by day.
                    NpcLifeUnshown.Check();
                    // Reason: the home a partner shares is the house they live in (also a built one), wed or not.
                    NpcLifeSharedHome.Check();
                    // Reason: somebody who is at home is found - and marked - at the house they live in. The mark
                    // needs the town's doors, so this one is asked from the street.
                    if (NpcLifeIndoor.Leave())
                        yield return new WaitForSecondsRealtime(4f);
                    NpcLifeFound.Check();
                    // Reason: somebody who is at work is found at the shop or hall they work in, built or not.
                    NpcLifeWork.Check();
                    // Reason: one copied plan is not one household, a house has one door rule, and a night at home
                    // is a region as well as a town.
                    NpcLifeRoof.Check();
                    // Reason: the children the game itself places in houses are townspeople from the first visit -
                    // known to the town, in their house at the hours of home and out of it at the hour of play.
                    NpcLifePlaced.CheckKnown();
                    if (NpcLifePlaced.Enter())
                    {
                        yield return new WaitForSecondsRealtime(4f);
                        NpcLifePlaced.AtHome();
                        yield return new WaitForSecondsRealtime(3f);
                        NpcLifePlaced.BackIn();
                        if (NpcLifeIndoor.Leave())
                            yield return new WaitForSecondsRealtime(3f);
                    }
                    // Reason: a grown person of a house with no shop, hall or employer is at home in the working
                    // day - the day they were sent "to work" with nowhere to be shown, every house stood empty.
                    if (NpcLifeKeepsHouse.Enter())
                    {
                        yield return new WaitForSecondsRealtime(4f);
                        NpcLifeKeepsHouse.Check();
                        if (NpcLifeIndoor.Leave())
                            yield return new WaitForSecondsRealtime(3f);
                    }
                    live = NpcLifeLive.Result();
                    NpcChordSandbox.End();
                }
                // Reason: a part that did not run is not a pass - the last line says so instead of a bare "ALL PASS".
                bool skipped = live.Contains("NOT RUN");
                bool allPass = result.Contains("Result: ALL PASS") && (live.Contains("Result: ALL PASS") || live.Contains("Result: NOT RUN"));
                result = result.Replace("Result: ", "On the copy of the town: ") + "\n" + live.Replace("Result: ", "In the world: ") +
                         "\nResult: " + (!allPass ? "FAILED - see the lines above" : skipped ? "ALL PASS for the checks that ran - part was NOT RUN, see the lines above" : "ALL PASS");
            }
            foreach (string line in result.Split('\n'))
                Debug.Log("NPC life: " + line);
            string folder = Path.Combine(Application.persistentDataPath, "NpcMinds");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "life_result.txt"), result);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        // Reason: the view only turns from mouse input, which an unattended window never gets; for the picture of
        // the children the camera is pointed at them.
        Vector3 lookAt = Vector3.zero, lookFrom = Vector3.zero;
        Vector3 viewHome;

        void LateUpdate()
        {
            if (lookAt == Vector3.zero || !GameManager.HasInstance || !GameManager.Instance.MainCamera)
                return;
            // Reason: a wall can stand between the player and the children; the picture is taken from the street before
            // their door. The camera hangs on the player and is put back by the game's own look code the next frame.
            Transform view = GameManager.Instance.MainCamera.transform;
            view.position = lookFrom;
            view.LookAt(lookAt);
        }
    }
}
