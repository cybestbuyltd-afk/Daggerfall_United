// NPC Minds - the skill book (D21): what one person can do, how well, and how they came by it. A skill may have any
// name - people work new ones out and the AI names them - but it always belongs to one of a few domains, and only
// the domain changes anything in the simulation. This file is the saved shape and the fixed tables.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    [Serializable]
    public class LearnedSkill
    {
        public string Id = "";                  // the name in lower case; unique within one person
        public string Name = "";                // "Farming", "Kitchen gardening", "Reading the river" - any name
        public string Domain = "";              // one of NpcSkillBook.Domains - the part that has an effect
        public int Level;                       // 0..100, always NpcSkillBook.LevelOf(Xp)
        public int Xp;                          // practice points (10 = one plain day of work)
        public int Peak;                        // best level ever reached (rust stops at half of it)
        public int Uses, Wins;                  // times put to use / times it went well
        public int UsesAt, WinsAt;              // the same counts when they last thought the skill over (NpcSkillThink)
        public string How = "";                 // the know-how in their own words (rewritten when they reflect)
        public string From = "";                // how they came by it: "years at the trade", "taught by Ana", ...
        public int Day = -1, LastDay = -1;      // clock days: learned / last used
        public string Parent = "";              // Id of the skill it grew out of ("" = none)
        public bool Told;                       // only heard how it is done; no effect until first tried
        public bool Made;                       // they worked it out themselves - nobody taught it
        public bool Trade;                      // the skill of the trade they follow now
        public float Part;                      // carry of the fraction a yield was raised or cut by
        public List<string> Notes = new List<string>();   // "day|what thinking it over taught them" (newest last)
    }

    /// <summary>A skill someone wrote down for the town: anyone may read it, and has then been told how it is done.</summary>
    [Serializable]
    public class WrittenSkill
    {
        public int Day = -1;
        public string AuthorKey = "", Author = "";
        public string Name = "", Domain = "", How = "";
        public int Level;                       // the author's level when they wrote it
        public int Readers;                     // how many have read it since
    }

    /// <summary>One class held at a town's guild hall (L14, NpcSkillHall).</summary>
    [Serializable]
    public class HallClass
    {
        public int Day = -1;
        public string MasterKey = "", Master = "", Skill = "", Domain = "";
        public List<string> Pupils = new List<string>();
        public int Paid;                        // gold the town paid the teacher (0 = they taught for nothing)
    }

    public static class NpcSkillBook
    {
        // Reason: an invented skill can only ever do what one of these does, so nothing the game cannot carry out.
        public static readonly string[] Domains = { "grow", "gather", "craft", "build", "trade", "heal", "fight", "speak", "teach", "lore", "explore" };

        static readonly string[] Ranks = { "beginner", "novice", "capable", "skilled", "expert", "master" };
        static readonly int[] RankFrom = { 0, 10, 25, 45, 65, 85 };

        // job -> "Skill name|domain"
        static readonly Dictionary<string, string> ByJob = new Dictionary<string, string>
        {
            { "farmer", "Farming|grow" }, { "fisher", "Fishing|grow" }, { "hunter", "Hunting|grow" },
            { "cook", "Cooking|craft" }, { "weaver", "Weaving|craft" }, { "tailor", "Tailoring|craft" },
            { "smith", "Smithing|craft" }, { "armourer", "Armouring|craft" }, { "jeweller", "Jewel work|craft" },
            { "alchemist", "Alchemy|craft" }, { "carpenter", "Carpentry|build" }, { "builder", "Building|build" },
            { "labourer", "Labouring|build" }, { "miner", "Mining|gather" }, { "herbalist", "Herb gathering|gather" },
            { "merchant", "Trading|trade" }, { "shop owner", "Shopkeeping|trade" }, { "banker", "Money lending|trade" },
            { "innkeeper", "Innkeeping|trade" }, { "guard", "Guard work|fight" }, { "adventurer", "Adventuring|fight" },
            { "priest", "Preaching|speak" }, { "courtier", "Courtly manners|speak" }, { "scholar", "Scholarship|lore" },
            { "guild member", "Guild craft|lore" }, { "healer", "Healing|heal" }, { "thief", "Sneaking|explore" },
        };

        // The plain know-how every beginner starts from; reflection rewrites it later (NpcSkillThink).
        static readonly Dictionary<string, string> Basics = new Dictionary<string, string>
        {
            { "grow", "Watch the weather and the ground, and work while the light lasts." },
            { "gather", "Know where it is found, take what is ripe and leave the rest to come again." },
            { "craft", "Measure before the cut, and keep the tools sharp." },
            { "build", "Set the footing true before anything goes on top of it." },
            { "trade", "Know what a thing cost before naming a price." },
            { "heal", "Clean the hurt first, then bind it and let it rest." },
            { "fight", "Keep the feet apart, the guard up and the eyes on their hands." },
            { "speak", "Listen first; say the plain thing kindly." },
            { "teach", "Show it once slowly, then let them try and fail." },
            { "lore", "Read it twice and write down what was not understood." },
            { "explore", "Mark the way back before going further." },
        };

        public static bool IsDomain(string d)
        {
            return !string.IsNullOrEmpty(d) && Array.IndexOf(Domains, d) >= 0;
        }

        // Reason: the AI often answers with a word of its own ("hunt", "combat", "social") for one of the game's domains.
        // The game still decides: a word listed here is read as that domain, any other word is refused.
        static readonly string[] Alias =
        {
            "grow:farm farming garden gardening planting husbandry herding",
            "gather:hunt hunting fish fishing forage foraging track tracking trapping",
            "craft:cook cooking smith smithing weave weaving brew brewing make making sew sewing carve carving mend mending",
            "build:building construction masonry carpentry",
            "trade:commerce business sell selling barter bargaining market haggling",
            "heal:healing medicine remedy remedies care nursing",
            "fight:combat fighting defence defense war guard guarding",
            "speak:speech social talk talking persuasion persuade rhetoric negotiation",
            "teach:teaching training instruction",
            "lore:knowledge learning study writing reading history",
            "explore:travel scouting exploration exploring pathfinding",
        };

        /// <summary>The game's domain for a word the AI used, or "" when it is none of them.</summary>
        public static string Domain(string raw)
        {
            string d = (raw ?? "").Trim().ToLowerInvariant();
            if (IsDomain(d))
                return d;
            foreach (string row in Alias)
            {
                int colon = row.IndexOf(':');
                if (d.Length > 0 && Array.IndexOf(row.Substring(colon + 1).Split(' '), d) >= 0)
                    return row.Substring(0, colon);
            }
            return "";
        }

        /// <summary>The skill a trade is practised by. False for children and people without a trade.</summary>
        public static bool ForJob(string job, out string name, out string domain)
        {
            name = "";
            domain = "";
            if (string.IsNullOrEmpty(job) || job == "child")
                return false;
            string row;
            if (!ByJob.TryGetValue(job, out row))
            {
                // Reason: trades people give themselves ("ratcatcher") still get a skill of that name, as a craft.
                name = char.ToUpperInvariant(job[0]) + job.Substring(1) + " work";
                domain = "craft";
                return true;
            }
            int bar = row.IndexOf('|');
            name = row.Substring(0, bar);
            domain = row.Substring(bar + 1);
            return true;
        }

        public static string BasicHow(string domain)
        {
            string how;
            return Basics.TryGetValue(domain ?? "", out how) ? how : "";
        }

        // Reason: quick first steps, slow mastery - 5 days make a novice, 100 a skilled hand, about 500 a master.
        public static int LevelOf(int xp)
        {
            return xp <= 0 ? 0 : Mathf.Min(100, (int)(4.5f * Mathf.Sqrt(xp / 10f)));
        }

        /// <summary>The fewest points that give this level (used to seed people who lived before the skill book).</summary>
        public static int XpFor(int level)
        {
            if (level <= 0)
                return 0;
            float d = Mathf.Min(100, level) / 4.5f;
            int xp = Mathf.CeilToInt(d * d * 10f);
            while (LevelOf(xp) < Mathf.Min(100, level))
                xp++;
            return xp;
        }

        public static int Rank(int level)
        {
            int r = 0;
            for (int i = 0; i < RankFrom.Length; i++)
                if (level >= RankFrom[i])
                    r = i;
            return r;
        }

        public static string Word(int level)
        {
            return Ranks[Rank(level)];
        }

        public const float MaxGain = 0.25f;

        // Reason: bounded (spec 31) - a beginner makes a twentieth less than a plain hand (level 17), a master a
        // quarter more. Small on purpose: the town's food and coin were balanced before skills had levels.
        public static float Factor(int level)
        {
            return 0.95f + Mathf.Clamp(level, 0, 100) * 0.003f;
        }

        /// <summary>The same as a whole number for counts (building progress, days of healing): about -max/5 .. +max.</summary>
        public static int Edge(int level, int max)
        {
            return Mathf.RoundToInt((Factor(level) - 1f) * max / MaxGain);
        }

        /// <summary>"grown skilled at Farming" - the words for reaching a rank, after "I have" or "Name has".</summary>
        public static string Reached(int level, string skill)
        {
            string word = Word(level);
            return (word == "master" ? "become a master of " : word == "expert" ? "become an expert at "
                  : word == "novice" ? "got past the first steps of " : "grown " + word + " at ") + skill;
        }
    }
}
