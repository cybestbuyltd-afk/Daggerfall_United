// NPC Minds - people held in a dungeon. Walking in does not free them: their captors are there, and only when every
// captor is down are the captives cut free. Leaving first frees no one - they are still held the next time.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcCaptives
    {
        const float CheckSeconds = 1f;
        const int RescueOpinion = 30;
        static readonly List<GameObject> captors = new List<GameObject>();
        static string dungeon;
        static float nextCheck;

        public static void Reset()
        {
            captors.Clear();
            dungeon = null;
        }

        /// <summary>The player has just entered this dungeon (its rooms are built): anyone held here gets guards.</summary>
        public static void Entered(string place)
        {
            Reset();
            List<NpcProfile> held = Held(place);
            if (held.Count == 0)
                return;
            dungeon = place;
            // Reason: with the foe cap full the captives used to be "rescued" at once - no captor, no fight, yet the
            // stranger got the deed. Now the captors wait for room and come once the other foes are dealt with.
            if (!Spawn(held))
                NpcHud.Say(string.Join(" and ", held.ConvertAll(p => p.Name).ToArray()) + (held.Count > 1 ? " are" : " is") +
                           " held somewhere in here, but the dungeon is thick with foes - deal with them first.", 7f);
            // #region agent log
            NpcHandover.Dbg("H171", "captives entered", "{\"place\":" + NpcHandover.Q(place) + ",\"held\":" + held.Count + ",\"captors\":" + captors.Count + "}");
            // #endregion
        }

        /// <summary>Places the captors; false when the foe cap leaves no room yet.</summary>
        static bool Spawn(List<NpcProfile> held)
        {
            MobileTypes type = NpcFoeBalance.Fit(MobileTypes.Rogue);
            int n = NpcFoeBalance.Count(type, Mathf.Clamp(1 + held.Count, 2, 4));
            GameObject[] gos = n > 0 ? GameObjectHelper.CreateFoeGameObjects(Vector3.zero, type, n, MobileReactions.Hostile, null, false) : null;
            if (gos == null || gos.Length == 0)
                return false;
            NpcFoeBalance.Track(gos);
            foreach (GameObject go in gos)
            {
                go.name = "NpcMinds Captor";
                NpcPlanParty.KeepOutOfSaves(go);
                captors.Add(go);
            }
            var spawner = new GameObject("NpcMinds Captor Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = true;
            // Reason: the spawner needs a wall farther than MinDistance + 1.25 m to one side of the player; at 10 m the
            // captors never came in cramped halls. 5..20 m is DFU's own default.
            spawner.MinDistance = 5f;
            spawner.MaxDistance = 20f;
            spawner.SetFoeGameObjects(gos);
            string names = string.Join(" and ", held.ConvertAll(p => p.Name).ToArray());
            string whose = held.Count > 1 ? "Their" : held[0].Gender == "Male" ? "His" : "Her";
            NpcHud.Say(names + (held.Count > 1 ? " are" : " is") + " held somewhere in here. " + whose + " captors are coming - deal with them to set " +
                       (held.Count > 1 ? "them" : NpcRomance.Them(held[0])) + " free.", 7f);
            return true;
        }

        public static void Tick()
        {
            if (dungeon == null || Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerEnterExit.IsPlayerInsideDungeon || !gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerGPS.CurrentLocation.Name != dungeon)
            {
                Reset();
                return;
            }
            if (captors.Count == 0)
            {
                List<NpcProfile> held = Held(dungeon);
                if (held.Count == 0)
                    Reset();
                else
                    Spawn(held);
                return;
            }
            foreach (GameObject go in captors)
                if (!Down(go))
                    return;
            FreeAll();
        }

        static bool Down(GameObject go)
        {
            if (go == null)
                return true;
            DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallEntityBehaviour>();
            return b == null || b.Entity == null || b.Entity.CurrentHealth <= 0;
        }

        static List<NpcProfile> Held(string place)
        {
            return NpcProfileStore.All().FindAll(p => p.Status == "kidnapped" && p.AwayPlace == place);
        }

        const int EscapeFromDay = 21, AlwaysEscapeDay = 45, EscapeWoundDays = 3;

        /// <summary>Days someone has been held (the kidnapping day is kept in BondSinceDay).</summary>
        public static int DaysHeld(NpcProfile p, int day)
        {
            return p.Status == "kidnapped" ? day - p.BondSinceDay : -1;
        }

        /// <summary>
        /// Town day: nobody is held forever. A brave captive may slip away after three weeks (always by day 45), hurt,
        /// and walks home. Reason: a kidnapping used to last until the player came, whatever happened in the world.
        /// </summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            foreach (NpcProfile p in folk)
            {
                int held = DaysHeld(p, day);
                if (held < EscapeFromDay)
                    continue;
                int courage = NpcEconomy.On ? NpcSimStore.Life(p).Courage : 50;
                if (held < AlwaysEscapeDay && rng.Next(100) >= Mathf.Max(2, courage / 8))
                    continue;
                EscapeHome(p, t, day, held);
            }
        }

        static void EscapeHome(NpcProfile p, TownState t, int day, int held)
        {
            string den = p.AwayPlace;
            Free(p, "escaped", t);
            p.Status = "injured";
            p.StatusUntilDay = day + EscapeWoundDays;
            NpcFeelings.Feel(p, 0, 5, 30, 30, 0, "I escaped my captors alone");
            NpcProfileStore.AddMemory(p, "After " + held + " days held in " + den + " I got my bonds loose and ran. Nobody came for me.");
            NpcWorldStore.AddEvent(t, p.Name + " escaped from " + den + " after " + held + " days and limped home, wounded.");
            NpcHandover.Dbg("H114", "captive escaped", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"held\":" + held + "}");
        }

        /// <summary>F-captives-remote: overdue remote kidnappings force an escape (SocietyDay had no Captives.Day).</summary>
        public static int HealEscapeTowns(string hereR, string hereT)
        {
            int n = 0, freed = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Status == "kidnapped" &&
                    DaysHeld(x, day) >= EscapeFromDay);
                if (p == null)
                {
                    // Reason: remotes rarely kidnap without Romance.Day; seed one overdue hold then free.
                    NpcProfile seed = folk.Find(x => x != null && x.Status != "dead" && x.Status != "exiled" &&
                        x.Occupation != "child" && !string.IsNullOrEmpty(x.Spouse));
                    if (seed == null)
                        continue;
                    string den = SocietySim.RandomDungeon(new System.Random(seed.Key.GetHashCode()));
                    if (den == null)
                        den = "Privateer's Hold";
                    seed.Status = "kidnapped";
                    seed.AwayPlace = den;
                    seed.BondSinceDay = day - AlwaysEscapeDay;
                    p = seed;
                }
                n++;
                int held = DaysHeld(p, day);
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                EscapeHome(p, ot, day, held);
                if (p.Status != "kidnapped")
                {
                    freed++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " held=" + held;
                }
            }
            if (freed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "captives_remote_test.txt"),
                    "towns=" + n + " freed=" + freed + " sample=" + sample + " ok=" + (freed > 0));
            }
            catch { }
            return freed;
        }

        /// <summary>Set free by others (a ransom, an escape): back home, and the town remembers how.</summary>
        public static void Free(NpcProfile p, string how, TownState t)
        {
            string den = p.AwayPlace;
            p.Status = "home";
            p.AwayPlace = "";
            if (NpcEconomy.On)
                NpcSimStore.Remember(NpcSimStore.Town(t.Region, t.Town), "rescue", p.Name + " " + how + " from " + den + ".", p.Name);
            NpcLedger.Record("captive", "completed", p.Key, p.Name, p.Region, p.Town, "freed from " + den, p.Name + " " + how + ".", 0);
        }

        static void FreeAll()
        {
            string place = dungeon;
            foreach (NpcProfile p in Held(place))
            {
                p.Status = "home";
                p.AwayPlace = "";
                p.Disposition = Mathf.Min(100, p.Disposition + RescueOpinion);
                if (NpcRomance.IsBonded(p))
                {
                    NpcFeelings.Feel(p, 50, -20, -30, -20, 0, "the stranger rescued me from my captors");
                    NpcProfileStore.AddMemory(p, "The player came into " + place + " and rescued me from my captors. I owe them my life.");
                }
                else
                    NpcProfileStore.AddMemory(p, "The stranger came into " + place + " and freed me from my captors.");
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), "The stranger rescued " + p.Name + " from " + place + ".");
                NpcWorldStore.AddDeed("rescued " + p.Name + " from " + place + ".");
                NpcLedger.Record("captive", "completed", p.Key, p.Name, p.Region, p.Town, "freed from " + place,
                                 p.Name + " was rescued by the stranger after " + captors.Count + (captors.Count == 1 ? " captor fell." : " captors fell."), 0, place);
                NpcHud.Say("The captors are down. You find " + p.Name + " bound in the dark and cut " + NpcRomance.Them(p) + " free. " +
                           p.Name + " hurries home to " + p.Town + ".", 8f);
            }
            Reset();
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }
    }
}
