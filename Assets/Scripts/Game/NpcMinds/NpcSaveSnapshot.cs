// NPC Minds - the game save owns the NPC world. Every save carries the four stores whole (people, world, living
// towns, habits); loading a save puts them back exactly as they were. What happened after the last save is lost,
// like everything else in the game.
// Reason: the stores are written to disk while the game runs, so a talk, an insult or a town's day outlived a
// game that was never saved - people remembered things that, in the loaded game, never happened (Fix.md truth rule).
using System;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSaveSnapshot
    {
        public const int Version = 1;

        /// <summary>Writes the four stores and copies their text into the save. False: failed, the caller keeps the old marks.</summary>
        public static bool Take(NpcMindsSaveData d)
        {
            try
            {
                d.SnapProfiles = File.ReadAllText(NpcProfileStore.SnapshotPath());
                d.SnapWorld = File.ReadAllText(NpcWorldStore.SnapshotPath());
                d.SnapSim = File.ReadAllText(NpcSimStore.SnapshotPath());
                d.SnapHabits = File.ReadAllText(NpcHabits.SnapshotPath());
                d.Snap = Version;
                Debug.Log("NPC Minds save: the NPC world is in this save (" +
                          ((d.SnapProfiles.Length + d.SnapWorld.Length + d.SnapSim.Length + d.SnapHabits.Length) / 1024) +
                          "KB, world '" + d.WorldId + "').");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds save snapshot: " + ex.Message);
                d.Snap = 0;
                d.SnapProfiles = d.SnapWorld = d.SnapSim = d.SnapHabits = null;
                return false;
            }
        }

        /// <summary>Puts the save's four stores in place of the live files. False: this save carries none (older save).</summary>
        public static bool Restore(NpcMindsSaveData d)
        {
            if (d == null || d.Snap < 1 || string.IsNullOrEmpty(d.SnapWorld))
                return false;
            try
            {
                Put(NpcProfileStore.FilePath, d.SnapProfiles);
                Put(NpcWorldStore.FilePath, d.SnapWorld);
                Put(NpcSimStore.FilePath, d.SnapSim);
                Put(NpcHabits.FilePath, d.SnapHabits);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds load snapshot: " + ex.Message);
            }
            DropAll();
            Debug.Log("NPC Minds load: the NPC world is as this save left it (world '" + (d.WorldId ?? "") + "').");
            return true;
        }

        /// <summary>
        /// A save that carries no NPC state at all (made without the mod, or by a version before saves held it).
        /// If the live files stop at or before this save's clock they are its world and stay. If they ran past it they
        /// hold a game this save never saw: the save then gets a clean NPC world of its own (the other files stay
        /// untouched, older saves of that playthrough still rewind against them).
        /// </summary>
        public static void Legacy(string worldId)
        {
            int now = NpcProfileStore.CurrentMinute();
            int live = LiveMinute();
            if (live <= now)
            {
                Debug.Log("NPC Minds load: this save has no NPC state; the files on disk end before it and are kept.");
                return;
            }
            string id = (string.IsNullOrEmpty(worldId) ? "s" : worldId) + "x" + now.ToString("x");
            NpcProfileStore.SetWorld(id);
            // Reason: whatever these files hold was played after this save and never saved - or is kept whole in a
            // newer save, which does not need them.
            Put(NpcProfileStore.FilePath, null);
            Put(NpcWorldStore.FilePath, null);
            Put(NpcSimStore.FilePath, null);
            Put(NpcHabits.FilePath, null);
            DropAll();
            Debug.Log("NPC Minds load: this save has no NPC state and the files on disk ran " + (live - now) +
                      " game minutes past it; it starts a clean NPC world ('" + id + "').");
        }

        /// <summary>The latest game minute the live files know of (the write stamp, the last talk, the last lived hour or day).</summary>
        static int LiveMinute()
        {
            int live = NpcWorldStore.World.LiveMinute;
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p.LastMetMinute > live)
                    live = p.LastMetMinute;
            SimState s = NpcSimStore.State;
            foreach (LifeState l in s.People)
                if (l.LastHourMinute > live)
                    live = l.LastHourMinute;
            foreach (TownSim t in s.Towns)
                if (t.LastDay * 1440 > live)
                    live = t.LastDay * 1440;
            return live;
        }

        static void Put(string path, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            else
                File.WriteAllText(path, text);
        }

        static void DropAll()
        {
            NpcProfileStore.DropCache();
            NpcWorldStore.DropCache();
            NpcSimStore.DropCache();
            NpcHabits.DropCache();
        }
    }
}
