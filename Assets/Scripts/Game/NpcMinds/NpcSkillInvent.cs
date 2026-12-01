// NPC Minds - skills nobody taught (D21): a practised person works out a way of their own - a technique grown out
// of one skill, or two skills of different kinds put together. In the player's town the AI may name and word it
// (NpcSkillAi); everywhere else these tables do. Either way the game decides the domain, so the new skill can only
// do what the simulation can carry out, and it starts at the bottom like any other.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillInvent
    {
        const int MaxMade = 3;          // Reason: bounded (spec 31) - a few ideas of their own in a lifetime
        const int DaysBetween = 15;
        public const string FromSelf = "working it out themself";

        // domain -> "Name|how" techniques a practised hand may arrive at
        static readonly Dictionary<string, string[]> Techniques = new Dictionary<string, string[]>
        {
            { "grow", new[] { "Seed saving|Keep the seed of the best plants dry in clay and sow that first.", "Companion planting|Set the tall crop to shade the tender one and beans to feed them both.",
                              "Frost guarding|Cover the rows with straw when the evening sky is clear and still.", "Water channelling|Cut a shallow ditch along the slope so the rain stays in the field." } },
            { "gather", new[] { "Reading the hillside|Look where the green changes; what is wanted grows or lies at the edge of it.", "Root cellaring|Lay what was gathered in dry sand in the dark and it keeps till spring.",
                                "Careful cutting|Take one stem in three, so there is more to take next year." } },
            { "craft", new[] { "Pattern cutting|Cut a pattern from scrap first, then waste nothing of the good stuff.", "Slow tempering|Cool the work slowly in ash; it bends where the quick-cooled piece breaks.",
                               "Double stitching|Run the seam twice, the second a hair inside the first.", "Fine finishing|Go over the finished piece once more by daylight, never by lamp." } },
            { "build", new[] { "Dry-stone footing|Lay the footing without mortar on packed gravel, so water runs out of it.", "Scarf jointing|Join two beams along a long slope and peg them; it holds like one.",
                               "Roof pitching|Pitch the roof steeper than seems needful, and the snow slides off." } },
            { "trade", new[] { "Reading a buyer|Watch what they pick up twice; that is what they came for.", "Keeping tallies|Notch a stick for every sale, and count the sticks on the last day of the month.",
                               "Seasonal buying|Buy what nobody wants this season and keep it for the next." } },
            { "heal", new[] { "Poultice making|Crush the leaf warm, bind it on wet and change it at dawn and dusk.", "Bone setting|Pull the limb straight in one steady draw, then splint above and below.",
                              "Fever nursing|Cool cloths at the wrists and neck, and water by the spoonful all night." } },
            { "fight", new[] { "Shield footwork|Step with the blow, never against it, and the shield does half the work.", "Reading an opponent|Watch the hips, not the blade; the hips cannot lie.",
                               "Night watching|Stand with the lamp behind, and look beside a thing to see it in the dark." } },
            { "speak", new[] { "Plain speaking|Say the hard thing first and in few words; the rest goes easier.", "Storytelling|Begin in the middle, where something is already going wrong.",
                               "Peacemaking|Let each say their piece to the end, then ask what would make it right." } },
            { "teach", new[] { "Teaching by showing|Do it in front of them without a word, then hand over the tool.", "Asking instead of telling|Ask what they think went wrong before saying it." } },
            { "lore", new[] { "Record keeping|Write the day and the name first, and what happened in one line under it.", "Star reckoning|Find the still star and count the hand-spans from it to know the hour.",
                              "Old-tale gathering|Ask the oldest in a house what their grandmother told them, and write it the same night." } },
            { "explore", new[] { "Trail marking|Break a twig at shoulder height at every turning, pointing back.", "Weather reading|Smoke that lies flat and birds that fly low mean rain by evening.",
                                 "River fording|Cross where the water is widest and ripples; the narrow place is the deep one." } },
        };

        // two domains (in the order of NpcSkillBook.Domains) -> "Name|domain|how": what comes of putting them together
        static readonly Dictionary<string, string> Blends = new Dictionary<string, string>
        {
            { "grow+craft", "Preserving the harvest|craft|Salt, smoke or dry whatever cannot be eaten in a week." },
            { "grow+trade", "Market gardening|grow|Grow what fetches most by weight, and carry it in before the others." },
            { "grow+heal", "Growing healing herbs|gather|Give the herbs the poor dry corner; they are stronger for it." },
            { "gather+craft", "Dye making|craft|Boil bark and root with a rusty nail, and the colour holds." },
            { "gather+heal", "Remedy gathering|heal|Pick the leaf before it flowers and dry it out of the sun." },
            { "gather+explore", "Far foraging|gather|Go a day further than the others and take only the best." },
            { "craft+build", "Tool making|craft|Make the handle to the hand that will hold it." },
            { "craft+trade", "Making to order|trade|Ask what it is for before making it, and charge for the asking." },
            { "build+trade", "Costing a job|trade|Count every beam and nail before naming the price of a roof." },
            { "trade+speak", "Haggling|trade|Name a price a third too high, and give way slowly." },
            { "trade+explore", "Route finding|explore|Ask the carters which road was dry last week." },
            { "heal+speak", "Bedside comfort|heal|Sit down, take their hand and say what will be done, step by step." },
            { "heal+lore", "Remedy writing|lore|Write what was given, how much and what came of it." },
            { "fight+teach", "Drilling recruits|teach|Ten slow strokes done right, before one fast one." },
            { "fight+explore", "Scouting|explore|Go round, not through, and look back to see how the way will seem at night." },
            { "speak+teach", "Explaining plainly|teach|Say it with a thing they already know." },
            { "teach+lore", "Schooling|teach|One letter a day, written in sand." },
            { "speak+lore", "Reciting|speak|Learn it by walking, a line to every ten steps." },
        };

        /// <summary>Adds "work out a way of my own" when they are practised enough and it is not too soon after the last.</summary>
        public static void Options(List<SkillOption> all, NpcProfile p, LifeState l, int day)
        {
            List<LearnedSkill> mine = NpcSkills.Of(l);
            if (mine.Count >= NpcSkills.MaxPerPerson)
                return;
            int made = 0, last = -1;
            foreach (LearnedSkill s in mine)
                if (s.Made)
                {
                    made++;
                    last = Mathf.Max(last, s.Day);
                }
            LearnedSkill from = Source(l);
            if (from == null || made >= MaxMade || (last >= 0 && day - last < DaysBetween))
                return;
            string name, domain, how, parent;
            if (!Idea(l, from, new System.Random(day + from.Uses), out name, out domain, out how, out parent))
                return;
            all.Add(new SkillOption { Kind = "invent", Skill = from, Score = 20 + l.Curiosity / 3 + l.Ambition / 5 + (from.Level >= 45 ? 10 : 0) });
        }

        /// <summary>The skill an idea grows out of: their most practised one, used at least ten times.</summary>
        public static LearnedSkill Source(LifeState l)
        {
            LearnedSkill best = null;
            foreach (LearnedSkill s in NpcSkills.Of(l))
                if (!s.Told && s.Level >= 25 && s.Uses >= 10 && (best == null || s.Level > best.Level))
                    best = s;
            return best;
        }

        /// <summary>They work something out. In the player's town the AI is asked to name it; the tables answer otherwise.</summary>
        public static bool Invent(TownState t, NpcProfile p, LifeState l, LearnedSkill from, System.Random rng)
        {
            if (from == null)
                return false;
            string name, domain, how, parent;
            if (!Idea(l, from, rng, out name, out domain, out how, out parent))
                return false;
            if (NpcSkillAi.CanAsk(p))
            {
                // Reason: C# 5 - the lambda may not capture out-parameters, so the table's idea is copied first.
                string n = name, d = domain, h = how, par = parent;
                NpcSkillAi.Ask(p, l, from, delegate { Made(p, n, d, h, par, false); });
                return true;
            }
            return Made(p, name, domain, how, parent, false) != null;
        }

        /// <summary>The table's idea: two of their skills put together (sometimes), or a technique of the source skill.</summary>
        public static bool Idea(LifeState l, LearnedSkill from, System.Random rng, out string name, out string domain, out string how, out string parent)
        {
            name = domain = how = "";
            parent = from.Id;
            if (rng.Next(100) < 40)
                foreach (LearnedSkill other in NpcSkills.Of(l))
                {
                    if (other == from || other.Told || other.Level < 15 || other.Domain == from.Domain)
                        continue;
                    int a = Array.IndexOf(NpcSkillBook.Domains, from.Domain), b = Array.IndexOf(NpcSkillBook.Domains, other.Domain);
                    string row;
                    if (!Blends.TryGetValue(NpcSkillBook.Domains[Mathf.Min(a, b)] + "+" + NpcSkillBook.Domains[Mathf.Max(a, b)], out row))
                        continue;
                    string[] f = row.Split('|');
                    if (NpcSkills.Find(l, f[0]) != null)
                        continue;
                    name = f[0]; domain = f[1]; how = f[2];
                    return true;
                }
            string[] list;
            if (!Techniques.TryGetValue(from.Domain, out list))
                return false;
            int start = rng.Next(list.Length);
            for (int i = 0; i < list.Length; i++)
            {
                string row = list[(start + i) % list.Length];
                int bar = row.IndexOf('|');
                if (NpcSkills.Find(l, row.Substring(0, bar)) != null)
                    continue;
                name = row.Substring(0, bar); domain = from.Domain; how = row.Substring(bar + 1);
                return true;
            }
            return false;
        }

        /// <summary>The new skill is theirs: written into their book, remembered, and known in the town.</summary>
        public static LearnedSkill Made(NpcProfile p, string name, string domain, string how, string parent, bool byAi)
        {
            if (p == null || p.Status == "dead")
                return null;
            LifeState l = NpcSimStore.Life(p);
            if (NpcSkills.Find(l, name) != null)
                return null;
            LearnedSkill s = NpcSkills.Learn(p, l, name, domain, FromSelf, how, 0, false, true, parent);
            if (s == null)
                return null;
            NpcSkills.Gain(p, l, s, 10, true);
            NpcProfileStore.AddMemory(p, "I worked out a way of my own: " + s.Name + ". " + s.How);
            NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), p.Name + " worked out a new skill of their own: " + s.Name + ".");
            // #region agent log
            NpcHandover.Dbg("H266", "skill invented", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"skill\":" + NpcHandover.Q(s.Name) + ",\"domain\":" + NpcHandover.Q(domain) +
                ",\"parent\":" + NpcHandover.Q(parent) + ",\"ai\":" + NpcHandover.B(byAi) + ",\"how\":" + NpcHandover.Q(s.How) + "}");
            // #endregion
            return s;
        }
    }
}
