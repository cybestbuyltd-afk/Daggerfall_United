// NPC Minds - the skill book's checks, third part (D21): skills nobody taught (a technique, two skills put together,
// one the AI names), the bounds on them, thinking a skill over after failures and successes, and rust.
// Run inside NpcChordSandbox; the one AI request is made before it, by the launcher.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        /// <summary>The AI's raw answer for the first able adult ("" = AI off, "error: ..." = no answer); set by the launcher.</summary>
        public static string AiAnswer = "";
        static string aiKey = "";

        /// <summary>The request the launcher sends before the checks run: built on a copy, so nothing is changed.</summary>
        public static List<string[]> AiMessages(string region, string town)
        {
            List<string[]> messages = null;
            NpcChordSandbox.Run(delegate
            {
                NpcProfile p = NpcProfileStore.AllInTown(region, town).Find(x => NpcSkillUrge.Learner(x));
                if (p != null)
                {
                    LifeState l = NpcSimStore.Life(p);
                    LearnedSkill from = NpcSkills.Trade(p, l);
                    if (from != null)
                    {
                        aiKey = p.Key;
                        messages = NpcSkillAi.Messages(p, l, from);
                    }
                }
                return "";
            });
            return messages;
        }

        static LearnedSkill Farmer(NpcProfile p, int level, int uses)
        {
            LifeState l = Calm(p);
            p.Occupation = "farmer";
            l.Skills.Clear();
            LearnedSkill s = NpcSkills.Trade(p, l);
            s.Xp = NpcSkillBook.XpFor(level);
            s.Level = NpcSkillBook.LevelOf(s.Xp);
            s.Peak = s.Level;
            s.Uses = uses;
            s.Wins = uses;
            s.UsesAt = uses;
            s.WinsAt = uses;
            l.LastThinkDay = -1;
            return s;
        }

        static void Own(TownState t, List<NpcProfile> folk, List<NpcProfile> able)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            Technique(t, ts, folk, Pick(able, 0));
            Blend(t, Pick(able, 1));
            Bounds(ts, folk, Pick(able, 1));
            ThinksOver(folk, Pick(able, 2), Pick(able, 3));
            Rusts(Pick(able, 4));
        }

        static int Harvest(NpcProfile p, LifeState l, TownSim ts, int times)
        {
            int sum = 0;
            for (int i = 0; i < times; i++)
            {
                ts.Farmland = 500;
                l.Energy = 80;
                l.Tool = 100;
                sum += NpcSkills.AtTrade(p, l, NpcResources.HarvestFood(ts, "farmer", 1, l, p, new System.Random(300 + i)));
            }
            return sum;
        }

        // 15. A practised hand works out a technique of their own; it grows with the work and adds to what the work yields.
        static void Technique(TownState t, TownSim ts, List<NpcProfile> folk, NpcProfile p)
        {
            LearnedSkill farming = Farmer(p, 50, 30);
            LifeState l = NpcSimStore.Life(p);
            l.Curiosity = 90; l.Ambition = 80;
            bool offered = NpcSkillUrge.Options(p, l, ts, folk, nextDay).Exists(o => o.Kind == "invent" && o.Skill == farming);
            farming.Part = 0f;
            int plain = Harvest(p, l, ts, 60);
            // Reason: 99 never rolls "put two together" - with one skill there is nothing to put together anyway.
            bool done = NpcSkillInvent.Invent(t, p, l, farming, new System.Random(99));
            LearnedSkill own = l.Skills.Find(x => x.Made);
            int xp = own == null ? 0 : own.Xp;
            NpcSkills.Practice(p, l);
            bool grows = own != null && own.Xp == xp + 3;
            if (own != null)
            {
                own.Xp = NpcSkillBook.XpFor(80);
                own.Level = NpcSkillBook.LevelOf(own.Xp);
            }
            farming.Xp = NpcSkillBook.XpFor(50);
            farming.Level = NpcSkillBook.LevelOf(farming.Xp);
            farming.Part = 0f;
            int with = Harvest(p, l, ts, 60);
            Check("a practised person works out a technique of their own; it grows with the work and adds to it",
                  offered && done && own != null && own.Parent == farming.Id && own.Domain == "grow" && own.From == NpcSkillInvent.FromSelf && grows && with > plain &&
                  Mem(p, "I worked out a way of my own: " + own.Name) && t.Journal.Exists(j => j.Contains(p.Name + " worked out a new skill of their own: " + own.Name)),
                  own == null ? p.Name + " worked nothing out (offered=" + offered + ")"
                              : p.Name + " (Farming 50) worked out \"" + own.Name + "\": " + own.How + " - 60 harvests gave " + plain + " meals before, " + with +
                                " with the technique at level " + own.Level);
        }

        // 16. Two skills of different kinds put together make a new one.
        static void Blend(TownState t, NpcProfile p)
        {
            LearnedSkill farming = Farmer(p, 50, 30);
            LifeState l = NpcSimStore.Life(p);
            NpcSkills.Learn(p, l, "Trading", "trade", "years at it", NpcSkillBook.BasicHow("trade"), 30, false, false, "");
            string name = "", domain = "", how = "", parent = "";
            bool got = false;
            for (int seed = 0; seed < 40 && !got; seed++)
                got = NpcSkillInvent.Idea(l, farming, new System.Random(seed), out name, out domain, out how, out parent) && name == "Market gardening";
            LearnedSkill s = got ? NpcSkillInvent.Made(p, name, domain, how, parent, false) : null;
            Check("two skills of different kinds put together make a new one", s != null && s.Made && s.Domain == "grow" && s.Level > 0 && l.Skills.Count == 3,
                  s == null ? p.Name + ": no blend came up" : p.Name + " (Farming + Trading) worked out \"" + s.Name + "\" (" + s.Domain + "): " + s.How);
        }

        // 17. Bounded: not within fifteen days of the last idea, and no more than three in a lifetime.
        static void Bounds(TownSim ts, List<NpcProfile> folk, NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill farming = NpcSkills.Find(l, "Farming");
            int day = NpcWorldStore.Today();
            bool soon = NpcSkillUrge.Options(p, l, ts, folk, day + 5).Exists(o => o.Kind == "invent");
            bool later = NpcSkillUrge.Options(p, l, ts, folk, day + 16).Exists(o => o.Kind == "invent");
            NpcSkillInvent.Made(p, "Seed saving", "grow", "Keep the best seed dry.", farming.Id, false);
            NpcSkillInvent.Made(p, "Frost guarding", "grow", "Cover the rows with straw.", farming.Id, false);
            int made = l.Skills.FindAll(x => x.Made).Count;
            bool more = NpcSkillUrge.Options(p, l, ts, folk, day + 200).Exists(o => o.Kind == "invent");
            Check("own ideas are bounded: not within 15 days of the last, never more than three", !soon && later && made == 3 && !more,
                  "5 days after an idea: offered=" + soon + "; 16 days after: offered=" + later + "; with " + made + " ideas of their own: offered=" + more);
        }

        // 18. Thinking it over: failures change their way and send them to someone better; success finds a way of their own.
        static void ThinksOver(List<NpcProfile> folk, NpcProfile p, NpcProfile better)
        {
            LearnedSkill s = Farmer(p, 20, 10);
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill theirs = Farmer(better, 60, 50);
            NpcTiesRich.Set(p, better, 20, 60, 70, 0, 20, 0, "test");
            string basic = s.How;
            for (int i = 0; i < 4; i++)
                NpcSkills.Failed(p, l);
            NpcSkills.Practice(p, l);
            int day = NpcWorldStore.Today() + 300, level = s.Level;
            SkillOption o = NpcSkillUrge.Options(p, l, NpcSimStore.Town(p.Region, p.Town), folk, day).Find(x => x.Kind == "think");
            bool thought = o != null && o.Skill == s && NpcSkillThink.Think(p, l, s, folk, day);
            bool again = NpcSkillUrge.Options(p, l, NpcSimStore.Town(p.Region, p.Town), folk, day + 3).Exists(x => x.Kind == "think");
            bool failed = thought && s.How != basic && s.Notes.Count == 1 && s.Xp > NpcSkillBook.XpFor(20) + 10 && l.WantSkill == theirs.Name && l.LastThinkDay == day && !again &&
                          Mem(p, "I thought over my Farming. It came to nothing 4 times of 5, so I changed my way: " + s.How);

            // Success: a capable hand with the beginner's way finds one of their own
            LearnedSkill g = Farmer(better, 40, 10);
            LifeState bl = NpcSimStore.Life(better);
            string plain = g.How;
            for (int i = 0; i < 5; i++)
                NpcSkills.Practice(better, bl);
            bool well = NpcSkillThink.Think(better, bl, g, folk, day) && g.How != plain && Mem(better, "It went well 5 times of 5, and I have found a way of my own: " + g.How);
            Check("thinking a skill over: failure changes their way and sends them to a better hand; success finds a way of their own", failed && well,
                  p.Name + ": \"" + basic + "\" -> \"" + s.How + "\" after 4 of 5 came to nothing, now wants \"" + l.WantSkill + "\" from " + better.Name +
                  "; " + better.Name + " after 5 of 5: \"" + g.How + "\"");
            l.WantSkill = "";
        }

        // 19. What is not used goes rusty - down to half of its best, never further; the trade does not.
        static void Rusts(NpcProfile p)
        {
            LearnedSkill trade = Farmer(p, 40, 10);
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill side = NpcSkills.Learn(p, l, "Rope making", "craft", "years at it", "Twist three strands.", 40, false, false, "");
            int day = NpcWorldStore.Today();
            side.LastDay = day - 20;
            trade.LastDay = day - 400;
            NpcSkillThink.Rust(p, l, day);
            bool fresh = side.Level == 40;
            side.LastDay = day - 40;
            for (int i = 0; i < 600; i++)
                NpcSkillThink.Rust(p, l, day + i);
            Check("a side skill left unused goes rusty, down to half of its best; the trade does not", fresh && side.Level == 20 && side.Peak == 40 && trade.Level == 40 &&
                  Mem(p, "I have not used my Rope making in a long while"),
                  "20 days unused: level " + (fresh ? 40 : -1) + "; long unused: " + side.Level + " (best " + side.Peak + "); trade stays " + trade.Level);
        }

        // 20. The AI names a new skill; the game checks it, binds it to one of its domains and starts it at the bottom.
        static void AiNames(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            string name, domain, how;
            bool magic = NpcSkillAi.Read("{\"name\":\"Dragon riding\",\"domain\":\"magic\",\"how\":\"Sit behind the wings and hold on tight.\"}", l, out name, out domain, out how);
            bool digits = NpcSkillAi.Read("{\"name\":\"Trick 42\",\"domain\":\"craft\",\"how\":\"Do the thing the right way round.\"}", l, out name, out domain, out how);
            bool good = NpcSkillAi.Read("Here it is: {\"name\":\"bee keeping\",\"domain\":\"Grow\",\"how\":\"Smoke the hive at dusk and take only the outer combs.\"}", l, out name, out domain, out how);
            string n2, d2, h2;
            bool near = NpcSkillAi.Read("{\"name\":\"Tracking game trails\",\"domain\":\"hunt\",\"how\":\"Follow the smallest prints and keep the wind in your face.\"}", l, out n2, out d2, out h2);
            Check("an AI answer is checked: unknown domains and bad names are refused, a good one is taken", !magic && !digits && good && name == "Bee keeping" && domain == "grow" && near && d2 == "gather",
                  "magic domain taken=" + magic + ", name with digits taken=" + digits + ", good answer -> \"" + name + "\" (" + domain + "), the AI's own word \"hunt\" is read as \"" + d2 + "\"");
            if (string.IsNullOrEmpty(AiAnswer) || AiAnswer.StartsWith("error:"))
            {
                Say("check 'the AI names a new skill for a real person': NOT RUN - " + (string.IsNullOrEmpty(AiAnswer) ? "the AI is off or has no key" : AiAnswer));
                return;
            }
            // Reason: the answer was asked for this person as they really are, so it is given to them before any check changes them.
            NpcProfile first = NpcProfileStore.FindByKey(aiKey);
            LifeState fl = NpcSimStore.Life(first);
            LearnedSkill from = NpcSkills.Trade(first, fl);
            bool read = NpcSkillAi.Read(AiAnswer, fl, out name, out domain, out how);
            LearnedSkill s = read ? NpcSkillInvent.Made(first, name, domain, how, from.Id, true) : null;
            var sb = new StringBuilder();
            NpcSkillShow.Describe(sb, first);
            Check("the AI names a new skill for a real person", s != null && s.Made && s.Level > 0 && NpcSkillBook.IsDomain(s.Domain) && sb.ToString().Contains(s.Name),
                  s == null ? "unusable answer: " + NpcProfileStore.Clip(AiAnswer, 200)
                            : first.Name + " (" + first.Occupation + ", " + from.Name + ") worked out \"" + s.Name + "\" (" + s.Domain + "): " + s.How);
        }
    }
}
