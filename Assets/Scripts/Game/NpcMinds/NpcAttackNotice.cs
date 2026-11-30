// NPC Minds - who attacked you and why. A foe that comes at the player out of nowhere (a night prowler, a quest's
// hired blade, a beast past the town walls) gets one plain line saying what it is and where it came from, and the
// town hears of it. Foes the mod sends itself are already announced by the system that sent them.
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Questing;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAttackNotice
    {
        static readonly HashSet<int> ours = new HashSet<int>();
        static readonly HashSet<int> told = new HashSet<int>();
        static float nextCheck;

        /// <summary>Foes a mod system spawned (raids, rescues, hunters, plan foes) - they were announced when sent.</summary>
        public static void Ours(GameObject[] gos)
        {
            if (gos != null)
                foreach (GameObject g in gos)
                    if (g != null)
                        ours.Add(g.GetInstanceID());
        }

        public static void Reset()
        {
            ours.Clear();
            told.Clear();
        }

        public static void Tick()
        {
            if (Time.time < nextCheck || GameManager.Instance.PlayerEntityBehaviour == null)
                return;
            nextCheck = Time.time + 1f;
            DaggerfallEntityBehaviour me = GameManager.Instance.PlayerEntityBehaviour;
            foreach (GameObject foe in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyObjects())
            {
                EnemySenses senses = foe.GetComponent<EnemySenses>();
                if (senses == null || senses.Target != me)
                    continue;
                int id = senses.gameObject.GetInstanceID();
                if (told.Contains(id))
                    continue;
                var b = senses.GetComponent<DaggerfallEntityBehaviour>();
                var enemy = b != null ? b.Entity as EnemyEntity : null;
                if (enemy == null || enemy.Team == MobileTeams.PlayerAlly || enemy.CurrentHealth <= 0)
                    continue;
                if (told.Count > 200)
                    told.Clear();
                told.Add(id);
                Explain(senses.gameObject, enemy);
            }
        }

        static void Explain(GameObject go, EnemyEntity enemy)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            string name = string.IsNullOrEmpty(enemy.Name) ? "a foe" : enemy.Name;
            string a = "A" + ("AEIOU".IndexOf(char.ToUpperInvariant(name[0])) >= 0 ? "n " : " ") + name;
            string town = gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            bool inTown = !pee.IsPlayerInside && gps.IsPlayerInLocationRect;
            int minute = (int)(DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime() % 1440);
            bool night = minute < 360 || minute > 1080;
            var qrb = go.GetComponent<QuestResourceBehaviour>();
            Quest quest = qrb != null ? qrb.TargetQuest : null;

            string source, line = null;
            if (ours.Contains(go.GetInstanceID()))
                source = "npcminds";
            else if (quest != null)
            {
                source = "quest";
                line = a + " comes at you - sent by the quest '" + quest.DisplayName + "'.";
            }
            else if (enemy.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch)
            {
                source = "watch";
                PlayerEntity.Crimes crime = GameManager.Instance.PlayerEntity.CrimeCommitted;
                line = "The city watch comes for you" + (crime != PlayerEntity.Crimes.None
                    ? " - you are wanted for " + crime.ToString().Replace('_', ' ').ToLowerInvariant() + "."
                    : ".");
            }
            else if (pee.IsPlayerInsideDungeon)
                source = "dungeon";
            else if (pee.IsPlayerInside)
            {
                source = "inside";
                line = a + " was lurking in here and comes at you.";
            }
            else if (inTown && night)
            {
                source = "night";
                line = a + " prowls " + town + " by night and comes for you.";
            }
            else if (!inTown)
            {
                source = "wilds";
                line = a + (town.Length > 0 ? " from the wilds beyond " + town + "'s walls" : " from the wilds") + " attacks you.";
            }
            else
            {
                source = "unknown";
                line = a + " attacks you in broad daylight in " + town + " - no one in town knows who sent it.";
            }

            // #region agent log
            NpcHandover.Dbg("H33", "attacker", "{\"name\":" + NpcHandover.Q(name) + ",\"source\":" + NpcHandover.Q(source) + ",\"town\":" + NpcHandover.Q(town) +
                ",\"inRect\":" + NpcHandover.B(gps.IsPlayerInLocationRect) + ",\"minute\":" + minute + ",\"quest\":" + NpcHandover.Q(quest != null ? quest.DisplayName : "") +
                ",\"go\":" + NpcHandover.Q(go.name) + ",\"parent\":" + NpcHandover.Q(go.transform.parent != null ? go.transform.parent.name : "") + "}");
            // #endregion
            if (line == null)
                return;
            NpcHud.Say(line, 5f);
            if (inTown && town.Length > 0 && source != "watch")
                NpcWorldStore.Record(NpcWorldStore.Town(gps.CurrentRegionName, town), a + " attacked the stranger in " + town + (night ? " at night." : " in daylight."));
        }
    }
}
