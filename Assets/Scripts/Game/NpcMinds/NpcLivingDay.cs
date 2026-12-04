// NPC Minds - the town's day for what the Living World packs add. Each pack's part is carried out by the
// town's own people, one call per pack, so the day's order is in one place.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcLivingDay
    {
        /// <summary>What a person knows from the packs' side of life: a war of the province, their own company.</summary>
        public static void Describe(System.Text.StringBuilder sb, NpcProfile p)
        {
            NpcWarTime.Describe(sb, p);
            NpcCompany.Describe(sb, p);
            NpcBloodline.Describe(sb, p);
            NpcRoad.Describe(sb, p);
            NpcTastes.Describe(sb, p);
            NpcNerve.Describe(sb, p);
        }

        public static void Run(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            // Festivals: the people keep the calendar's holidays.
            NpcHoliday.Day(t, ts, folk, day);
            // Legends: word of the wider world reaches the town.
            NpcLegends.Day(t, folk, day);
            // Professions: a crafter who is good enough may finish a masterwork.
            NpcTradeWork.Day(t, folk, day);
            // Professions: the poor and idle carry for pay - porters, couriers, temple errands.
            NpcCarry.Day(t, ts, folk, day);
            // Factions: guild, order and temple members do what their faction does in public.
            NpcFactionDay.Day(t, folk, day);
            // Politics: a war of the province reaches the town as word, fear and drills.
            NpcWarTime.Day(t, folk, day);
            // Heroes: the rival agent of the Emperor is hosted when their road brings them here.
            NpcHeroVisit.Day(t, folk, day);
            // Parties: the town's own fighters band together and take the guild board's contracts.
            NpcCompany.Day(t, ts, folk, day);
            // Night Crimes: the town's own tempted people break in by night, the night watch may catch them.
            NpcNightCrime.Day(t, ts, folk, day);
            // Vampires: one of the town's own may be of the region's vampire house, and feeds by night.
            NpcBloodline.Day(t, ts, folk, day);
            // Witches: the region's covens gather; those of the town who are drawn go out to them.
            NpcCoven.Day(t, ts, folk, day);
            // World Builder: what the player built in town with the builder is noted by the town.
            NpcBuilt.Day(t, ts, folk, day);
        }
    }
}