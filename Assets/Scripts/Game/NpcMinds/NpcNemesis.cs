// NPC Minds - enemies who remember. The leader of a gang you beat may slip away, and the family of someone you
// murdered may swear revenge. Days later they find you - in the street, on the road, in a dungeon - with more men
// each time they get away. Beat them for good and the whole region hears of it.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;
using System;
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
    public class Nemesis
    {
        public string Name = "", Foe = "Rogue", Why = "", Region = "", Town = "";
        public string Key = "";      // a townsperson out for revenge (empty for an outlaw)
        public int Level = 1;        // grows each time they get away: more henchmen
        public int NextDay = -1;     // the earliest day they strike again
        public bool Dead;
    }

    public static class NpcNemesis
    {
        const int MaxLiving = 3, MaxLevel = 4;
        const float EscapeChance = 0.35f, CheckSeconds = 4f, StrikeChance = 0.04f;

        static GameObject leader;
        static Nemesis active;
        static bool fell;
        static float nextCheck;

        static List<Nemesis> All { get { return NpcWorldStore.World.Nemeses; } }

        /// <summary>A plan fight was won: their leader may have slipped away (sure = the player let them go).</summary>
        public static void FromFight(ActivePlan plan, PlanStep s, bool sure = false)
        {
            if (Living() >= MaxLiving || (!sure && UnityEngine.Random.value > EscapeChance) || !NpcFoeBalance.Speaks(s.Foe))
                return;
            bool female = UnityEngine.Random.value < 0.35f;
            string name = NpcNames.Fresh(female) + Epithet(s.Foe);
            var n = new Nemesis
            {
                Name = name, Foe = s.Foe, Region = plan.Region, Town = plan.Town,
                Why = "you and " + plan.OwnerName + " broke " + (female ? "her" : "his") + " band (" + plan.Goal + ")",
                NextDay = NpcProfileStore.CurrentDay() + 2 + UnityEngine.Random.Range(0, 4),
            };
            All.Add(n);
            NpcHud.Say((sure ? "The leader, " + name + ", limps away - swearing revenge on you."
                                          : "But their leader, " + name + ", escapes - swearing revenge on you."), 6f);
            Note(n, name + " escaped and swore revenge: " + n.Why + ".");
            NpcWorldStore.AddNews(plan.Region, plan.Town, name + " escaped the stranger and swears to get even.");
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner != null)
                NpcProfileStore.AddMemory(owner, name + " got away from us and swore revenge. We must be careful.");
        }

        /// <summary>The player murdered a townsperson: someone who loved them may come for blood.</summary>
        public static void Avenger(NpcProfile victim)
        {
            if (Living() >= MaxLiving || victim == null)
                return;
            // Reason: F-nemesis-close — warmest close hunter, not RelationTo first/last overwrite.
            NpcProfile kin = NpcNemesisPick.Among(victim, NpcProfileStore.AllInTown(victim.Region, victim.Town), null);
            if (kin == null || UnityEngine.Random.value > 0.6f)
                return;
            var n = new Nemesis
            {
                Name = kin.Name, Key = kin.Key, Region = kin.Region, Town = kin.Town,
                Foe = kin.Skill >= 40 || kin.Occupation == "guard" || kin.Occupation == "adventurer" ? "Warrior" : "Rogue",
                Why = "you murdered " + victim.Name, NextDay = NpcProfileStore.CurrentDay() + 3 + UnityEngine.Random.Range(0, 5),
            };
            All.Add(n);
            kin.Status = "away";
            kin.AwayPlace = "hunting the stranger who murdered " + victim.Name;
            kin.Disposition = -100;
            NpcProfileStore.AddMemory(kin, "The stranger murdered " + victim.Name + ". I will find them and make them pay.");
            NpcWorldStore.AddNews(kin.Region, kin.Town, kin.Name + " has left " + kin.Town + " to hunt down " + victim.Name + "'s killer.");
            Note(n, "Word reaches you: " + kin.Name + " is hunting you for the murder of " + victim.Name + ".");
        }

        public static void Reset()
        {
            if (leader != null)
                UnityEngine.Object.Destroy(leader);
            leader = null;
            active = null;
        }

        public static void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (GameManager.IsGamePaused || gm.PlayerObject == null || Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            if (active != null)
            {
                Watch();
                return;
            }
            // Reason: they strike outdoors or in a dungeon, never in someone's house or a shop.
            if (gm.PlayerEnterExit.IsPlayerInsideBuilding || NpcSession.Current != null || gm.PlayerEnterExit.IsPlayerSubmerged || UnityEngine.Random.value > StrikeChance)
                return;
            int today = NpcProfileStore.CurrentDay();
            Nemesis n = All.Find(x => !x.Dead && x.NextDay >= 0 && x.NextDay <= today);
            if (n != null)
                Strike(n);
        }

        static void Strike(Nemesis n)
        {
            MobileTypes told = NpcPlanParty.FoeType(n.Foe);
            MobileTypes type = NpcFoeBalance.Fit(told);
            // Reason: the gang grows each time they escape (Level), but never past what the player can face.
            int count = NpcFoeBalance.Count(type, Mathf.Clamp(n.Level, 1, MaxLevel));
            // #region agent log
            NpcFoeBalance.Log("nemesis", told, type, n.Level, count);
            // #endregion
            if (count == 0)
                return;
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(Vector3.zero, type, count, MobileReactions.Hostile, null, false);
            if (gos == null || gos.Length == 0)
                return;
            NpcFoeBalance.Track(gos);
            active = n;
            fell = false;
            leader = gos[0];
            for (int i = 0; i < gos.Length; i++)
            {
                gos[i].name = i == 0 ? "NpcMinds Nemesis" : "NpcMinds Foe";
                var serial = gos[i].GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
                if (serial != null)
                    UnityEngine.Object.DestroyImmediate(serial);
            }
            DaggerfallEntityBehaviour behaviour = leader.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour != null && behaviour.Entity != null)
            {
                behaviour.Entity.Name = n.Name;
                behaviour.Entity.OnDeath += entity => fell = true;
            }
            var spawner = new GameObject("NpcMinds Nemesis Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = false;
            spawner.MinDistance = 6f;
            spawner.MaxDistance = 16f;
            spawner.SetFoeGameObjects(gos);
            string first = n.Name.Split(' ')[0];
            NpcHud.Say(first + ": \"" + Taunt(n) + "\"", 6f);
            if (gos.Length > 1)
                NpcHud.Say(n.Name + " is not alone - " + (gos.Length - 1) + " more with " + (n.Key.Length > 0 ? "them" : "the gang") + ".", 5f);
        }

        /// <summary>The fight is on: did they fall, or did the player get away (left the area, slept, travelled)?</summary>
        static void Watch()
        {
            if (fell)
            {
                Defeated(active);
                active = null;
                leader = null;
                return;
            }
            if (leader != null && leader.activeInHierarchy)
                return;
            Escaped(active);
            active = null;
            leader = null;
        }

        static void Defeated(Nemesis n)
        {
            n.Dead = true;
            NpcHud.Say(n.Name + " falls. That feud is over.", 6f);
            NpcWorldStore.AddDeed("defeated " + n.Name + ", who had sworn revenge");
            NpcWorldStore.AddNews(n.Region, n.Town, "The stranger ended " + n.Name + " for good.");
            Note(n, n.Name + " is dead. The feud is over.");
            NpcProfile p = n.Key.Length > 0 ? NpcProfileStore.FindByKey(n.Key) : null;
            if (p != null)
            {
                p.Status = "dead";
                p.StatusUntilDay = -1;
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), p.Name + " died trying to avenge a loved one on the stranger.");
            }
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        static void Escaped(Nemesis n)
        {
            n.Level = Mathf.Min(MaxLevel, n.Level + 1);
            n.NextDay = NpcProfileStore.CurrentDay() + 3 + UnityEngine.Random.Range(0, 5);
            NpcWorldStore.AddGossip(NpcWorldStore.Town(n.Region, n.Town), n.Name + " was seen hiring blades and asking about the stranger.", 0);
            Note(n, n.Name + " got away - and will come back with more help.");
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Prompt line: townsfolk in their town have heard who hunts the player.</summary>
        public static void Describe(System.Text.StringBuilder sb, NpcProfile p)
        {
            foreach (Nemesis n in All)
                if (!n.Dead && n.Town == p.Town && n.Region == p.Region)
                    sb.Append("Word in town: ").Append(n.Name).Append(" is out for revenge on the player because ").Append(n.Why).Append(".\n");
        }

        static int Living()
        {
            return All.FindAll(x => !x.Dead).Count;
        }

        static string Taunt(Nemesis n)
        {
            if (n.Key.Length > 0)
                return "You took everything from me. Now I take everything from you!";
            string[] t = n.Level <= 1
                ? new[] { "Remember me, stranger? I remember you.", "Thought you'd seen the last of me?" }
                : new[] { "This time I brought friends.", "You won't get lucky twice. Take them!", "I've waited for this. No one walks away from me." };
            return t[UnityEngine.Random.Range(0, t.Length)];
        }

        static string Epithet(string foe)
        {
            switch (foe)
            {
                case "Thief": return " the Knife";
                case "Assassin": return " the Shade";
                case "Orc": case "OrcWarlord": return " Bloodtusk";
                case "Sorcerer": case "Mage": return " the Hexer";
                default: return " the Scarred";
            }
        }

        static void Note(Nemesis n, string text)
        {
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Enemy", n.Name, text);
        }
    }
}
