// Test help: "-livingdayshot" with "-loadsave N" lives forty-five town days of the Living World packs in the loaded
// town (factions, war, the rival agent, the company, night crimes) and logs what the town recorded.
// This changes the town's stores: run it only through tools\run_dry_test.ps1, which puts the stores back after.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchLivingDayShot : MonoBehaviour
    {
        public const string Switch = "-livingdayshot";
        const int Days = 6;

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Living Day Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchLivingDayShot>();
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
            GameManager game = null;
            for (int i = 0; i < 90; i++)
            {
                game = GameManager.Instance;
                if (game != null && game.IsPlayingGame() && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                    break;
                yield return new WaitForSecondsRealtime(1f);
            }
            yield return new WaitForSecondsRealtime(8f);
            if (game == null || game.PlayerGPS == null || !game.PlayerGPS.HasCurrentLocation)
            {
                Debug.Log("Living Day: no town.");
                Application.Quit();
                yield break;
            }
            string region = game.PlayerGPS.CurrentRegionName, town = game.PlayerGPS.CurrentLocation.Name;
            TownState t = NpcWorldStore.Town(region, town);
            TownSim ts = NpcSimStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            int gold = 0;
            foreach (NpcProfile p in folk)
                gold += p.Gold;
            Debug.Log("Living Day: " + town + ", " + folk.Count + " people, " + gold + " gold among them, war asked: " + LivingPolitics.TestDeclare(region));
            int from = t.Journal.Count, today = NpcWorldStore.Today();
            for (int d = today + 1; d <= today + Days; d++)
            {
                NpcLivingDay.Run(t, ts, folk, d);
                // Reason: the town's own day brings home those whose time away is up; here only the packs' day runs.
                foreach (NpcProfile p in folk)
                    if (p.Status == "away" && p.StatusUntilDay >= 0 && p.StatusUntilDay <= d)
                        NpcExpedition.Resolve(p, t, folk, new System.Random(d * 31 + p.Key.GetHashCode()), new EventBudget(3));
                    else if (p.Status == "injured" && p.StatusUntilDay <= d)
                        p.Status = "home";
                for (int i = from; i < t.Journal.Count; i++)
                    Debug.Log("Living Day +" + (d - today) + ": " + t.Journal[i]);
                from = t.Journal.Count;
            }
            int after = 0, dead = 0;
            foreach (NpcProfile p in folk)
            {
                after += p.Gold;
                if (p.Status == "dead")
                    dead++;
            }
            foreach (string line in NpcLivingProof.Run(t, ts, folk, today + Days + 1))
                Debug.Log("Living Proof: " + line);
            Debug.Log("Living Day end: gold " + gold + " -> " + after + ", dead " + dead + " | " + NpcCompany.Test(region, town));
            Debug.Log("Living Day end: " + NpcNightCrime.Test(region, town));
            Debug.Log("Living Day end: " + NpcHeroVisit.Test(region, town));
            Debug.Log("Living Day end: " + NpcWarTime.Test(region, town));
            Application.Quit();
        }
    }
}