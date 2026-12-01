// NPC Minds - life with a partner: they follow in the player's footsteps (around walls, not through them),
// a night at home together is restful, and a partner who loves the player can be wed at the temple.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcPartnerLife
    {
        public const string Spouse = "spouse";
        const int MarryOpinion = 75, MarryAfterDays = 3, WeddingStanding = 5;
        static bool hooked;

        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallRestWindow.OnSleepEnd += OnSleepEnd;
        }

        /// <summary>The partner accepted a proposal: walk to the temple together, or wed at once if the town has none.</summary>
        public static string Propose(NpcProfile p, NpcTarget target)
        {
            if (p.Bond == Spouse)
                return "(You are already wed to " + p.Name + ".)";
            if (p.Bond != NpcRomance.Partner || p.Disposition < MarryOpinion || NpcProfileStore.CurrentDay() < p.BondSinceDay + MarryAfterDays)
                return "";
            string temple;
            if (FindTemple(out temple) == 0)
            {
                Wed(p);
                return "(With no temple in " + p.Town + ", you are wed in a simple ceremony before friends and neighbours.)";
            }
            return NpcPartnerBody.StartOuting(p, NpcPartnerBody.GoTemple, target);
        }

        public static void Wed(NpcProfile p)
        {
            p.Bond = Spouse;
            p.BondSinceDay = NpcProfileStore.CurrentDay();
            NpcWorldStore.World.PartnerKey = p.Key;
            NpcProfileStore.AddMemory(p, "Today I married the stranger. I have never been so happy.");
            NpcFeelings.Feel(p, 70, -30, -20, -40, -30, "we were married today");
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            string text = p.Name + " married the stranger" + (GameManager.Instance.PlayerEntity != null ? ", " + GameManager.Instance.PlayerEntity.Name : "") + ".";
            NpcWorldStore.AddEvent(town, text);
            NpcWorldStore.AddNews(p.Region, p.Town, text);
            NpcWorldStore.AddGossip(town, "The whole town is talking about the wedding of " + p.Name + " and the stranger.", WeddingStanding);
            NpcWorldStore.AddDeed("married " + p.Name + " in " + p.Town + ".");
            GuestJoy(p, NpcProfileStore.AllInTown(p.Region, p.Town));
            NpcHud.Say("The priest joins your hands. You and " + p.Name + " are wed!", 8f);
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>F-wed-feel: all close townsfolk share wedding joy, not RelationTo first only.</summary>
        public static void GuestJoy(NpcProfile bride, List<NpcProfile> folk)
        {
            if (bride == null || folk == null) return;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == bride)
                    continue;
                // Reason: F-wed-feel — RelationTo first family/friend missed later close rows.
                if (!NpcClose.Is(o, bride))
                    continue;
                NpcFeelings.Feel(o, 25, 0, 0, 0, 0, bride.Name + "'s wedding");
            }
        }

        public static int FindTemple(out string name)
        {
            name = "the temple";
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return 0;
            List<BuildingSummary> temples = dir.GetBuildingsOfType(DFLocation.BuildingTypes.Temple);
            if (temples.Count == 0)
                return 0;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            int key = temples[0].buildingKey;
            gps.DiscoverBuilding(key);
            PlayerGPS.DiscoveredBuilding found;
            if (gps.GetDiscoveredBuilding(key, out found) && !string.IsNullOrEmpty(found.displayName))
                name = found.displayName;
            return key;
        }

        /// <summary>Waking up at home beside a sweetheart or partner: fully rested, and their heart is lighter.</summary>
        static void OnSleepEnd()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (!gm.PlayerEnterExit.IsPlayerInsideBuilding)
                    return;
                int building = gm.PlayerEnterExit.BuildingDiscoveryData.buildingKey;
                string region = gm.PlayerGPS.CurrentRegionName;
                string town = gm.PlayerGPS.CurrentLocation.Name;
                int today = NpcProfileStore.CurrentDay();
                NpcProfile p = NightAt(building, region, town, today);
                if (p != null)
                {
                    p.LastNightDay = today;
                    PlayerEntity pe = gm.PlayerEntity;
                    pe.IncreaseHealth(pe.MaxHealth);
                    pe.IncreaseFatigue(pe.MaxFatigue);
                    p.Disposition = Mathf.Clamp(p.Disposition + 2, -100, 100);
                    NpcFeelings.Feel(p, 15, -10, -10, -15, -10, "we spent the night together at home");
                    NpcProfileStore.AddMemory(p, "The stranger spent the night with me at home.");
                    NpcHud.Say("You wake beside " + p.Name + ". Breakfast is waiting, and you feel completely rested.", 6f);
                    NpcProfileStore.MarkDirty();
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds night at home: " + ex.Message);
            }
        }

        /// <summary>The sweetheart or partner who is at home in the building the player slept in, once a night.</summary>
        internal static NpcProfile NightAt(int building, string region, string town, int today)
        {
            // Reason: the building slept in is known by its door - a built house has its own, and the house its
            // plan came from is somebody else's home. Two towns can share a name; the region is part of the place.
            foreach (NpcProfile p in NpcProfileStore.AllBonded())
                if (NpcSiteDoors.HomeDoor(p) == building && p.Region == region && p.Town == town && p.Status == "home" && p.LastNightDay != today)
                    return p;
            return null;
        }
    }

    /// <summary>The player's recent footsteps; a follower walks them instead of straight through walls.</summary>
    public static class NpcTrail
    {
        const float Spacing = 0.8f, Reached = 0.5f;
        const int MaxPoints = 80, LookAhead = 30;
        static readonly List<Vector3> points = new List<Vector3>();

        public static void Record(Vector3 player)
        {
            if (points.Count == 0 || (player - points[points.Count - 1]).sqrMagnitude > Spacing * Spacing)
            {
                points.Add(player);
                if (points.Count > MaxPoints)
                    points.RemoveAt(0);
            }
        }

        public static void Clear()
        {
            points.Clear();
        }

        /// <summary>The player if in plain sight, else the furthest footstep the follower can walk to directly.</summary>
        public static Vector3 NextPoint(Vector3 body, Vector3 player)
        {
            if (Open(body, player))
                return player;
            while (points.Count > 0 && Flat(points[0] - body) < Reached)
                points.RemoveAt(0);
            int last = Mathf.Min(points.Count - 1, LookAhead);
            for (int i = last; i >= 0; i--)
            {
                if (Open(body, points[i]))
                {
                    points.RemoveRange(0, i);
                    return points[0];
                }
            }
            return points.Count > 0 ? points[0] : player;
        }

        static bool Open(Vector3 a, Vector3 b)
        {
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            Vector3 up = Vector3.up * 0.6f;
            return !Physics.Linecast(new Vector3(a.x, b.y, a.z) + up, b + up, mask);
        }

        static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }
    }
}
