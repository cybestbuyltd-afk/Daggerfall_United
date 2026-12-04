// NPC Minds - F-grow-parent: come-of-age trade prefers the warmer parent, not first Find.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-grow-parent: who a child copies a trade from at coming of age.</summary>
    public static class NpcGrowParentPick
    {
        static readonly string[] Trades = {
            "farmer", "hunter", "cook", "fisher", "labourer", "weaver", "herbalist", "smith", "merchant", "adventurer"
        };

        /// <summary>Among living parents, prefer warmest BallotLean from the youth.</summary>
        public static NpcProfile Among(NpcProfile youth, List<NpcProfile> folk)
        {
            if (youth == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == youth || o.Occupation == "child" || o.Status == "dead" ||
                    !NpcFamily.IsChildOf(youth, o))
                    continue;
                // Reason: F-grow-parent — first parent Find ignored warmth; warm parent steers the trade.
                int lean = NpcTiesRich.BallotLean(youth, o) + NpcTiesRich.BallotLean(o, youth);
                if (lean > bestScore)
                {
                    bestScore = lean;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>Apply come-of-age: warm parent trade when force or rng says so.</summary>
        public static void Apply(NpcProfile p, TownState t, List<NpcProfile> folk, System.Random rng, bool forceParentTrade)
        {
            if (p == null)
                return;
            NpcProfile parent = Among(p, folk);
            bool takeParent = parent != null && parent.Occupation != "guard" &&
                              (forceParentTrade || (rng != null && rng.Next(2) == 0));
            p.Occupation = takeParent ? parent.Occupation : Trades[rng.Next(Trades.Length)];
            p.Skill = SocietySim.StartingSkill(p.Occupation, rng);
            p.Gold = 20;
            p.Role = "";
            p.Protected = false;
            p.GrownDay = NpcWorldStore.Today();
            // Reason: Request M - the child's picture is outgrown; one grown body from this day on, for life.
            NpcLook.GrowUp(p);
            string text = p.Name + " came of age and took up the trade of " + p.Occupation +
                          (parent != null && parent.Occupation == p.Occupation
                              ? ", like " + parent.Name.Split(' ')[0] + " before them." : ".");
            if (t != null)
                NpcWorldStore.AddEvent(t, text);
            NpcProfileStore.AddMemory(p, "I am grown now. I work as " + NpcWords.A(p.Occupation) + ".");
            NpcCharacter.Grown(p);
        }
    }
}
