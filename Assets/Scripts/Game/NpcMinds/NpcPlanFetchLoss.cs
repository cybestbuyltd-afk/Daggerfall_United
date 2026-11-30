// NPC Minds - fetch tasks that can be failed: what the player gathered and then sold or lost ends the task.
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static partial class NpcPlanFetch
    {
        static bool InWagon(PlanStep s)
        {
            var wagon = GameManager.Instance.PlayerEntity.WagonItems;
            return Outstanding(s).TrueForAll(t => wagon.Contains((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]));
        }

        /// <summary>The player sold or lost what they gathered: the task fails, and the owner feels let down.</summary>
        static void Lost(ActivePlan plan, PlanStep s)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner != null)
            {
                owner.Disposition = Mathf.Max(-100, owner.Disposition - 5);
                NpcProfileStore.AddMemory(owner, "The stranger found the " + s.Who + " I needed, but never brought them - sold or lost.");
            }
            // #region agent log
            NpcHandover.Dbg("H29", "fetch lost", "{\"npc\":" + NpcHandover.Q(plan.OwnerName) + ",\"items\":" + NpcHandover.Q(s.Who) + "}");
            // #endregion
            NpcPlan.Fail(plan, "You no longer have the " + s.Who + " - they were sold or lost.");
        }
    }
}
