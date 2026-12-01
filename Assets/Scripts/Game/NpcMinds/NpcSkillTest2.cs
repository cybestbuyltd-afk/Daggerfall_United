// NPC Minds - the skill book's checks, second part (D21): the urge to learn and what people do about it - a need
// starts a skill and the skill then feeds them, asking and being taught (or refused), writing, reading, trying,
// exploring, side skills used in spare time, and a month of a whole town. Run inside NpcChordSandbox.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        static int nextDay;

        static NpcProfile Pick(List<NpcProfile> able, int i)
        {
            return able[i % able.Count];
        }

        static bool Mem(NpcProfile p, string text)
        {
            return p.Memories.Exists(m => m.Contains(text));
        }

        /// <summary>Fed, rested, at home, with coin and a whole tool: nothing presses them.</summary>
        static LifeState Calm(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            p.Status = "home";
            p.Gold = Mathf.Max(p.Gold, 200);
            p.Fear = 0;
            l.Ailment = "";
            l.Hunger = 10;
            l.Food = 3;
            l.Energy = 80;
            l.Tool = 80;
            l.AvoidTown = "";
            l.IdleDays = 0;
            l.LearnUrge = 0;
            l.WantSkill = "";
            return l;
        }

        static void More(TownState t, List<NpcProfile> folk, List<NpcProfile> able)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            nextDay = NpcWorldStore.Today() + 20;
            foreach (NpcProfile p in able)
                Calm(p);
            UrgeGrows(ts, folk, Pick(able, 0), Pick(able, 1));
            NeedStartsSkill(t, ts, folk, able, Pick(able, 2));
            AskAndTaught(t, ts, folk, able, Pick(able, 3), Pick(able, 4));
            WriteReadTry(t, ts, Pick(able, 4), Pick(able, 5));
            Explores(t, ts, Pick(able, 6));
            SpareTime(ts, folk, Pick(able, 3), Pick(able, 5), Pick(able, 6));
            TownMonth(t, ts, folk, able);
        }

        // 8. The wish to learn grows every day - faster for the curious and ambitious, fastest under a need.
        static void UrgeGrows(TownSim ts, List<NpcProfile> folk, NpcProfile calm, NpcProfile keen)
        {
            LifeState cl = Calm(calm), kl = Calm(keen);
            cl.Curiosity = 20; cl.Ambition = 20;
            kl.Curiosity = 90; kl.Ambition = 90;
            int a = NpcSkillUrge.Rise(calm, cl, ts, folk), b = NpcSkillUrge.Rise(keen, kl, ts, folk);
            keen.Occupation = "weaver";
            kl.Skills.RemoveAll(x => x.Domain == "grow" || x.Domain == "gather");
            kl.Hunger = 80; kl.Food = 0; keen.Gold = 0;
            int c = NpcSkillUrge.Rise(keen, kl, ts, folk);
            Calm(keen);
            Check("the wish to learn grows daily - more for the curious, most under a need", a > 0 && a < b && b < c,
                  "a day adds " + a + " for the incurious, " + b + " for the curious and ambitious, " + c + " when they are also hungry with no way to get food");
        }

        // 9. A hungry person who cannot grow or gather starts a skill for it, and the skill then really feeds them.
        static void NeedStartsSkill(TownState t, TownSim ts, List<NpcProfile> folk, List<NpcProfile> able, NpcProfile p)
        {
            LifeState l = Calm(p);
            p.Occupation = "weaver";
            l.Skills.RemoveAll(x => x.Domain == "grow" || x.Domain == "gather");
            l.Hunger = 80; l.Food = 0; p.Gold = 0;
            ts.Farmland = Mathf.Max(ts.Farmland, 20);
            LearnedSkill s = null;
            int days = 0;
            // Reason: someone they ask may say no - then the urge comes back within days and they try another way.
            for (; s == null && days < 6; days++)
            {
                l.LearnUrge = NpcSkillUrge.Full;
                NpcSkillUrge.Day(t, folk, nextDay++, new System.Random(3 + days));
                s = NpcSkills.Best(l, "grow") ?? NpcSkills.Best(l, "gather");
            }
            int farm = ts.Farmland, herbs = ts.Herbs, meals = 0;
            for (int i = 0; s != null && i < 3; i++)
            {
                l.Food = 0;
                if (NpcSkillUse.Use(p, l, s, ts, folk, nextDay))
                    meals += l.Food;
            }
            int taken = (farm - ts.Farmland) + (herbs - ts.Herbs);
            Check("a need starts a skill, and the skill then feeds them from the town's land", s != null && !s.Trade && meals >= 3 && taken == 3 && l.LearnUrge == 0,
                  s == null ? p.Name + " learned nothing"
                            : p.Name + " (weaver, hungry, no coin) now has \"" + s.Name + "\" from " + s.From + " (day " + days + " of trying); 3 evenings gave " + meals + " meals and took " + taken + " from the town's land");
        }

        // 10. They ask someone they know; a willing teacher passes on their own way of doing it; an unwilling one says no.
        static void AskAndTaught(TownState t, TownSim ts, List<NpcProfile> folk, List<NpcProfile> able, NpcProfile learner, NpcProfile teacher)
        {
            LifeState l = Calm(learner), tl = Calm(teacher);
            const string how = "Twist three strands against the lay and wax the ends.";
            LearnedSkill rope = NpcSkills.Learn(teacher, tl, "Rope making", "craft", "years at it", how, 60, false, false, "");
            NpcTiesRich.Set(learner, teacher, 30, 70, 70, 0, 30, 0, "test");
            NpcTiesRich.Set(teacher, learner, 30, 70, 60, 0, 30, 0, "test");
            tl.Generosity = 80; tl.Patience = 80;
            l.Ambition = 20; l.Curiosity = 40; l.Sociability = 60;
            l.Skills.RemoveAll(x => x.Told);
            l.WantSkill = "Rope making";
            l.LearnUrge = NpcSkillUrge.Full;
            NpcSkillUrge.Day(t, folk, nextDay++, new System.Random(5));
            LearnedSkill got = NpcSkills.Find(l, "Rope making");
            int aff, trust, respect, fear, fam, oblig;
            NpcTiesRich.Get(learner, teacher, out aff, out trust, out respect, out fear, out fam, out oblig);
            bool taught = got != null && rope != null && got.From == "taught by " + teacher.Name && got.How == how && got.Level > 0 && !got.Told &&
                          NpcSkills.Best(tl, "teach") != null && Mem(learner, teacher.Name + " showed me how they do Rope making") &&
                          Mem(teacher, "I showed " + learner.Name + " how I do Rope making") && respect > 70 && l.WantSkill.Length == 0;
            Check("they ask someone they know and are taught that person's own way", taught,
                  got == null ? learner.Name + " did not learn it"
                              : learner.Name + " has \"" + got.Name + "\" level " + got.Level + ", " + got.From + ", way: " + got.How + " - respect for the teacher " + respect +
                                "; " + teacher.Name + " began \"" + (NpcSkills.Best(tl, "teach") == null ? "" : NpcSkills.Best(tl, "teach").Name) + "\"");

            // An unwilling teacher: nothing is learned, the asker remembers being turned away and still wants it
            NpcSkills.Learn(teacher, tl, "Net mending", "craft", "years at it", "Mend from the selvage inward.", 50, false, false, "");
            NpcTiesRich.Set(teacher, learner, -60, 10, 10, 0, 30, 0, "test");
            tl.Generosity = 0; tl.Patience = 0;
            int home = teacher.HomeKey;
            string spouse = teacher.Spouse;
            teacher.HomeKey = 0; teacher.Spouse = "";
            List<string> rel = new List<string>(teacher.Relations);
            teacher.Relations.Clear();
            bool done = NpcSkillActs.Ask(t, learner, l, teacher, NpcSkills.Find(tl, "Net mending"), new System.Random(1));
            teacher.HomeKey = home; teacher.Spouse = spouse; teacher.Relations.AddRange(rel);
            Check("a teacher who does not care for them says no, and nothing is learned", !done && NpcSkills.Find(l, "Net mending") == null &&
                  l.WantSkill == "Net mending" && Mem(learner, "to show me Net mending, but they had no time for me"),
                  "asked=" + !done + ", still wants \"" + l.WantSkill + "\", skills " + l.Skills.Count);
            l.WantSkill = "";
        }

        // 11. What is written down can be read; reading only tells how - it is theirs after the first real try.
        static void WriteReadTry(TownState t, TownSim ts, NpcProfile author, NpcProfile reader)
        {
            LifeState al = NpcSimStore.Life(author), rl = Calm(reader);
            LearnedSkill rope = NpcSkills.Find(al, "Rope making");
            bool wrote = NpcSkillActs.Write(t, ts, author, al, rope);
            WrittenSkill w = ts.SkillBook.Find(x => x.AuthorKey == author.Key && x.Name == "Rope making");
            rl.Skills.RemoveAll(x => x.Id == "rope making");
            bool read = w != null && NpcSkillActs.Read(reader, rl, w);
            LearnedSkill got = NpcSkills.Find(rl, "Rope making");
            var sb = new StringBuilder();
            NpcSkillShow.Describe(sb, reader);
            bool told = got != null && got.Told && got.Uses == 0 && got.From == "the writing of " + author.Name &&
                        sb.ToString().Contains("You were told how Rope making is done");
            bool tried = got != null && NpcSkillActs.Try(reader, rl, got, new System.Random(2));
            Check("a written skill can be read; reading only tells how, the first try makes it theirs",
                  wrote && read && told && tried && !got.Told && got.Uses == 1 && w.Readers == 1 && NpcSkills.Best(al, "lore") != null &&
                  Mem(reader, "I tried my hand at Rope making for the first time") && t.Journal.Exists(j => j.Contains(author.Name + " wrote down how they do Rope making")),
                  author.Name + " wrote=" + wrote + " (began \"" + (NpcSkills.Best(al, "lore") == null ? "" : NpcSkills.Best(al, "lore").Name) + "\"), " + reader.Name +
                  " read=" + read + " told=" + told + " tried=" + tried + (got == null ? "" : ", now level " + got.Level + " after " + got.Uses + " use"));
        }

        // 12. Walking the country round the town sometimes finds something the town can really use.
        static void Explores(TownState t, TownSim ts, NpcProfile p)
        {
            LifeState l = Calm(p);
            int before = ts.Herbs + ts.Timber + ts.Fish + ts.Stone, walks = 0;
            bool found = false;
            for (int i = 0; i < 30 && !found; i++)
            {
                l.Energy = 80;
                NpcSkillActs.Explore(t, ts, p, l, new System.Random(i + 11));
                walks++;
                found = Mem(p, "I walked the country round " + p.Town + " and found ");
            }
            int gain = ts.Herbs + ts.Timber + ts.Fish + ts.Stone - before;
            LearnedSkill s = NpcSkills.Best(l, "explore");
            Check("exploring is practised by walking, and a find is real", found && s != null && s.Uses >= walks && gain >= 2 && gain <= 5 &&
                  t.Journal.Exists(j => j.Contains(p.Name + " found ")),
                  p.Name + ": " + walks + " walks, \"" + (s == null ? "" : s.Name) + "\" level " + (s == null ? 0 : s.Level) + ", the town's pools grew by " + gain +
                  " - " + p.Memories[p.Memories.Count - 1]);
        }

        // 13. Side skills are used in spare time with a real effect: a worn tool mended, a hurt housemate up sooner.
        static void SpareTime(TownSim ts, List<NpcProfile> folk, NpcProfile crafter, NpcProfile carer, NpcProfile hurt)
        {
            LifeState cl = NpcSimStore.Life(crafter);
            LearnedSkill rope = NpcSkills.Find(cl, "Rope making");
            cl.Tool = 30;
            bool mended = rope != null && NpcSkillUse.Use(crafter, cl, rope, ts, folk, nextDay) && cl.Tool > 30;

            LifeState hl = Calm(carer);
            hl.Skills.RemoveAll(x => x.Domain == "heal");
            LearnedSkill tend = NpcSkills.Learn(carer, hl, "Tending the sick", "heal", "teaching themself", NpcSkillBook.BasicHow("heal"), 30, false, false, "");
            Calm(hurt);
            int home = hurt.HomeKey;
            hurt.HomeKey = carer.HomeKey = carer.HomeKey == 0 ? 990099 : carer.HomeKey;
            int day = NpcWorldStore.Today();
            // Reason: in a big town the carer may have other hurt kin - this check is about this one patient.
            foreach (NpcProfile q in folk)
                if (q != hurt && q != carer && q.Status == "injured" && NpcSkillUrge.Close(carer, q))
                    q.Status = "home";
            NpcAilment.Strike(hurt, day, "injury", 3);
            int until = hurt.StatusUntilDay;
            bool tended = tend != null && NpcSkillUse.Use(carer, hl, tend, ts, folk, day);
            int after = hurt.StatusUntilDay;
            Check("side skills are used in spare time with a real effect", mended && tended && after < until && Mem(hurt, carer.Name + " tended me while I lay hurt"),
                  crafter.Name + " mended a worn tool 30 -> " + cl.Tool + "; " + carer.Name + " tended " + hurt.Name + ", who is up " + (until - after) + " day(s) sooner");
            Calm(hurt);
            hurt.HomeKey = home;
        }

        // 14. A month of the whole town: people act on the urge by themselves, within the bounds.
        static void TownMonth(TownState t, TownSim ts, List<NpcProfile> folk, List<NpcProfile> able)
        {
            var had = new Dictionary<string, int>();
            int before = 0, xp0 = 0;
            foreach (NpcProfile p in able)
            {
                LifeState l = NpcSimStore.Life(p);
                had[p.Key] = l.Skills.Count;
                before += l.Skills.Count;
                foreach (LearnedSkill s in l.Skills)
                    xp0 += s.Uses;
            }
            int journal = t.Journal.Count;
            for (int d = 0; d < 30; d++)
                NpcSkillUrge.Day(t, folk, nextDay++, new System.Random(d * 17 + 3));
            int after = 0, xp1 = 0, most = 0, grew = 0;
            string sample = "";
            foreach (NpcProfile p in able)
            {
                LifeState l = NpcSimStore.Life(p);
                after += l.Skills.Count;
                most = Mathf.Max(most, l.Skills.Count);
                foreach (LearnedSkill s in l.Skills)
                    xp1 += s.Uses;
                if (l.Skills.Count > had[p.Key])
                {
                    grew++;
                    LearnedSkill last = l.Skills[l.Skills.Count - 1];
                    if (sample.Length < 260)
                        sample += p.Name + ": " + NpcSkillShow.Line(last) + "; ";
                }
            }
            Check("left alone for a month the town learns by itself, within the bounds", after > before && xp1 > xp0 && most <= NpcSkills.MaxPerPerson,
                  able.Count + " adults: " + before + " -> " + after + " skills (" + grew + " people learned something new, most " + most + " in one book), skills put to use " +
                  xp0 + " -> " + xp1 + " times, " + (t.Journal.Count - journal) + " lines in the town journal, " + ts.SkillBook.Count + " written down - " + sample);
        }
    }
}
