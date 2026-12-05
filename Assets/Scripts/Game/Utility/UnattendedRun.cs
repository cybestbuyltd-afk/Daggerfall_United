// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           A game started with a test switch is a test window, not a play session: it never writes,
//                  renames or deletes a player's save.

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Knows whether this game was started by a test switch ("-npcskills", "-npcchord", "-uishot", ...), and which
    /// save names belong to the test itself.
    /// Reason: on Dec 1 2026 the save menu was used in a "-loadsave 24 -npcskills" test window and the player's
    /// slot "2" was overwritten with the state the test had loaded. A test window may also hold a copy of the town
    /// that a check is changing. So in a test run the save manager refuses every save, rename and delete that the
    /// test did not ask for by name, whatever reaches the window's keyboard or mouse.
    /// </summary>
    public static class UnattendedRun
    {
        // Every switch that starts a test which runs by itself and quits.
        static readonly string[] switches =
        {
            "-npcskills", "-npcsoak", "-npclife", "-npcchord", "-npctalk", "-npcnature", "-npcnewgame", "-npcproof1", "-npcproof2", "-npcproof3",
            "-npcjournal", "-npcjournalsmall", "-uishot", "-hotkeyshot", "-packcheck", "-worldshot", "-walkershot", "-talkshot", "-talkseries", "-tavernshot", "-guildshot", "-sceneryshot", "-structuresshot", "-settlementsshot", "-housesshot", "-npcfoundryshot", "-actoraishot", "-aheadshot", "-perfshot", "-professionshot", "-journeyshot", "-festivalshot", "-legendshot", "-factionshot", "-politicsshot", "-heroesshot", "-partyshot", "-crimeshot", "-livingdayshot", "-vampireshot", "-stalkershot", "-witcheshot", "-caseshot", "-questshot", "-mainquestshot", "-buildershot",
        };

        static readonly List<string> own = new List<string>();
        static int known = -1;   // -1 not looked up yet, 0 a play session, 1 a test run

        /// <summary>True when the game was started with a test switch.</summary>
        public static bool On
        {
            get
            {
                if (known < 0)
                {
                    known = 0;
                    foreach (string name in switches)
                        if (SceneControl.HasLaunchArg(name))
                            known = 1;
                }
                return known == 1;
            }
        }

        /// <summary>A test names the save it writes itself (and removes again).</summary>
        public static void Allow(string saveName)
        {
            if (!string.IsNullOrEmpty(saveName) && !own.Contains(saveName))
                own.Add(saveName);
        }

        /// <summary>
        /// False when this is a test run and the save is not the test's own; says so in the log and on screen.
        /// </summary>
        public static bool MayChange(string saveName, string what)
        {
            if (!On || own.Contains(saveName ?? ""))
                return true;
            Debug.Log("Test run: " + what + " '" + saveName + "' refused - a test window never changes a player's save.");
            if (DaggerfallUI.Instance != null)
                DaggerfallUI.AddHUDText("This is a test run - saves are not changed.");
            return false;
        }
    }
}
