// NPC Minds - test sandbox: acceptance chords run on a copy of the town and leave the live save untouched.
// Reason: the society chord forced councils (crook/saint), merged households, seeded "family" ties and moved homes
// on the real save, so every test run left the town full of things that never happened (Fix.md truth rule).
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcChordSandbox
    {
        const string Bak = ".chord-bak";

        /// <summary>True while tests run on the copy; HUD lines and result windows are held back.</summary>
        public static bool Active { get; private set; }

        static string[] Files()
        {
            return new[] { NpcProfileStore.SnapshotPath(), NpcSimStore.SnapshotPath(), NpcWorldStore.SnapshotPath(), NpcHabits.SnapshotPath() };
        }

        /// <summary>Saves the stores, runs the tests, then restores the files and reloads them on next use.</summary>
        public static string Run(System.Func<string> tests)
        {
            Begin();
            try
            {
                return tests();
            }
            finally
            {
                End();
            }
        }

        /// <summary>First half of Run, for a check that has to wait some frames for the world (bodies in the street).</summary>
        public static void Begin()
        {
            foreach (string f in Files())
                if (File.Exists(f))
                    File.Copy(f, f + Bak, true);
            Active = true;
        }

        /// <summary>Second half of Run: the live town is put back as it was.</summary>
        public static void End()
        {
            Active = false;
            NpcPlanOutcome.Reset();
            int restored = 0;
            foreach (string f in Files())
                if (File.Exists(f + Bak))
                {
                    File.Copy(f + Bak, f, true);
                    File.Delete(f + Bak);
                    restored++;
                }
            NpcProfileStore.DropCache();
            NpcSimStore.DropCache();
            NpcWorldStore.DropCache();
            NpcHabits.DropCache();
            // Reason: the live household repair ran in the sandbox only; let it run again on the real town.
            NpcHouseholds.ResetDay();
            Debug.Log("NPC Minds chord sandbox: tests done, live town restored (" + restored + " files).");
        }
    }
}
