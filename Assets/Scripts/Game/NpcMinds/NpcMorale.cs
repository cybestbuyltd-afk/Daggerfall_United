// NPC Minds - companion morale. A travelling companion's nerve rises with every kill and falls when they are
// hurt, outnumbered or see the player near death. Broken, they flee home; inspired, they shrug off wounds.
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcMorale
    {
        const float Every = 2f, Crowd = 15f;
        const int Broken = 15, Shaken = 35, Inspired = 80, KillBoost = 8;

        static float next;
        static int lastBand = 1;   // 0 shaken, 1 steady, 2 inspired

        public static int Value
        {
            get
            {
                WorldState w = NpcWorldStore.World;
                if (w.CompanionMorale < 0)
                {
                    NpcProfile p = NpcCompanion.Current;
                    // Reason: T3.06 - companion nerve starts from disposition, skill and courage trait.
                    int trait = 0;
                    if (p != null)
                    {
                        LifeState life = NpcSimStore.Life(p);
                        if (life != null)
                            trait = (life.Courage - 50) / 5;
                    }
                    w.CompanionMorale = Mathf.Clamp(50 + (p != null ? p.Disposition / 4 + p.Skill / 5 + trait : 0), 20, 90);
                }
                return w.CompanionMorale;
            }
            private set { NpcWorldStore.World.CompanionMorale = Mathf.Clamp(value, 0, 100); }
        }

        public static void OnHired()
        {
            NpcWorldStore.World.CompanionMorale = -1;
            lastBand = 1;
        }

        public static void OnKill()
        {
            Value = Value + KillBoost;
        }

        public static void Tick()
        {
            if (!NpcCompanion.Active || Time.realtimeSinceStartup < next || GameManager.IsGamePaused)
                return;
            next = Time.realtimeSinceStartup + Every;
            GameObject ally = NpcCompanion.AllyObject;
            NpcProfile p = NpcCompanion.Current;
            if (ally == null || p == null)
                return;
            DaggerfallEntityBehaviour b = ally.GetComponent<DaggerfallEntityBehaviour>();
            DaggerfallEntity e = b != null ? b.Entity : null;
            if (e == null || e.MaxHealth <= 0)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int foes = Foes(ally.transform.position);
            int change = foes == 0 ? (Value < 50 + p.Disposition / 4 ? 1 : 0) : 0;
            if (e.CurrentHealth < e.MaxHealth * 0.35f) change -= 5;
            if (foes >= 4) change -= 3;
            if (pe.CurrentHealth < pe.MaxHealth * 0.25f) change -= 3;
            Value = Value + change;

            int band = Value <= Shaken ? 0 : Value >= Inspired ? 2 : 1;
            string first = p.Name.Split(' ')[0];
            if (Value <= Broken && foes > 0)
            {
                NpcHud.Say(first + ": \"I can't - forgive me!\" " + first + " flees the fight.", 5f);
                NpcWorldStore.World.CompanionMorale = -1;
                NpcCompanion.Dismiss("I lost my nerve in a fight and ran. I am ashamed.");
                return;
            }
            if (band != lastBand && foes > 0)
                NpcHud.Say(first + ": \"" + (band == 0 ? "There are too many of them!" : band == 2 ? "Ha! Is that all they have?" : "Steady... steady.") + "\"", 3f);
            lastBand = band;
            // Reason: an inspired fighter keeps going - a little health back each tick while the fight lasts.
            if (band == 2 && foes > 0)
                e.CurrentHealth = Mathf.Min(e.MaxHealth, e.CurrentHealth + Mathf.Max(1, e.MaxHealth / 50));
        }

        static int Foes(Vector3 at)
        {
            int n = 0;
            foreach (EnemyMotor m in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyMotors())
                if (NpcMonsterTalk.IsFoe(m) && Vector3.Distance(m.transform.position, at) < Crowd) n++;
            return n;
        }

        /// <summary>How the companion feels, for their prompt.</summary>
        public static string Mood()
        {
            int v = Value;
            return v <= Shaken ? "shaken and close to running" : v >= Inspired ? "fearless, riding high on victory" : "steady";
        }
    }
}
