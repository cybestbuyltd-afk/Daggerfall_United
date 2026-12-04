// NPC Minds - the town's day for what the Living World packs add. Each pack's part is carried out by the
// town's own people, one call per pack, so the day's order is in one place.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcLivingDay
    {
        public static void Run(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            // Festivals: the people keep the calendar's holidays.
            NpcHoliday.Day(t, ts, folk, day);
            // Legends: word of the wider world reaches the town.
            NpcLegends.Day(t, folk, day);
            // Professions: a crafter who is good enough may finish a masterwork.
            NpcTradeWork.Day(t, folk, day);
        }
    }
}