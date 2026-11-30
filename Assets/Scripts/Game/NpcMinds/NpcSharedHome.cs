// NPC Minds - the home a partner shares with the player. It is lent, not given: it goes back when the partnership
// ends or the partner dies, and selling it behind the partner's back ends the partnership.
using UnityEngine;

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
                if (p != null && p.Bond == NpcRomance.Partner && p.Status != "dead" && Time.realtimeSinceStartup - loadedAt > LoadGraceSeconds)
                    Sold(p);
                Forget(w);
                return;
            }
            if (p == null || p.Bond != NpcRomance.Partner || p.Status == "dead")
                TakeBack(w, houses);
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
