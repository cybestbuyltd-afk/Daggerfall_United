// Test help: "-aheadshot" with "-loadsave N" gives the nearest town without people its people while the player is
// still away, then goes there and reads whether arriving made anybody a second time.
// It changes the town data: run it only through tools\run_dry_test.ps1. No save is written.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchAheadShot : MonoBehaviour
    {
        public const string Switch = "-aheadshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Towns Ahead Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchAheadShot>();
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

        static int Children(List<NpcProfile> folk)
        {
            int n = 0;
            foreach (NpcProfile p in folk)
                if (p != null && NpcLifeStage.IsChild(p))
                    n++;
            return n;
        }

        static int Married(List<NpcProfile> folk)
        {
            int n = 0;
            foreach (NpcProfile p in folk)
                if (p != null && !string.IsNullOrEmpty(p.Spouse))
                    n++;
            return n;
        }

        IEnumerator Run()
        {
            GameManager game = null;
            for (int i = 0; i < 90; i++)
            {
                game = GameManager.Instance;
                if (game != null && game.IsPlayingGame() && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                    break;
                yield return new WaitForSecondsRealtime(1f);
            }
            yield return new WaitForSecondsRealtime(4f);
            if (game == null || game.PlayerGPS == null)
            {
                Debug.Log("Towns ahead result: no game");
                Application.Quit();
                yield break;
            }
            var at = game.PlayerGPS.CurrentMapPixel;
            Debug.Log("Towns ahead plan: from " + game.PlayerGPS.CurrentLocation.Name + " " + NpcTownAhead.Test());
            List<NpcWorldMap.Town> open = NpcTownAhead.Plan(at.X, at.Y);
            if (open.Count == 0)
            {
                Debug.Log("Towns ahead result: every near town already has its people");
                Application.Quit();
                yield break;
            }
            // Every near town, as the game does over the next seconds of play.
            int total = 0, slowest = 0;
            foreach (NpcWorldMap.Town t in open)
            {
                total += NpcTownAhead.People(t.Region, t.Name);
                if (NpcTownAhead.LastMs > slowest)
                    slowest = NpcTownAhead.LastMs;
            }
            NpcWorldMap.Town first = open[0];
            List<NpcProfile> folk = NpcProfileStore.AllInTown(first.Region, first.Name);
            int before = folk.Count;
            string sample = "";
            for (int i = 0; i < folk.Count && i < 4; i++)
                sample += (i > 0 ? "; " : "") + folk[i].Name + " (" + folk[i].Occupation + ", " + folk[i].Home + ")";
            Debug.Log("Towns ahead made: towns=" + open.Count + " people=" + total + " slowest=" + slowest + "ms; " + first.Name +
                      " people=" + before + " children=" + Children(folk) + " married=" + Married(folk) + " sample=" + sample);
            int again = NpcTownAhead.People(first.Region, first.Name);
            Debug.Log("Towns ahead second look: new=" + again + " left to do=" + NpcTownAhead.Plan(at.X, at.Y).Count);
            // A day away from the player: the town lives like any other far town.
            string day = "";
            try { NpcWorldSim.Daily(NpcWorldStore.Today() + 1); day = "ok"; }
            catch (System.Exception ex) { day = "error " + ex.Message; }
            Debug.Log("Towns ahead a day away: " + day + " people in " + first.Name + "=" + NpcProfileStore.AllInTown(first.Region, first.Name).Count);
            int afterDay = NpcProfileStore.AllInTown(first.Region, first.Name).Count;
            // Now arrive: the arrival census must find everybody already known.
            game.StreamingWorld.TeleportToCoordinates(first.X, first.Y, StreamingWorld.RepositionMethods.RandomStartMarker);
            yield return new WaitForSecondsRealtime(30f);
            string where = game.PlayerGPS.HasCurrentLocation ? game.PlayerGPS.CurrentLocation.Name : "no location";
            NpcHouseholds.ResetDay();
            NpcHouseholds.HealOnce(null);
            int after = NpcProfileStore.AllInTown(first.Region, first.Name).Count;
            Debug.Log("Towns ahead result: arrived at=" + where + " people before=" + afterDay + " after=" + after +
                      " arrival made grown=" + NpcTownCensus.LastNew + " children=" + NpcTownChildren.LastNew +
                      " grown placed=" + NpcTownCensus.LastPlaced + " children placed=" + NpcTownChildren.LastPlaced);
            Application.Quit();
        }
    }
}
