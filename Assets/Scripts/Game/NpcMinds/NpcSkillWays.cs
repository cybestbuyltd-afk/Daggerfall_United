// NPC Minds - the way a skill is done (D21): every skill has a short "how". A beginner starts from the plain way of
// the skill's domain; a skill whose work is nothing like the rest of its domain (hunting is "grow", but nobody hunts by
// watching the soil) starts from a plain way of its own. The way has no effect by itself - only the level counts.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcSkillWays
    {
        // skill id -> the plain way a beginner starts from, where the domain's own does not fit the work.
        static readonly Dictionary<string, string> Starts = new Dictionary<string, string>
        {
            { "hunting", "Move slowly, keep downwind and watch for sign." },
            { "fishing", "Learn the water, and be still longer than the fish." },
            { "cooking", "Taste as it cooks, and keep the fire lower than seems needful." },
            { "alchemy", "Weigh every part twice, and write down what was mixed." },
            { "smithing", "Read the colour of the iron, and strike while it holds its heat." },
            { "armouring", "Read the colour of the iron, and strike while it holds its heat." },
            { "mining", "Follow the seam, and shore up before digging on." },
            { "sneaking", "Go softly, keep to the shadow and know the way out first." },
        };

        /// <summary>The plain way a beginner starts this skill from.</summary>
        public static string Start(string name, string domain)
        {
            string how;
            return Starts.TryGetValue(NpcSkills.IdOf(name), out how) ? how : NpcSkillBook.BasicHow(domain);
        }

        /// <summary>The way a new skill is written down with: the domain's plain way gives place to the skill's own.</summary>
        public static string For(string name, string domain, string how)
        {
            return string.IsNullOrEmpty(how) || how == NpcSkillBook.BasicHow(domain) ? Start(name, domain) : how;
        }

        /// <summary>True while they still do it the plain beginner's way (a teacher's or their own way may replace it).</summary>
        public static bool Plain(LearnedSkill s)
        {
            return s != null && (s.How == NpcSkillBook.BasicHow(s.Domain) || s.How == Start(s.Name, s.Domain));
        }

        /// <summary>A skill written down before the skill had a plain way of its own is put right the next time it is used.</summary>
        public static void Mend(LearnedSkill s)
        {
            if (s != null && s.How == NpcSkillBook.BasicHow(s.Domain))
                s.How = Start(s.Name, s.Domain);
        }
    }
}
