// NPC Minds - a resident can travel with the player as an allied fighter for a few days.
// The ally is re-created after scene changes/loads (it is kept out of save games) and goes home after.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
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
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcCompanion
    {
        public const int TravelDays = 2;
        const float FollowDistance = 14f;
        const float CheckInterval = 1f;

        static GameObject ally;
        static string allyKey;
        static float nextCheck;

        public static GameObject AllyObject { get { return ally; } }

        public static bool Active { get { return !string.IsNullOrEmpty(NpcWorldStore.World.CompanionKey); } }

        public static NpcProfile Current
        {
            get { return Active ? NpcProfileStore.FindByKey(NpcWorldStore.World.CompanionKey) : null; }
        }

        /// <summary>Returns empty on success, otherwise the reason they cannot come.</summary>
        public static string Hire(NpcProfile p)
        {
            if (!NpcMindsConfig.Settings.AllowCompanions)
                return "Companions are turned off in settings.";
            if (p.Protected)
                return p.Name + " has duties here and cannot leave.";
            if (p.Status != "home" || p.Occupation == "child")
                return p.Name + " cannot travel right now.";
            if (Active)
                return "You already have a travelling companion.";

            WorldState w = NpcWorldStore.World;
            w.CompanionKey = p.Key;
            w.CompanionUntilDay = NpcProfileStore.CurrentDay() + TravelDays;
            w.CompanionKills = 0;
            NpcMorale.OnHired();
            p.Status = "away";
            p.AwayPlace = "travelling with the stranger";
            p.StatusUntilDay = -1;
            NpcProfileStore.AddMemory(p, "I agreed to travel with the player for a while.");
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            return "";
        }

        public static void Dismiss(string reason)
        {
            NpcProfile p = Current;
            WorldState w = NpcWorldStore.World;
            DestroyAlly();
            if (p != null && p.Status == "away")
            {
                p.Status = "home";
                p.AwayPlace = "";
                int share = w.CompanionKills * 5;
                p.Gold += share;
                NpcProfileStore.AddMemory(p, "I travelled with the player and we slew " + w.CompanionKills + " foes together. " + reason);
                p.Disposition = Mathf.Clamp(p.Disposition + Mathf.Min(10, w.CompanionKills), -100, 100);
                NpcHud.Say(p.Name + " heads back home to " + p.Town + ".");
            }
            w.CompanionKey = "";
            w.CompanionUntilDay = -1;
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        public static void OnKill()
        {
            if (!Active || ally == null)
                return;
            NpcWorldStore.World.CompanionKills++;
            NpcMorale.OnKill();
            NpcProfile p = Current;
            if (p != null)
                p.Skill = Mathf.Min(100, p.Skill + 1);
        }

        public static void Tick()
        {
            if (!Active || Time.realtimeSinceStartup < nextCheck || GameManager.IsGamePaused)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckInterval;

            NpcProfile p = Current;
            if (p == null || NpcProfileStore.CurrentDay() > NpcWorldStore.World.CompanionUntilDay)
            {
                Dismiss("Our time on the road is over.");
                return;
            }

            if (ally == null || allyKey != p.Key)
            {
                Spawn(p);
                return;
            }
            Follow();
        }

        static void Spawn(NpcProfile p)
        {
            if (GameManager.Instance.PlayerObject == null || GameManager.Instance.PlayerEnterExit.IsPlayerSubmerged)
                return;
            Transform player = GameManager.Instance.PlayerObject.transform;
            Vector3 pos = player.position - player.forward * 1.5f + player.right * 1.2f + Vector3.up * 0.3f;
            GameObject[] spawned = GameObjectHelper.CreateFoeGameObjects(pos, TypeFor(p), 1, MobileReactions.Hostile, null, true);
            if (spawned == null || spawned.Length == 0)
                return;
            ally = spawned[0];
            allyKey = p.Key;
            ally.name = "NpcMinds Companion";
            NpcBrawlerLook.MatchGender(ally, TypeFor(p), p);

            // Reason: keep the ally out of save games; it is re-created from mod data after loading.
            var serial = ally.GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
            if (serial != null)
                UnityEngine.Object.DestroyImmediate(serial);

            DaggerfallEntityBehaviour behaviour = ally.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour != null && behaviour.Entity != null)
            {
                behaviour.Entity.Name = p.Name;
                behaviour.Entity.OnDeath += OnAllyDeath;
            }
            ally.SetActive(true);
        }

        static void Follow()
        {
            Transform player = GameManager.Instance.PlayerObject.transform;
            NpcPlanParty.NoBlock(ally);
            float distance = Vector3.Distance(player.position, ally.transform.position);
            EnemySenses senses = ally.GetComponent<EnemySenses>();
            bool fighting = senses != null && senses.Target != null && senses.Target != GameManager.Instance.PlayerEntityBehaviour;
            if (distance < FollowDistance)
                return;
            if (fighting && distance < 40f)
                return;
            // Reason: allies in DFU do not path after the player; catch up behind and to the side, never in the doorway.
            ally.transform.position = player.position - player.forward * 1.2f + player.right * 1.4f + Vector3.up * 0.3f;
            CharacterController controller = ally.GetComponent<CharacterController>();
            if (controller != null)
                GameObjectHelper.AlignControllerToGround(controller);
        }

        static void OnAllyDeath(DaggerfallEntity entity)
        {
            NpcProfile p = Current;
            ally = null;
            if (p != null)
            {
                p.Status = "injured";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + 3;
                p.AwayPlace = "";
                NpcProfileStore.AddMemory(p, "I was struck down fighting beside the player and carried home to heal.");
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), p.Name + " was carried home badly wounded after travelling with the stranger.");
                NpcHud.Say(p.Name + " is badly wounded and is carried home.");
            }
            WorldState w = NpcWorldStore.World;
            w.CompanionKey = "";
            w.CompanionUntilDay = -1;
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Drops the ally object before a save is loaded; Tick re-creates it afterwards.</summary>
        public static void ResetAlly()
        {
            DestroyAlly();
        }

        static void DestroyAlly()
        {
            if (ally != null)
                UnityEngine.Object.Destroy(ally);
            ally = null;
            allyKey = null;
        }

        /// <summary>The fighter this person becomes. Reason: chosen once and kept, so the same person never shows up
        /// as a warrior one day and a spellsword the next as their skill grows.</summary>
        public static MobileTypes TypeFor(NpcProfile p)
        {
            if (p.FighterType < 0)
                p.FighterType = (int)FirstType(p);
            return (MobileTypes)p.FighterType;
        }

        static MobileTypes FirstType(NpcProfile p)
        {
            switch (p.Occupation)
            {
                case "hunter": return MobileTypes.Ranger;
                case "priest": case "herbalist": return MobileTypes.Healer;
                case "alchemist": case "scholar": return MobileTypes.Mage;
                case "thief": return MobileTypes.Thief;
                case "guard": return MobileTypes.Knight;
                case "adventurer": return p.Skill >= 60 ? MobileTypes.Spellsword : MobileTypes.Warrior;
                case "smith": case "miner": case "labourer": return MobileTypes.Barbarian;
                default: return p.Skill >= 40 ? MobileTypes.Warrior : MobileTypes.Archer;
            }
        }
    }
}
