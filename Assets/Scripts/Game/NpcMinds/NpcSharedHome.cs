// NPC Minds - the home a partner shares with the player. It is lent, not given: it goes back when the partnership
// (or the marriage that came of it) ends or the partner dies, and selling it behind their back ends it.
// The house is the one the partner lives in: for a house the town built, the key is that house's own door.
using UnityEngine;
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
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSharedHome
    {
        const int SoldOpinion = -60;
        const float LoadGraceSeconds = 15f;
        static float loadedAt = -100f;

        /// <summary>A save is being loaded: for a moment a house that is not owned means an older save, not a sale.</summary>
        public static void OnLoad()
        {
            loadedAt = Time.realtimeSinceStartup;
        }

        /// <summary>Remembers the house the partner just shared (already allocated to the player).</summary>
        public static void Lent(NpcProfile p, int region, int buildingKey)
        {
            WorldState w = NpcWorldStore.World;
            w.SharedHomeOwner = p.Key;
            w.SharedHomeRegion = region;
            w.SharedHomeKey = buildingKey;
        }

        /// <summary>Checked every few seconds: the house goes back once the partner is no partner, or is dead.</summary>
        public static void Check()
        {
            WorldState w = NpcWorldStore.World;
            if (w.SharedHomeKey == 0 || string.IsNullOrEmpty(w.SharedHomeOwner))
                return;
            DaggerfallWorkshop.Game.Serialization.HouseData_v1[] houses = DaggerfallWorkshop.Game.Banking.DaggerfallBankManager.Houses;
            if (houses == null || w.SharedHomeRegion < 0 || w.SharedHomeRegion >= houses.Length)
                return;
            NpcProfile p = NpcProfileStore.FindByKey(w.SharedHomeOwner);
            bool owned = houses[w.SharedHomeRegion] != null && houses[w.SharedHomeRegion].buildingKey == w.SharedHomeKey;
            if (!owned)
            {
                if (Together(p) && Time.realtimeSinceStartup - loadedAt > LoadGraceSeconds)
                    Sold(p);
                Forget(w);
                return;
            }
            // Reason: the house was lent at one door. When the partner later moves, that door is no longer
            // their home, so the shared house follows them. It can only be moved while their town is loaded.
            if (Together(p))
            {
                int door = NpcSiteDoors.HomeDoor(p);
                if (door != 0 && door != w.SharedHomeKey)
                    Follow(p, w, houses);
                return;
            }
            TakeBack(w, houses);
        }

        /// <summary>The partner lives in a different house now: the player's lent house becomes that one.</summary>
        static void Follow(NpcProfile p, WorldState w, DaggerfallWorkshop.Game.Serialization.HouseData_v1[] houses)
        {
            DaggerfallWorkshop.Game.GameManager gm = DaggerfallWorkshop.Game.GameManager.Instance;
            DaggerfallWorkshop.PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded || gps.CurrentRegionIndex != w.SharedHomeRegion || gps.CurrentLocation.Name != p.Town)
                return;
            int door = NpcSiteDoors.HomeDoor(p);
            DaggerfallWorkshop.Game.BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
            DaggerfallWorkshop.BuildingSummary house = new DaggerfallWorkshop.BuildingSummary();
            Project site = NpcSiteDoors.IsSiteKey(door) ? NpcSiteDoors.BuiltOn(p, p.HomeKey, true) : null;
            if (dir != null && site != null && !dir.GetBuildingSummary(door, out house))
                NpcSiteDoors.Mark(site);
            if (dir == null || !dir.GetBuildingSummary(door, out house))
                return;
            DaggerfallWorkshop.Game.Serialization.HouseData_v1 old = houses[w.SharedHomeRegion];
            if (old != null && old.buildingKey != 0 && DaggerfallWorkshop.Game.Serialization.SaveLoadManager.StateManager != null)
                DaggerfallWorkshop.Game.Serialization.SaveLoadManager.StateManager.RemovePermanentScene(DaggerfallWorkshop.DaggerfallInterior.GetSceneName(old.mapID, old.buildingKey));
            DaggerfallWorkshop.Game.Banking.DaggerfallBankManager.AllocateHouseToPlayer(house, w.SharedHomeRegion);
            Lent(p, w.SharedHomeRegion, door);
            if (site == null)
                NpcHouseName.Publish(p.HomeKey, true);
            else if (!string.IsNullOrEmpty(site.Name))
                gps.DiscoverBuilding(door, site.Name);
        }

        /// <summary>True while the house is shared by right: its owner lives, and is the player's partner or wed to them.</summary>
        static bool Together(NpcProfile p)
        {
            // Reason: only "partner" counted, so the home was taken back the moment the two were married.
            return p != null && p.Status != "dead" && (p.Bond == NpcRomance.Partner || p.Bond == NpcPartnerLife.Spouse);
        }

        static void Sold(NpcProfile p)
        {
            p.Bond = "";
            p.Disposition = Mathf.Clamp(p.Disposition + SoldOpinion, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger sold my home behind my back. We are finished.");
            NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), "The stranger sold " + p.Name + "'s home behind " + NpcRomance.Her(p) + " back; " + p.Name + " left them.");
            if (NpcWorldStore.World.PartnerKey == p.Key)
                NpcWorldStore.World.PartnerKey = "";
            NpcHud.Say(p.Name + " learned you sold " + NpcRomance.Her(p) + " home. " + p.Name + " has left you.", 6f);
        }

        static void TakeBack(WorldState w, DaggerfallWorkshop.Game.Serialization.HouseData_v1[] houses)
        {
            DaggerfallWorkshop.Game.Serialization.HouseData_v1 h = houses[w.SharedHomeRegion];
            if (DaggerfallWorkshop.Game.Serialization.SaveLoadManager.StateManager != null)
                DaggerfallWorkshop.Game.Serialization.SaveLoadManager.StateManager.RemovePermanentScene(DaggerfallWorkshop.DaggerfallInterior.GetSceneName(h.mapID, h.buildingKey));
            houses[w.SharedHomeRegion] = new DaggerfallWorkshop.Game.Serialization.HouseData_v1 { regionIndex = w.SharedHomeRegion };
            Forget(w);
            NpcHud.Say("The house you shared is no longer your home.", 4f);
        }

        static void Forget(WorldState w)
        {
            w.SharedHomeOwner = "";
            w.SharedHomeKey = 0;
            w.SharedHomeRegion = -1;
            NpcWorldStore.MarkDirty();
        }
    }
}
