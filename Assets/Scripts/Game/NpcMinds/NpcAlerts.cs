// NPC Minds - telling the player why. When the game marks the player as wanted (an NPC struck down, a theft seen,
// a break-in, a bad name in the region), the reason is shown on screen and written into the town journal and the
// story book, so a sudden attack by the watch never comes out of nowhere.
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcAlerts
    {
        static PlayerEntity.Crimes last = PlayerEntity.Crimes.None;
        static float next;

        public static void Tick()
        {
            if (Time.realtimeSinceStartup < next)
                return;
            next = Time.realtimeSinceStartup + 1f;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            PlayerEntity.Crimes crime = pe.CrimeCommitted;
            if (crime == last)
                return;
            last = crime;
            if (crime == PlayerEntity.Crimes.None)
                return;
            string what = Words(crime);
            NpcHud.Say("The city watch is after you for " + what + ". Guards will attack on sight - yield to them or flee.", 7f);
            Debug.Log("NPC Minds: player is wanted for " + crime);
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps.CurrentLocation.Loaded)
            {
                TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
                NpcWorldStore.Record(t, "The watch hunts the stranger for " + what + ".");
                NpcWorldStore.Save();
            }
        }

        /// <summary>Forgets the last state so a loaded game reports its own (e.g. still wanted).</summary>
        public static void Reset()
        {
            last = PlayerEntity.Crimes.None;
        }

        static string Words(PlayerEntity.Crimes crime)
        {
            switch (crime)
            {
                case PlayerEntity.Crimes.Murder: return "murder (a townsperson was struck down)";
                case PlayerEntity.Crimes.Assault: return "assault";
                case PlayerEntity.Crimes.Pickpocketing: return "pickpocketing";
                case PlayerEntity.Crimes.Theft: return "theft";
                case PlayerEntity.Crimes.Breaking_And_Entering: return "breaking into a home";
                case PlayerEntity.Crimes.Attempted_Breaking_And_Entering: return "trying to break into a home";
                case PlayerEntity.Crimes.Trespassing: return "trespassing";
                case PlayerEntity.Crimes.Vagrancy: return "disturbing the peace (someone called the watch)";
                case PlayerEntity.Crimes.Criminal_Conspiracy: return "your bad name in this region";
                default: return crime.ToString().Replace('_', ' ').ToLowerInvariant();
            }
        }
    }
}
