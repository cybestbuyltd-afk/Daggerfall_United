// NPC Minds - every foe the mod brings to life (sightings, leads, plan fights, nemesis gangs, bounty hunters) passes
// through here, so a story never overwhelms the player: a creature too strong for their level becomes the strongest
// one of the same kind that fits, a group's combined level stays near the player's own, and only a few of the mod's
// foes are alive at once.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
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
    public static class NpcFoeBalance
    {
        const int MaxAlive = 5;

        // Reason: weaker stand-ins ordered by level (EnemyBasics), one ladder per kind, so a told "werewolf" at level 1
        // becomes a beast, a "ghost" becomes a lesser undead - never a different kind of thing.
        static readonly MobileTypes[] Beasts = { MobileTypes.Rat, MobileTypes.GiantBat, MobileTypes.GrizzlyBear, MobileTypes.Spider,
            MobileTypes.SabertoothTiger, MobileTypes.Werewolf, MobileTypes.Wereboar, MobileTypes.GiantScorpion };
        // Daggerfall has no undead below level 9, so the weakest stand-in is a night creature, not a rat.
        static readonly MobileTypes[] Undead = { MobileTypes.GiantBat, MobileTypes.SkeletalWarrior, MobileTypes.Zombie, MobileTypes.Ghost,
            MobileTypes.Mummy, MobileTypes.Wraith, MobileTypes.Vampire, MobileTypes.Lich };
        static readonly MobileTypes[] Monsters = { MobileTypes.Imp, MobileTypes.Spriggan, MobileTypes.Orc, MobileTypes.Centaur,
            MobileTypes.Nymph, MobileTypes.OrcSergeant, MobileTypes.Harpy, MobileTypes.Giant, MobileTypes.OrcShaman, MobileTypes.Gargoyle,
            MobileTypes.OrcWarlord, MobileTypes.FrostDaedra, MobileTypes.FireDaedra, MobileTypes.Daedroth, MobileTypes.DaedraLord };

        static int PlayerLevel
        {
            get { return Mathf.Max(1, GameManager.Instance.PlayerEntity.Level); }
        }

        /// <summary>The creature's level; human classes (128+) match the player as the game scales them.</summary>
        public static int LevelOf(MobileTypes t)
        {
            if ((int)t >= 128)
                return PlayerLevel;
            MobileEnemy e;
            return DaggerfallWorkshop.Utility.EnemyBasics.GetEnemy(t, out e) ? Mathf.Max(1, e.Level) : 1;
        }

        /// <summary>The strongest single foe a player of this level should meet from a story: level 1 -> 3, 5 -> 8, 10 -> 14.</summary>
        public static int MaxFoeLevel()
        {
            int pl = PlayerLevel;
            return pl + 2 + pl / 5;
        }

        /// <summary>The told creature if the player can face it, else the strongest of the same kind that fits.</summary>
        public static MobileTypes Fit(MobileTypes t)
        {
            int max = MaxFoeLevel();
            if (LevelOf(t) <= max)
                return t;
            MobileTypes[] ladder = System.Array.IndexOf(Undead, t) >= 0 ? Undead : System.Array.IndexOf(Beasts, t) >= 0 ? Beasts : Monsters;
            MobileTypes best = ladder[0];
            foreach (MobileTypes c in ladder)
                if (LevelOf(c) <= max && LevelOf(c) >= LevelOf(best))
                    best = c;
            return best;
        }

        /// <summary>How many of this foe may come now (0 = wait, enough of the mod's foes are already about).</summary>
        public static int Count(MobileTypes t, int wanted)
        {
            int pl = PlayerLevel;
            // Reason: the group's combined level stays near the player's own (+2), so a fight is a challenge, not a wipe.
            int byLevel = Mathf.Max(1, (pl + 2) / LevelOf(t));
            int cap = pl < 4 ? 2 : pl < 10 ? 3 : 4;
            int room = MaxAlive - Alive();
            if (room <= 0)
                return 0;
            return Mathf.Max(1, Mathf.Min(Mathf.Min(wanted, byLevel), Mathf.Min(cap, room)));
        }

        // Reason: foes waiting in a FoeSpawner are inactive and FindObjectsOfType skips them, so the mod keeps its own list.
        static readonly System.Collections.Generic.List<GameObject> tracked = new System.Collections.Generic.List<GameObject>();
        const float GoneMetres = 400f;

        /// <summary>Registers foes the mod just created, so the alive cap counts them even before they are placed.</summary>
        public static void Track(GameObject[] gos)
        {
            NpcAttackNotice.Ours(gos);
            if (gos != null)
                foreach (GameObject g in gos)
                    if (g != null)
                        tracked.Add(g);
        }

        /// <summary>The mod's story foes still alive: not destroyed (scene change), not dead, not left far behind.</summary>
        public static int Alive()
        {
            Vector3 me = GameManager.Instance.PlayerObject.transform.position;
            tracked.RemoveAll(g =>
            {
                if (g == null)
                    return true;
                var b = g.GetComponent<DaggerfallEntityBehaviour>();
                if (b != null && b.Entity != null && b.Entity.CurrentHealth <= 0)
                    return true;
                return g.activeInHierarchy && Vector3.Distance(g.transform.position, me) > GoneMetres;
            });
            return tracked.Count;
        }

        // Reason: only foes with a mind and a tongue can beg, carry a purse or swear revenge - a beaten rat cannot.
        static readonly MobileTypes[] Speakers = { MobileTypes.Orc, MobileTypes.OrcSergeant, MobileTypes.OrcShaman, MobileTypes.OrcWarlord,
            MobileTypes.Centaur, MobileTypes.Giant, MobileTypes.Vampire, MobileTypes.VampireAncient, MobileTypes.Lich, MobileTypes.AncientLich,
            MobileTypes.Daedroth, MobileTypes.DaedraLord, MobileTypes.FireDaedra, MobileTypes.FrostDaedra, MobileTypes.DaedraSeducer };

        /// <summary>True for people (human classes, 128+) and the thinking monsters; false for beasts and mindless things.</summary>
        public static bool Speaks(MobileTypes t)
        {
            return (int)t >= 128 || System.Array.IndexOf(Speakers, t) >= 0;
        }

        /// <summary>Whether the foe a plan step names (as it is really spawned) can speak.</summary>
        public static bool Speaks(string foe)
        {
            return Speaks(Fit(NpcPlanParty.FoeType(foe)));
        }

        /// <summary>"giant bat" / "giant bats" from the creature type.</summary>
        public static string Label(MobileTypes t, int count)
        {
            string s = System.Text.RegularExpressions.Regex.Replace(t.ToString().Split('_')[0], "([a-z])([A-Z])", "$1 $2").ToLowerInvariant();
            if (count <= 1)
                return ("aeiou".IndexOf(s[0]) >= 0 ? "an " : "a ") + s;
            return s.EndsWith("f") ? s.Substring(0, s.Length - 1) + "ves" : s.EndsWith("y") ? s.Substring(0, s.Length - 1) + "ies" : s + "s";
        }

        // #region agent log
        public static void Log(string where, MobileTypes told, MobileTypes fit, int wanted, int count)
        {
            NpcHandover.Dbg("H8", "foe balance", "{\"where\":" + NpcHandover.Q(where) + ",\"player\":" + PlayerLevel + ",\"told\":" + NpcHandover.Q(told.ToString()) +
                ",\"toldLvl\":" + LevelOf(told) + ",\"fit\":" + NpcHandover.Q(fit.ToString()) + ",\"fitLvl\":" + LevelOf(fit) + ",\"wanted\":" + wanted + ",\"count\":" + count + ",\"alive\":" + Alive() + "}");
        }
        // #endregion
    }
}
