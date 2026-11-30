// NPC Minds - NPCs with ideas. Friends do not only wait for the player: they walk up with a plan of their own
// (explore a dungeon, get even with a rival, escort them to market, a pilgrimage) that becomes a real plan if accepted.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcProposals
    {
        const int MinOpinion = 35, DaysBetween = 4;
        const string Ask = ". Suggest it in your own words with where and when; if the stranger agrees, fill \"plan\" in your JSON.";

        /// <summary>The reason a friend walks up with a plan, or null.</summary>
        public static string Idea(NpcProfile p, System.Random rng)
        {
            int today = NpcProfileStore.CurrentDay();
            if (!NpcMindsConfig.Settings.AllowStories || p.Disposition < MinOpinion || today - p.ProposeDay < DaysBetween ||
                NpcPlan.Of(p.Key) != null || rng.Next(3) != 0)
                return null;
            var ideas = new List<string>();
            // Reason: F-propose-rival — coldest rival idea, not RelationTo first only.
            string rival = RivalName(p, rng);
            if (rival != null)
                ideas.Add("you have had enough of your rival " + rival + " and want the stranger's help to get even (shame them before " +
                          "the town, or talk to people who know " + rival + " to find out what they hide)");
            // Reason: every idea must be something a plan step can really do - a job (quest) the game sends to its own
            // place, or a walk to a real building in this town. No step travels to a named dungeon or another town.
            if (p.Skill >= 35 || p.Occupation == "adventurer" || p.Occupation == "hunter")
                ideas.Add("you heard of a dangerous place nearby worth clearing out, and want to give the stranger that job (a \"quest\" step - do not name the place, the job will show it)");
            if (p.HasShop || p.Occupation == "merchant" || p.Occupation == "farmer" || p.Occupation == "weaver")
                ideas.Add("you want the stranger to walk with you to a shop or tavern in this town where you have business, and you would pay a little for it");
            if (p.Occupation == "priest" || p.Personality.Contains("pious"))
                ideas.Add("you want to go to pray at the temple in this town and would feel safer with the stranger by your side");
            if (p.Occupation == "herbalist" || p.Occupation == "alchemist")
                ideas.Add("you need something precious brought back from a dangerous place and want to give the stranger that job (a \"retrieve\" quest step - do not name the place)");
            if (NpcRomance.IsBonded(p))
                ideas.Add("you want a day alone with your " + p.Bond + ": an outing together to a tavern or temple in this town");
            if (ideas.Count == 0)
                return null;
            p.ProposeDay = today;
            return "you came up with a plan and want the stranger in on it: " + ideas[rng.Next(ideas.Count)] + Ask;
        }

        /// <summary>F-propose-rival: name of coldest living rival for a proposal idea.</summary>
        public static string RivalName(NpcProfile p, System.Random rng)
        {
            if (p == null) return null;
            NpcProfile r = NpcRivalPick.Among(p, NpcProfileStore.AllInTown(p.Region, p.Town), rng);
            return r != null ? r.Name : null;
        }
    }
}
