// NPC Minds - the city watch near the player, counted for plans that call the guards.
// Reason: moved out of NpcPlanDeeds.cs to keep that file under 500 lines; NpcPlanDeeds.GuardsNear still answers.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPlanGuards
    {
        /// <summary>City watch near the player: patrolling guards on the street and watch soldiers.</summary>
        public static int Near(float meters)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerObject == null || gm.PlayerEnterExit.IsPlayerInside)
                return 0;
            Vector3 at = gm.PlayerObject.transform.position;
            int n = 0;
            foreach (GameObject go in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (go == null || !go.activeInHierarchy || Vector3.Distance(go.transform.position, at) > meters)
                    continue;
                MobilePersonNPC m = go.GetComponent<MobilePersonNPC>();
                if (m != null && m.IsGuard)
                    n++;
            }
            foreach (GameObject go in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveEnemyObjects())
            {
                if (go == null || !go.activeInHierarchy || Vector3.Distance(go.transform.position, at) > meters)
                    continue;
                DaggerfallWorkshop.Game.Entity.DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallWorkshop.Game.Entity.DaggerfallEntityBehaviour>();
                DaggerfallWorkshop.Game.Entity.EnemyEntity e = b != null ? b.Entity as DaggerfallWorkshop.Game.Entity.EnemyEntity : null;
                if (e != null && e.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch)
                    n++;
            }
            return n;
        }
    }
}
