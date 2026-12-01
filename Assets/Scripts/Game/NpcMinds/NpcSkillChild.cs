// NPC Minds - children's lessons and the skill book (D21, L11). A child who is shown the family's trade at home
// begins that skill in a book of their own ("Farming - beginner, taught by <parent>") and goes on with it lesson by
// lesson, as far as a child of that age can and never past the one who teaches. Teaching a child is practice at
// teaching, and a practised teacher passes more on in one lesson. Taking up that trade when they come of age, they
// start from what they learned as a child (NpcSkills.Trade).
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillChild
    {
        const int FromAge = 6, PerYear = 3, ChildCap = 25, LessonPoints = 6, TeachPoints = 4, TeachEdge = 2;

        /// <summary>The most a child of this age can make of a trade: nothing before six, a capable hand at fourteen.</summary>
        public static int Cap(NpcProfile child)
        {
            return child == null ? 0 : Mathf.Clamp((child.Age - FromAge + 1) * PerYear, 0, ChildCap);
        }

        /// <summary>The adult taught a child something: practice at teaching. Returns what a practised teacher adds (0..2).</summary>
        public static int Taught(NpcProfile adult, NpcProfile child, string what)
        {
            if (!NpcEconomy.On || adult == null || child == null)
                return 0;
            LearnedSkill s = NpcSkills.Did(adult, "teach", "Teaching", "showing " + child.Name + " " + what, TeachPoints, true);
            return s == null ? 0 : Mathf.Max(0, NpcSkillBook.Edge(s.Level, TeachEdge));
        }

        /// <summary>A lesson in the adult's trade at home (NpcChildLearn.Teach): the first one, which is told of, and
        /// every later one. Returns the teacher's edge; 0 when a later lesson came to nothing because the child can
        /// take no more in for now (then nobody practised either).</summary>
        public static int AtHome(NpcProfile child, NpcProfile adult, bool first)
        {
            if (!NpcEconomy.On || child == null || adult == null)
                return 0;
            LifeState al = NpcSimStore.Life(adult), cl = NpcSimStore.Life(child);
            LearnedSkill theirs = NpcSkills.Trade(adult, al);
            // Reason: a child cannot be taught past the teacher, nor past what their years allow.
            int cap = theirs == null ? 0 : Mathf.Min(Cap(child), theirs.Level - 1);
            LearnedSkill mine = theirs == null ? null : NpcSkills.Find(cl, theirs.Name);
            string what = string.IsNullOrEmpty(adult.Occupation) ? "how they work" : "the ways of " + NpcWords.A(adult.Occupation);
            // Reason: the first lesson really was given (the child remembers it), so the adult practised teaching even
            // when the child is too small for a skill to come of it.
            if (cap <= 0 || (mine != null && mine.Level >= cap))
                return first ? Taught(adult, child, what) : 0;
            int edge = Taught(adult, child, what);
            if (mine == null)
                mine = NpcSkills.Learn(child, cl, theirs.Name, theirs.Domain, "taught by " + adult.Name, theirs.How, 0, false, false, "");
            if (mine == null)
                return edge;
            // Reason: the family's way of doing it passes on with the trade.
            if (NpcSkillWays.Plain(mine) && !string.IsNullOrEmpty(theirs.How))
                mine.How = theirs.How;
            int room = NpcSkillBook.XpFor(cap) - mine.Xp;
            NpcSkills.Gain(child, cl, mine, Mathf.Clamp(LessonPoints + 2 * edge, 1, Mathf.Max(1, room)), true);
            // #region agent log
            NpcHandover.Dbg("H274", "child lesson", "{\"child\":" + NpcHandover.Q(child.Name) + ",\"age\":" + child.Age + ",\"adult\":" + NpcHandover.Q(adult.Name) +
                ",\"skill\":" + NpcHandover.Q(mine.Name) + ",\"level\":" + mine.Level + ",\"cap\":" + cap + ",\"edge\":" + edge + "}");
            // #endregion
            return edge;
        }

        /// <summary>The old Skill number a first lesson leaves the child with: one step, more from a practised teacher,
        /// never past the teacher's own and never past a child's 25.</summary>
        public static int Step(NpcProfile child, NpcProfile adult, int edge)
        {
            if (child.Skill >= adult.Skill || child.Skill >= ChildCap)
                return child.Skill;
            return Mathf.Min(Mathf.Min(ChildCap, adult.Skill), child.Skill + 1 + Mathf.Max(0, edge));
        }
    }
}
