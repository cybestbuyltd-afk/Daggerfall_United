// NPC Minds - speech before the council (D21). Whoever put a matter to the council speaks for it when it is voted
// on: a practised speaker moves the councillors a little, and speaking there is practice at speech. Only a vote
// that was really held counts, and "my words carried it" is said only when the same vote without them would have
// gone the other way.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillSpeech
    {
        public const string Council = "Speaking in council";
        /// <summary>A councillor is moved by the mover's speech level / this (a master: 16, against a roll of -15..15).</summary>
        public const int SwayPer = 6;

        // Reason: only someone who is there can speak - not the dead, the jailed, the away, or a mover who left town.
        static NpcProfile Mover(CouncilMotion m)
        {
            if (!NpcEconomy.On || m == null || string.IsNullOrEmpty(m.ByKey))
                return null;
            NpcProfile by = NpcProfileStore.FindByKey(m.ByKey);
            return by != null && SocietySim.CanAct(by) ? by : null;
        }

        /// <summary>What the mover's speech adds to this councillor's lean (NpcCouncil.Decide). Nobody sways themself.</summary>
        public static int Sway(NpcProfile voter, CouncilMotion m)
        {
            NpcProfile by = Mover(m);
            if (by == null || voter == null || voter.Key == by.Key)
                return 0;
            return NpcSkills.Level(by, "speak") / SwayPer;
        }

        /// <summary>The vote was held. plainYes = the ayes there would have been without the mover's speech.</summary>
        public static void Spoke(TownState t, CouncilMotion m, int plainYes)
        {
            NpcProfile by = Mover(m);
            int voted = m == null ? 0 : m.Yes + m.No;
            if (by == null || voted == 0 || by.Occupation == "child" || NpcPlayerCouncil.IsPlayerKey(by.Key))
                return;
            bool agreed = m.Yes > m.No;
            NpcSkills.Did(by, "speak", Council, "putting a matter before the council", 8, agreed);
            if (!agreed || plainYes > voted - plainYes)
                return;
            NpcWorldStore.Record(t, by.Name + " spoke for it before the council, and that is what carried it: " + m.Text + ".");
            NpcProfileStore.AddMemory(by, "The council was of two minds about what I put to it (" + m.Text + "). I spoke for it, and my words carried it.");
            // #region agent log
            NpcHandover.Dbg("H272", "speech carried the vote", "{\"by\":" + NpcHandover.Q(by.Name) + ",\"motion\":" + NpcHandover.Q(m.Text) +
                ",\"yes\":" + m.Yes + ",\"no\":" + m.No + ",\"plainYes\":" + plainYes + "}");
            // #endregion
        }
    }
}
