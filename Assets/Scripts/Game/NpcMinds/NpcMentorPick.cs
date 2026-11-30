// NPC Minds - F-mentor-pick: bind the warmest mentor–youth pair, not first specialist Find.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-mentor-pick: who takes whom as apprentice (heal + NpcApprentice).</summary>
    public static class NpcMentorPick
    {
        const int MentorMinXp = 25, MaxPerMentor = 1;

        static bool MentorOk(NpcProfile m, List<NpcProfile> folk)
        {
            if (m == null || !SocietySim.CanAct(m) || !NpcApprentice.IsSpecialist(m))
                return false;
            if (NpcSimStore.Life(m).Xp < MentorMinXp)
                return false;
            return NpcApprentice.CountMentees(folk, m) < MaxPerMentor;
        }

        static bool YouthOk(NpcProfile a, NpcProfile mentor)
        {
            if (a == null || a == mentor || !SocietySim.CanAct(a))
                return false;
            if (!string.IsNullOrEmpty(NpcSimStore.Life(a).Mentor) || NpcApprentice.IsSpecialist(a))
                return false;
            if (a.Occupation == "guard" || a.Age < 16 || a.Age > 35)
                return false;
            if (NpcSimStore.Life(a).Xp >= MentorMinXp + 20)
                return false;
            return true;
        }

        /// <summary>Best BindScore mentor–youth pair in town (optional noise).</summary>
        public static void BestPair(List<NpcProfile> folk, System.Random rng, out NpcProfile mentor, out NpcProfile youth)
        {
            mentor = null;
            youth = null;
            if (folk == null) return;
            int best = -1;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile m = folk[i];
                if (!MentorOk(m, folk)) continue;
                for (int j = 0; j < folk.Count; j++)
                {
                    NpcProfile a = folk[j];
                    if (!YouthOk(a, m)) continue;
                    // Reason: F-mentor-pick — first specialist Find ignored warmer mentor–youth fits.
                    int sc = NpcApprentice.BindScore(m, a);
                    int noise = rng != null ? rng.Next(0, 3) : 0;
                    int s = sc + noise;
                    if (s > best)
                    {
                        best = s;
                        mentor = m;
                        youth = a;
                    }
                }
            }
        }
    }
}
