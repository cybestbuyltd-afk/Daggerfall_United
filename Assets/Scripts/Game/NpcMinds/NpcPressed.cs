// NPC Minds - being asked the same thing again is a feeling, and the feeling follows the person.
// A short-tempered person wears out fast. A patient one answers the same truth again and stays civil.
// The words are still theirs. This only decides how the question lands, and it never writes a line for them.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPressed
    {
        static string noted;

        /// <summary>How many times this exact line was already said in the talk (the line being asked now is not in it yet).</summary>
        public static int Times(NpcProfile p, string line)
        {
            if (p == null || p.Chat == null || string.IsNullOrEmpty(line))
                return 0;
            string want = "Player: " + line.Trim();
            int n = 0;
            for (int i = 0; i < p.Chat.Count; i++)
                if (string.Equals(p.Chat[i], want, System.StringComparison.OrdinalIgnoreCase))
                    n++;
            return n;
        }

        /// <summary>When the same question comes again, the choice follows patience and sociability. Null when it is the first time.
        /// Changes nothing that is saved.</summary>
        public static NpcStance.Stand Weigh(NpcProfile p, LifeState l, NpcStance.Stand s, string line)
        {
            int times = Times(p, line);
            if (times <= 0 || p == null || s == null)
                return null;
            int patience = l != null && l.Patience >= 0 ? Mathf.Clamp(l.Patience, 0, 100) : 50;
            int sociable = l != null && l.Sociability >= 0 ? l.Sociability : 50;
            int heat = 100 - patience;
            int rise = times * heat / 25;
            if (sociable >= 70)
                rise = rise * 2 / 3;
            string nature = patience < 40 ? "you have little patience, so this wears on you quickly"
                          : patience >= 70 ? "you are patient, so one more asking does not make you angry"
                          : "you are only so patient";
            if (rise >= 16 || (times >= 2 && patience < 40))
                return NpcStance.Choose(s, NpcStance.End,
                    nature + "; they have asked this again and again and you have had enough. Do not answer it. One short sentence in your own words, then the talk is over. Add no new fact, no goods and no biography");
            if (rise >= 6 || patience < 50)
                return NpcStance.Choose(s, NpcStance.Curt,
                    nature + "; they ask the same thing again and you are irritated. Answer the same truth in one short sentence. Invent nothing, offer nothing for sale, and do not recite your biography");
            return NpcStance.Choose(s, NpcStance.Plain,
                nature + "; they ask again, so you say the same truth in other words. Add no new fact, no goods and no biography");
        }

        /// <summary>The feeling itself, once per asking. A patient person may feel nothing. A hot one does.</summary>
        public static void Note(NpcProfile p, string line)
        {
            int times = Times(p, line);
            if (p == null || times <= 0)
                return;
            string token = p.Key + "|" + times + "|" + (line ?? "").Trim();
            if (token == noted)
                return;
            noted = token;
            LifeState l = NpcSimStore.Life(p);
            int patience = l != null && l.Patience >= 0 ? Mathf.Clamp(l.Patience, 0, 100) : 50;
            int heat = 100 - patience;
            int rise = times * heat / 25;
            if (l != null && l.Sociability >= 70)
                rise = rise * 2 / 3;
            if (rise >= 8)
                NpcFeelings.Feel(p, 0, Mathf.Clamp(rise, 8, 30), 0, 0, 0, "asked the same thing again");
        }
    }
}
