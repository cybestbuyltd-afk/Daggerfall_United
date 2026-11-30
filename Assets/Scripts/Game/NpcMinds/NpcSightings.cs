// NPC Minds - what NPCs say they saw is really there. A creature an NPC saw near town is queued and comes out of
// the wilds the next time the player is in the streets of that town; a trip an NPC made was to a real dungeon,
// which they remember and which is marked on the travel map. Both go into the town's journal as things that happened.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSightings
    {
        const float CheckEvery = 5f;
        const int ExpireDays = 2;

        class Sighting
        {
            public string Town;
            public string Region;
            public string Witness;
            public string Label;
            public MobileTypes Type;
            public int Count;
            public int Day;
            public float NotBefore;
            public int MapX, MapY;
        }

        const float AfterTellingSeconds = 12f;
        const int OutsideSquares = 2;

        // Reason: (word pattern, creature, label, how many) - only creatures Daggerfall really has; scorpion before spider.
        static readonly object[][] Creatures =
        {
            new object[] { @"\bwereboars?\b", MobileTypes.Wereboar, "a wereboar", 1 },
            new object[] { @"\bwerewol(f|ves)\b", MobileTypes.Werewolf, "a werewolf", 1 },
            new object[] { @"\b(giant\s+)?scorpions?\b", MobileTypes.GiantScorpion, "a giant scorpion", 1 },
            new object[] { @"\bspiders?\b", MobileTypes.Spider, "giant spiders", 2 },
            new object[] { @"\b(giant\s+)?rats?\b", MobileTypes.Rat, "rats", 2 },
            new object[] { @"\b(giant\s+)?bats?\b", MobileTypes.GiantBat, "giant bats", 2 },
            new object[] { @"\b(grizzly\s+)?bears?\b", MobileTypes.GrizzlyBear, "a grizzly bear", 1 },
            new object[] { @"\b(sabre|saber)[\s-]?tooth\w*|\btigers?\b", MobileTypes.SabertoothTiger, "a sabertooth tiger", 1 },
            new object[] { @"\borcs?\b", MobileTypes.Orc, "orcs", 2 },
            new object[] { @"\bharp(y|ies)\b", MobileTypes.Harpy, "a harpy", 1 },
            new object[] { @"\bspriggans?\b", MobileTypes.Spriggan, "a spriggan", 1 },
            new object[] { @"\bimps?\b", MobileTypes.Imp, "an imp", 1 },
            new object[] { @"\bcentaurs?\b", MobileTypes.Centaur, "a centaur", 1 },
            new object[] { @"\bnymphs?\b", MobileTypes.Nymph, "a nymph", 1 },
            new object[] { @"\bskeletons?\b", MobileTypes.SkeletalWarrior, "a skeleton", 1 },
            new object[] { @"\bzombies?\b", MobileTypes.Zombie, "a zombie", 1 },
            new object[] { @"\bghosts?\b", MobileTypes.Ghost, "a ghost", 1 },
        };

        static readonly List<Sighting> pending = new List<Sighting>();
        static readonly Dictionary<string, int> lastDay = new Dictionary<string, int>();
        static float nextCheck;

        /// <summary>The label of a real creature the text speaks of, or null.</summary>
        public static string CreatureIn(string text)
        {
            object[] c = Find(text);
            return c != null ? (string)c[2] : null;
        }

        /// <summary>The real creature the text speaks of: its type, label and how many come.</summary>
        public static bool Creature(string text, out MobileTypes type, out string label, out int count)
        {
            object[] c = Find(text);
            type = c != null ? (MobileTypes)c[1] : MobileTypes.Rat;
            label = c != null ? (string)c[2] : null;
            count = c != null ? (int)c[3] : 0;
            return c != null;
        }

        static object[] Find(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            foreach (object[] c in Creatures)
                if (Regex.IsMatch(text, (string)c[0], RegexOptions.IgnoreCase))
                    return c;
            return null;
        }

        /// <summary>Makes a sighting real: the creature will be there. Returns a line for the player, or empty.</summary>
        public static string Request(NpcProfile p, string what)
        {
            object[] c = Find(what);
            if (c == null || p == null || string.IsNullOrEmpty(p.Town))
                return "";
            string key = p.Region + "/" + p.Town;
            int today = NpcWorldStore.Today();
            int last;
            // Reason: one sighting per town per day - told again, it is the same creature, not a new one.
            if (lastDay.TryGetValue(key, out last) && last == today)
                return "";
            lastDay[key] = today;
            var s = new Sighting();
            s.Region = p.Region;
            s.Town = p.Town;
            s.Witness = p.Name;
            MobileTypes told = (MobileTypes)c[1];
            s.Type = NpcFoeBalance.Fit(told);
            s.Count = (int)c[3];
            bool lesser = s.Type != told;
            s.Label = lesser ? NpcFoeBalance.Label(s.Type, s.Count) : (string)c[2];
            s.Day = today;
            s.NotBefore = Time.realtimeSinceStartup + AfterTellingSeconds;
            var at = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            s.MapX = at.X;
            s.MapY = at.Y;
            pending.Add(s);
            NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " saw " + s.Label + " near " + p.Town + ".");
            NpcProfileStore.AddMemory(p, "I saw " + s.Label + " near " + p.Town + ".");
            if (lesser)
                return "(What " + p.Name + " saw in the dark was really " + s.Label + " - it roams the wilds outside " + p.Town + ".)";
            return "(" + s.Label.Substring(0, 1).ToUpperInvariant() + s.Label.Substring(1) + " really roam the wilds outside " + p.Town + " - beware when you leave town.)";
        }

        /// <summary>Makes a trip real: it was to this real dungeon, now remembered and marked. Returns a line, or empty.</summary>
        public static string TripTo(NpcProfile p, string name)
        {
            NpcWorldPlaces.Place place = NpcWorldPlaces.ByName(name) ?? NpcWorldPlaces.ByKind(name);
            if (place == null || p == null)
                return "";
            string memory = "I went to " + place.Name + " (" + place.Kind + ") and came back.";
            if (!p.Memories.Contains(memory))
            {
                NpcProfileStore.AddMemory(p, memory);
                NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " came back from " + place.Name + ".");
            }
            return NpcWorldPlaces.MarkFor(p, place);
        }

        /// <summary>Lets queued creatures come out in the wilds outside their town - never inside the town itself.</summary>
        public static void Tick()
        {
            if (pending.Count == 0 || Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckEvery;
            GameManager gm = GameManager.Instance;
            // Reason: creatures live out in the wilds; inside the town walls (or any building) they never appear.
            if (gm == null || gm.PlayerEnterExit == null || gm.PlayerEnterExit.IsPlayerInside || gm.PlayerGPS.IsPlayerInLocationRect)
                return;
            // Reason: the creature comes after the player heard of it - never while the talk window is still open.
            if (!(DaggerfallUI.UIManager.TopWindow is DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallHUD))
                return;
            int today = NpcWorldStore.Today();
            pending.RemoveAll(x => today - x.Day > ExpireDays);
            var here = gm.PlayerGPS.CurrentMapPixel;
            float now = Time.realtimeSinceStartup;
            Sighting s = pending.Find(x => now >= x.NotBefore &&
                Mathf.Max(Mathf.Abs(here.X - x.MapX), Mathf.Abs(here.Y - x.MapY)) <= OutsideSquares);
            if (s == null)
                return;
            int count = NpcFoeBalance.Count(s.Type, s.Count);
            // #region agent log
            NpcFoeBalance.Log("sighting", s.Type, s.Type, s.Count, count);
            // #endregion
            if (count == 0)
                return;
            pending.Remove(s);
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(Vector3.zero, s.Type, count, MobileReactions.Hostile, null, false);
            if (gos == null || gos.Length == 0)
                return;
            NpcFoeBalance.Track(gos);
            foreach (GameObject go in gos)
            {
                go.name = "NpcMinds Sighting";
                NpcPlanParty.KeepOutOfSaves(go);
            }
            var spawner = new GameObject("NpcMinds Sighting Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = true;
            spawner.MinDistance = 30f;
            spawner.MaxDistance = 70f;
            spawner.SetFoeGameObjects(gos);
            NpcHud.Say(s.Witness + " was right - " + s.Label + " out here in the wilds!", 4f);
        }

        public static void Reset()
        {
            pending.Clear();
            lastDay.Clear();
        }
    }
}
