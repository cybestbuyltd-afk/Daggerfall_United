// NPC Minds - reputation with teeth. A town's opinion of the player (Standing) changes prices at NPC stalls,
// a beloved hero gets thanked with gifts in the street, and a hated one finds bounty hunters waiting outside.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;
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
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcRenown
    {
        const int Hero = 50, Hated = -50;
        const float GiftChance = 0.3f, HuntChance = 0.35f, CheckEvery = 6f;

        static float nextCheck;

        /// <summary>Price multiplier for NPC goods in their town: up to 25% off for a hero, 25% more for a villain.</summary>
        public static float PriceFactor(NpcProfile p)
        {
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            return Mathf.Clamp(1f - t.Standing / 400f, 0.75f, 1.25f);
        }

        /// <summary>Once a day per town, out in the streets: a gift for a hero, hunters for a villain.</summary>
        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckEvery;
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm.PlayerGPS;
            if (!NpcMindsConfig.Settings.SocietySim || gps == null || !gps.CurrentLocation.Loaded || !gps.IsPlayerInLocationRect ||
                gm.PlayerEnterExit.IsPlayerInside || gm.AreEnemiesNearby() || !(DaggerfallUI.UIManager.TopWindow is DaggerfallHUD))
                return;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            int today = NpcProfileStore.CurrentDay();
            if (t.RenownDay == today || (t.Standing > Hated && t.Standing < Hero))
                return;
            t.RenownDay = today;
            if (t.Standing >= Hero && UnityEngine.Random.value < GiftChance)
                Gift(t);
            else if (t.Standing <= Hated && NpcMindsConfig.Settings.AllowHostility && UnityEngine.Random.value < HuntChance)
                Hunters(t);
            NpcWorldStore.MarkDirty();
        }

        static void Gift(TownState t)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int gold = 10 + UnityEngine.Random.Range(0, 31) + t.Standing / 5;
            // Reason: the gift comes out of a real townsperson's purse - someone who likes the stranger and can spare it.
            NpcProfile giver = null;
            foreach (NpcProfile o in NpcProfileStore.AllInTown(t.Region, t.Town))
                if (o.Disposition >= 40 && o.Gold >= gold * 2 && SocietySim.CanAct(o) && (giver == null || o.Disposition > giver.Disposition))
                    giver = o;
            if (giver == null)
                return;
            giver.Gold -= gold;
            pe.GoldPieces += gold;
            NpcProfileStore.AddMemory(giver, "I gave the stranger " + gold + " gold for all they have done for " + t.Town + ".");
            NpcProfileStore.MarkDirty();
            string[] lines = { "For all you have done for " + t.Town + ".", "You helped us all. Take it, please.", "A hero should not go hungry." };
            NpcHud.Say(giver.Name + " presses " + gold + " gold into your hand: \"" + lines[UnityEngine.Random.Range(0, lines.Length)] + "\"", 6f);
        }

        static void Hunters(TownState t)
        {
            MobileTypes[] kinds = { MobileTypes.Rogue, MobileTypes.Knight, MobileTypes.Barbarian, MobileTypes.Spellsword };
            MobileTypes kind = kinds[UnityEngine.Random.Range(0, kinds.Length)];
            int count = NpcFoeBalance.Count(kind, Mathf.Clamp(1 + GameManager.Instance.PlayerEntity.Level / 6, 1, 3));
            // #region agent log
            NpcFoeBalance.Log("hunters", kind, kind, 1 + GameManager.Instance.PlayerEntity.Level / 6, count);
            // #endregion
            if (count == 0)
                return;
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(Vector3.zero, kind, count, MobileReactions.Hostile, null, false);
            if (gos == null || gos.Length == 0)
                return;
            NpcFoeBalance.Track(gos);
            foreach (GameObject go in gos)
            {
                go.name = "NpcMinds Bounty Hunter";
                var serial = go.GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
                if (serial != null)
                    UnityEngine.Object.DestroyImmediate(serial);
            }
            var spawner = new GameObject("NpcMinds Hunter Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = false;
            spawner.MinDistance = 8f;
            spawner.MaxDistance = 18f;
            spawner.SetFoeGameObjects(gos);
            NpcHud.Say("Bounty hunters: \"The good people of " + t.Town + " paid well to see you gone, stranger.\"", 6f);
            NpcWorldStore.AddEvent(t, "The townsfolk pooled their coin and hired bounty hunters against the stranger.");
        }
    }
}
