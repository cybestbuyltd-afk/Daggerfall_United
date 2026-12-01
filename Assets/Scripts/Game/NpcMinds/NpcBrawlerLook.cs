// NPC Minds - a townsperson who fights keeps who they are: the fighter has the same gender as the person
// (a woman becomes a female fighter, a man a male one), and once calm the original walker comes back
// where the fight ended, with the same name, face, memories and opinion.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;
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
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcBrawlerLook
    {
        /// <summary>Re-applies the enemy setup with the person's gender. Call before the fighter is enabled.</summary>
        public static void MatchGender(GameObject go, MobileTypes type, NpcProfile p)
        {
            if (go == null || p == null || string.IsNullOrEmpty(p.Gender))
                return;
            SetupDemoEnemy setup = go.GetComponent<SetupDemoEnemy>();
            if (setup == null)
                return;
            MobileGender gender = p.Gender == "Female" ? MobileGender.Female : MobileGender.Male;
            try
            {
                // Reason: keep the side it was made on - allies (plan helpers, rescuers) must not turn hostile here.
                setup.ApplyEnemySettings(type, MobileReactions.Hostile, gender, 0, setup.AlliedToPlayer);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds fighter gender: " + ex.Message);
            }
            NpcFighterLook.Wear(go, p);
        }

        /// <summary>
        /// Brings the hidden street walker back where the fighter stood. Reason: the game reuses hidden walkers
        /// for new people, so they only come back if the walker is still the same person (same name).
        /// </summary>
        public static void RestoreWalker(MobilePersonNPC walker, string name, Vector3 where)
        {
            if (walker == null || walker.Motor == null || walker.NameNPC != name || !InUse(walker))
                return;
            GameObject go = walker.Motor.gameObject;
            go.transform.position = where;
            go.SetActive(true);
            GameObjectHelper.AlignBillboardToGround(go, new Vector2(0, 2f));
            try
            {
                walker.Motor.InitMotor();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds walker restore: " + ex.Message);
            }
        }

        /// <summary>False once the crowd has taken the walker back (night or out of range).</summary>
        // Reason: a recycled walker keeps its old name until the crowd re-rolls it on its next spawn; waking it then left a
        // walker the crowd counted as free, and it was teleported and given a new face in front of the player.
        static bool InUse(MobilePersonNPC walker)
        {
            PopulationManager pm = PoolOf(walker);
            if (pm == null)
                return true;
            foreach (PopulationManager.PoolItem it in pm.PopulationPool)
                if (it.npc == walker)
                    return it.active;
            return true;
        }

        // Reason: the walker is inactive while hidden, and GetComponentInParent skips inactive objects in this Unity.
        static PopulationManager PoolOf(MobilePersonNPC walker)
        {
            for (Transform t = walker.transform; t != null; t = t.parent)
            {
                PopulationManager pm = t.GetComponent<PopulationManager>();
                if (pm != null)
                    return pm;
            }
            return null;
        }

        /// <summary>Test: a hidden walker the crowd recycled stays hidden when the fight ends. Restores the pool slot.</summary>
        public static bool TestRecycled(MobilePersonNPC walker)
        {
            PopulationManager pm = PoolOf(walker);
            if (pm == null)
                return false;
            List<PopulationManager.PoolItem> pool = pm.PopulationPool;
            int i = pool.FindIndex(x => x.npc == walker);
            if (i < 0)
                return false;
            PopulationManager.PoolItem keep = pool[i];
            walker.Motor.gameObject.SetActive(false);
            PopulationManager.PoolItem freed = keep;
            freed.active = false;
            pool[i] = freed;
            RestoreWalker(walker, walker.NameNPC, walker.Motor.transform.position);
            bool stayed = !walker.Motor.gameObject.activeSelf;
            pool[i] = keep;
            walker.Motor.gameObject.SetActive(true);
            return stayed;
        }

        /// <summary>Everyone locked on the calmed fighter lets go of them.</summary>
        // Reason: DFU allies skip a pacified foe only when picking a new target; a watchman already on the herbalist kept
        // striking after she yielded and killed her, and her death was told as the stranger's doing.
        public static void ReleaseAttackers(GameObject fighter)
        {
            DaggerfallEntityBehaviour me = fighter != null ? fighter.GetComponent<DaggerfallEntityBehaviour>() : null;
            if (me == null)
                return;
            foreach (EnemySenses s in UnityEngine.Object.FindObjectsOfType<EnemySenses>())
            {
                if (s.Target == me)
                    s.Target = null;
                if (s.SecondaryTarget == me)
                    s.SecondaryTarget = null;
            }
        }
    }
}
