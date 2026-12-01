// NPC Minds - skill checks, part 6: selling (L10), children's lessons (L11), the people teach the player (L12).
// Run inside NpcChordSandbox; the one real request for a lesson is made before it, by the launcher.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        // 36. Selling is a skill: a practised seller takes more at the stall, a craftsman who keeps one learns to sell,
        // a day without customers is a use that came to nothing, and a practised shopkeeper gives less away.
        static void Stall(TownSim ts, NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            var kept = new List<LearnedSkill>(NpcSkills.Of(l));
            string job = p.Occupation, shop = p.ShopName;
            bool had = p.HasShop;
            int till = p.ShopAccount, purse = ts.Purse, gold = p.Gold;
            List<string> staff = p.ShopWorkers == null ? null : new List<string>(p.ShopWorkers);
            try
            {
                // Reason: a smith with a stall - their trade is a craft, so selling is a skill beside it.
                p.Occupation = "smith";
                p.HasShop = true;
                p.ShopName = p.Name + "'s stall";
                int plain = Takes(ts, p, l, 0), master = Takes(ts, p, l, 100);
                l.Skills.RemoveAll(x => x.Domain == "trade");
                ts.Purse = 1000;
                NpcBusiness.Day(p, ts, new System.Random(7));
                LearnedSkill keep = NpcSkills.Find(l, NpcSkillStall.Keeping);
                bool began = keep != null && keep.Uses == 1 && keep.Wins == 1 && keep.From == "selling at " + p.ShopName && keep.Xp == 5;
                ts.Purse = 0;
                NpcBusiness.Day(p, ts, new System.Random(8));
                bool bad = keep != null && keep.Uses == 2 && keep.Wins == 1 && keep.Xp == 5 && ts.Purse == 0;
                // The purse bounds it: a master asks for no more than the customers have.
                l.Skills.RemoveAll(x => x.Domain == "trade");
                int none = NpcSkillStall.Takings(p, 6, 100), lowNone = NpcSkillStall.Lowest(p, 100);
                NpcSkills.Learn(p, l, "Haggling", "trade", "years of it", NpcSkillBook.BasicHow("trade"), 100, false, false, "");
                int rich = NpcSkillStall.Takings(p, 6, 100), tight = NpcSkillStall.Takings(p, 6, 8), bare = NpcSkillStall.Takings(p, 6, 6);
                int lowMaster = NpcSkillStall.Lowest(p, 100);
                // Selling to the player is practice, begun under a name of its own when they have no selling skill yet.
                l.Skills.RemoveAll(x => x.Domain == "trade");
                NpcSimStore.State.Today.RemoveAll(e => e.Contains("sellskill|"));
                NpcSkillStall.SoldTo(p, 95, 100);
                LearnedSkill counter = NpcSkills.Find(l, NpcSkillStall.Counter);
                bool sold = counter != null && counter.Uses == 1 && counter.Xp == 6 && counter.From == "selling to " + NpcProfileStore.PlayerName();
                for (int i = 0; i < 10; i++)
                    NpcSkillStall.SoldTo(p, 100, 100);
                bool capped = counter != null && counter.Xp == 24;
                Check("selling is a skill: it fills the till, is learned at the stall, and holds the price",
                      master - plain == 5 * TripCount && began && bad && none == 5 && rich == 10 && tight == 8 && bare == 6 &&
                      lowNone == 90 && lowMaster == 97 && sold && capped,
                      p.Name + " kept a stall for " + TripCount + " days: the customers left " + plain + " gold with no skill at selling, " + master +
                      " as a master (the same days); a smith with a stall began \"" + (keep == null ? "" : keep.Name) + "\" " + (keep == null ? "" : keep.From) +
                      "=" + began + ", a day nobody could pay counted as come to nothing=" + bad + "; takings of 6: plain hand " + none + ", master " + rich +
                      ", master with 8 in the purse " + tight + ", with 6 " + bare + "; bargaining over a thing of 100 gold: least " + lowNone +
                      ", from a master " + lowMaster + "; a sale to the player began \"" + (counter == null ? "" : counter.Name) + "\"=" + sold +
                      ", ten more that day stopped at " + (counter == null ? 0 : counter.Xp) + " points=" + capped);
            }
            finally
            {
                p.Occupation = job;
                p.HasShop = had;
                p.ShopName = shop;
                p.ShopAccount = till;
                p.ShopWorkers = staff;
                // Reason: the test stall may have taken somebody on; they are let go with it.
                foreach (NpcProfile w in NpcProfileStore.AllInTown(p.Region, p.Town))
                    if (w.EmployerKey == p.Key && (staff == null || !staff.Contains(w.Key)))
                    {
                        w.EmployerKey = "";
                        w.WageDay = 0;
                    }
                p.Gold = gold;
                ts.Purse = purse;
                l.Skills.Clear();
                l.Skills.AddRange(kept);
            }
        }

        // 37. A child shown the family's trade begins it in a book of their own and goes on with it as far as their
        // years allow; teaching is practice, a practised teacher passes more on; grown up, they start from it.
        static void ChildLessons(NpcProfile kid, NpcProfile adult)
        {
            LifeState kl = NpcSimStore.Life(kid), al = NpcSimStore.Life(adult);
            var keptK = new List<LearnedSkill>(NpcSkills.Of(kl));
            var keptA = new List<LearnedSkill>(NpcSkills.Of(al));
            var lessons = new List<string>(kl.Lessons);
            var mems = new List<string>(kid.Memories);
            var adultMems = new List<string>(adult.Memories);
            var recs = kid.MemoryRecords == null ? null : kid.MemoryRecords.ToArray();
            var adultRecs = adult.MemoryRecords == null ? null : adult.MemoryRecords.ToArray();
            string job = kid.Occupation, adultJob = adult.Occupation;
            int age = kid.Age, skill = kid.Skill, adultSkill = adult.Skill, days = kl.Xp;
            try
            {
                adult.Occupation = "farmer";
                adult.Skill = 60;
                al.Skills.Clear();
                LearnedSkill theirs = NpcSkills.Learn(adult, al, "Farming", "grow", "years at the trade", "Sow in rows, thin early, and rest one strip each season.", 60, false, false, "");
                theirs.Trade = true;
                kid.Occupation = "child";
                // Too young: the lesson is given and remembered, but no skill comes of it yet.
                int[] small = Lessons(kid, kl, adult, al, 4, 0, 1);
                LearnedSkill none = NpcSkills.Find(kl, "Farming");
                bool young = small[0] == 1 && none == null && small[3] == 1;
                // Ten years old: 5 years of learning = level 15 at most.
                int[] plain = Lessons(kid, kl, adult, al, 10, 0, 40), master = Lessons(kid, kl, adult, al, 10, 100, 40);
                LearnedSkill mine = NpcSkills.Find(kl, "Farming");
                bool book = mine != null && mine.From == "taught by " + adult.Name && mine.How == theirs.How && mine.Level == 15 && !mine.Told;
                // Never past the teacher.
                theirs.Xp = NpcSkillBook.XpFor(5);
                theirs.Level = 5;
                int[] low = Lessons(kid, kl, adult, al, 14, 0, 40);
                // Grown up and taking up that trade: the same skill, now their trade.
                theirs.Xp = NpcSkillBook.XpFor(60);
                theirs.Level = 60;
                Lessons(kid, kl, adult, al, 14, 0, 60);
                LearnedSkill child = NpcSkills.Find(kl, "Farming");
                int asChild = child == null ? 0 : child.Level;
                kid.Age = 16;
                kid.Occupation = "farmer";
                // Reason: the stand-in for the child is a grown person; their own working days are not the child's.
                kl.Xp = 0;
                LearnedSkill grown = NpcSkills.Trade(kid, kl);
                bool took = grown != null && grown == child && grown.Trade && grown.Level == asChild && asChild == 25 && grown.From == "taught by " + adult.Name;
                Check("a child learns the family's trade lesson by lesson, and teaching them is practice",
                      young && book && plain[0] == 1 && master[0] == 1 && plain[1] == 15 && master[1] == 15 && master[2] < plain[2] &&
                      plain[3] == plain[2] && master[4] > plain[4] && low[1] == 4 && took,
                      adult.Name + " (Farming 60) taught " + kid.Name + ": at 4 years old the lesson is remembered but no skill comes of it=" + young +
                      "; at 10 the child reached Farming " + plain[1] + " (the most at that age) after " + plain[2] + " lessons from a plain teacher, " + master[2] +
                      " from a master at teaching; told of once (" + plain[0] + " lesson line), the teacher practised " + plain[3] + " times and no more once the child could take no more in" +
                      "; the first lesson left the child's old skill number at " + plain[4] + " / " + master[4] + "; the book says \"" + (mine == null ? "" : mine.From) +
                      "\", way \"" + (mine == null ? "" : mine.How) + "\"=" + book + "; from a teacher of level 5 the child stops at " + low[1] +
                      "; at 16, taking up farming, the trade's skill is the same one at " + (grown == null ? 0 : grown.Level) + " (was " + asChild + ")=" + took);
            }
            finally
            {
                kid.Occupation = job;
                kid.Age = age;
                kid.Skill = skill;
                adult.Occupation = adultJob;
                adult.Skill = adultSkill;
                kl.Skills.Clear();
                kl.Skills.AddRange(keptK);
                al.Skills.Clear();
                al.Skills.AddRange(keptA);
                kl.Lessons.Clear();
                kl.Lessons.AddRange(lessons);
                kl.Xp = days;
                kid.Memories.Clear();
                kid.Memories.AddRange(mems);
                adult.Memories.Clear();
                adult.Memories.AddRange(adultMems);
                if (recs != null)
                {
                    kid.MemoryRecords.Clear();
                    kid.MemoryRecords.AddRange(recs);
                }
                if (adultRecs != null)
                {
                    adult.MemoryRecords.Clear();
                    adult.MemoryRecords.AddRange(adultRecs);
                }
            }
        }

        /// <summary>A fresh child of this age gets up to n lessons from the adult (teaching at this level). Returns lesson
        /// lines told of, the child's level, lessons until nothing more came of them, times the teacher practised, and
        /// the child's old Skill number after the first lesson.</summary>
        static int[] Lessons(NpcProfile kid, LifeState kl, NpcProfile adult, LifeState al, int age, int teach, int n)
        {
            kid.Age = age;
            kid.Skill = 5;
            kl.Skills.Clear();
            kl.Lessons.RemoveAll(x => x.Contains("ways of a farmer"));
            al.Skills.RemoveAll(x => x.Domain == "teach");
            if (teach > 0)
                NpcSkills.Learn(adult, al, "Schooling", "teach", "years of it", NpcSkillBook.BasicHow("teach"), teach, false, false, "");
            int[] r = new int[5];
            for (int i = 0; i < n; i++)
            {
                LearnedSkill before = NpcSkills.Find(kl, "Farming");
                int xp = before == null ? -1 : before.Xp;
                NpcChildLearn.TeachNow(kid, adult);
                if (i == 0)
                    r[4] = kid.Skill;
                LearnedSkill now = NpcSkills.Find(kl, "Farming");
                if (now != null && now.Xp != xp)
                    r[2] = i + 1;
            }
            r[0] = kl.Lessons.FindAll(x => x.Contains("ways of a farmer")).Count;
            LearnedSkill s = NpcSkills.Find(kl, "Farming"), t = NpcSkills.Best(al, "teach");
            r[1] = s == null ? 0 : s.Level;
            r[3] = t == null ? 0 : t.Uses;
            return r;
        }

        // 38. The people teach the player: only what they can really do, once a day, and it is practice for both;
        // asked who is good at something they are given the town's skilled hands.
        static void TeachesPlayer(NpcProfile p, NpcProfile other)
        {
            LifeState l = NpcSimStore.Life(p), ol = NpcSimStore.Life(other);
            var kept = new List<LearnedSkill>(NpcSkills.Of(l));
            var keptO = new List<LearnedSkill>(NpcSkills.Of(ol));
            var mems = new List<string>(p.Memories);
            var recs = p.MemoryRecords == null ? null : p.MemoryRecords.ToArray();
            string job = p.Occupation, otherJob = other.Occupation;
            DaggerfallWorkshop.Game.Entity.PlayerEntity pe = DaggerfallWorkshop.Game.GameManager.Instance.PlayerEntity;
            short[] uses = (short[])pe.SkillUses.Clone();
            int trade = (int)DaggerfallConnect.DFCareer.Skills.Mercantile;
            try
            {
                p.Occupation = "merchant";
                other.Occupation = "smith";
                l.Skills.Clear();
                ol.Skills.Clear();
                NpcSimStore.State.Today.RemoveAll(e => e.Contains("taughtplayer|"));
                LearnedSkill trading = NpcSkills.Learn(p, l, "Trading", "trade", "years at the trade", "Never name the price first.", 60, false, false, "");
                trading.Trade = true;
                NpcSkills.Learn(p, l, "Kitchen gardening", "grow", "teaching themself", NpcSkillBook.BasicHow("grow"), 50, false, false, "");
                NpcSkills.Learn(p, l, "Brawling", "fight", "a fight", NpcSkillBook.BasicHow("fight"), 10, false, false, "");
                NpcSkills.Learn(p, l, "Bee keeping", "grow", "a talk with somebody", "Set the hive facing the morning sun.", 0, true, false, "");
                LearnedSkill smith = NpcSkills.Learn(other, ol, "Smithing", "craft", "years at the trade", NpcSkillBook.BasicHow("craft"), 70, false, false, "");
                smith.Trade = true;
                string who = NpcSkillAsk.Truth(p, "Who is the best smith here? Is there anyone who could teach me?");
                string ask = NpcSkillAsk.Truth(p, "Could you teach me how you trade?");
                bool told = who.Contains(other.Name + " (smith): Smithing - " + NpcSkillBook.Word(70)) && !who.Contains(p.Name + " (") &&
                            ask.Contains("Trading (you are " + NpcSkillBook.Word(60)) && ask.Contains("Never name the price first.") && ask.Contains("Kitchen gardening") &&
                            !ask.Contains("Brawling") && !ask.Contains("Bee keeping") && NpcSkillAsk.Truth(p, "Fine weather today, is it not?").Length == 0;
                string first = Lesson(p, "Trading"), again = Lesson(p, "Trading");
                int gained = pe.SkillUses[trade] - uses[trade];
                LearnedSkill teaching = NpcSkills.Find(l, "Teaching");
                bool lesson = first.Contains(p.Name + " showed you how they do Trading: \"Never name the price first.\"") && first.Contains("You have practised") &&
                              gained == 5 && again.Length == 0 && teaching != null && teaching.Uses == 1 &&
                              Mem(p, "I showed " + NpcProfileStore.PlayerName() + " how I do Trading.");
                // What cannot be true comes to nothing: told only, barely begun, not theirs at all.
                NpcSimStore.State.Today.RemoveAll(e => e.Contains("taughtplayer|"));
                string bees = Lesson(p, "Bee keeping"), brawl = Lesson(p, "Brawling"), dragons = Lesson(p, "Dragon taming");
                // A skill the game has no like of for the player is shown all the same - only the practice is the teacher's.
                string garden = Lesson(p, "Kitchen gardening");
                bool honest = bees.Length == 0 && brawl.Length == 0 && dragons.Length == 0 && garden.Contains("showed you how they do Kitchen gardening") &&
                              !garden.Contains("You have practised") && pe.SkillUses[trade] - uses[trade] == 5 && teaching != null && teaching.Uses == 2;
                Check("the people teach the player what they can really do, once a day", told && lesson && honest,
                      p.Name + " (Trading 60, Kitchen gardening 50, Brawling 10, told of Bee keeping) asked who is the best smith is given \"" + other.Name +
                      " (smith): Smithing\" and asked for a lesson only Trading and Kitchen gardening=" + told + "; the lesson: " + first + " - the player's " +
                      "Mercantile practice +" + gained + ", a second lesson the same day gives nothing=" + (again.Length == 0) + ", the teacher practised teaching and remembers it=" + lesson +
                      "; Bee keeping (only told), Brawling (a beginner) and Dragon taming (not theirs) are not taught, Kitchen gardening is shown without any gain for the player=" + honest);
            }
            finally
            {
                pe.SkillUses = uses;
                NpcSimStore.State.Today.RemoveAll(e => e.Contains("taughtplayer|"));
                p.Occupation = job;
                other.Occupation = otherJob;
                l.Skills.Clear();
                l.Skills.AddRange(kept);
                ol.Skills.Clear();
                ol.Skills.AddRange(keptO);
                p.Memories.Clear();
                p.Memories.AddRange(mems);
                if (recs != null)
                {
                    p.MemoryRecords.Clear();
                    p.MemoryRecords.AddRange(recs);
                }
            }
        }

        public const string LessonLine = "You are good at what you do, and I would like to learn from you. Could you teach me? Show me how you do your work.";

        /// <summary>The AI's reply to the player asking a real person for a lesson (null = the AI is off); set by the launcher.</summary>
        public static NpcReply LessonReply;
        static string lessonKey = "", lessonWhy = "the launcher did not ask";

        /// <summary>The launcher's third request: the player asks the person of this town who thinks best of them, and
        /// has something to show, for a lesson. Built on a copy of the town; the answer is only kept.</summary>
        public static bool AskLesson(string region, string town, Action<NpcReply> done)
        {
            bool sent = false;
            NpcChordSandbox.Run(delegate
            {
                NpcMindsSettings s = NpcMindsConfig.Settings;
                NpcProfile p = null;
                foreach (NpcProfile x in NpcProfileStore.AllInTown(region, town))
                    if (NpcSkillUrge.Learner(x) && NpcSkillAsk.CanShow(x).Count > 0 && (p == null || x.Disposition > p.Disposition))
                        p = x;
                lessonWhy = p == null ? "nobody here is capable enough at anything yet to give a lesson" : "the AI is off or has no key";
                if (p == null || !s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
                    return "";
                lessonWhy = "no answer came";
                lessonKey = p.Key;
                sent = true;
                NpcBrain.Ask(p, NpcBrain.KindTalk, LessonLine, done);
                return "";
            });
            return sent;
        }

        // 39. The real thing: asked for a lesson, the AI names a skill the person really has - and the game gives it.
        // Reason: it runs before every other check - they change people's trades and books on the copy of the town,
        // and the answer was given for the person as they really are.
        static void AiLesson()
        {
            const string what = "asked for a lesson, the AI names a skill the person really has";
            if (LessonReply == null || !LessonReply.FromAi)
            {
                Say("check '" + what + "': NOT RUN - " + (LessonReply == null ? lessonWhy : "no AI answer: " + LessonReply.Error));
                return;
            }
            NpcProfile who = NpcProfileStore.FindByKey(lessonKey);
            List<LearnedSkill> can = NpcSkillAsk.CanShow(who);
            var names = new List<string>();
            foreach (LearnedSkill x in can)
                names.Add(x.Name + " " + x.Level);
            string said = NpcProfileStore.Clip(LessonReply.Say, 220);
            if (string.IsNullOrEmpty(LessonReply.Taught))
            {
                Say("check '" + what + "': NOT RUN - " + who.Name + " (could show " + string.Join(", ", names.ToArray()) + ") gave no lesson and answered \"" + said + "\"");
                return;
            }
            DaggerfallWorkshop.Game.Entity.PlayerEntity pe = DaggerfallWorkshop.Game.GameManager.Instance.PlayerEntity;
            short[] uses = (short[])pe.SkillUses.Clone();
            NpcSimStore.State.Today.RemoveAll(e => e.Contains("taughtplayer|"));
            string line = NpcSkillAsk.OnReply(who, LessonReply, LessonLine);
            pe.SkillUses = uses;
            Check(what, can.Exists(x => x.Id == NpcSkills.IdOf(LessonReply.Taught)) && line.Length > 0,
                  who.Name + " (" + who.Occupation + "; could show " + string.Join(", ", names.ToArray()) + ") answered \"" + said + "\" and marked taught=\"" +
                  LessonReply.Taught + "\" -> " + (line.Length > 0 ? line : "no lesson given"));
        }

        // 40. An answer of the AI that names a field twice is still read (it used to throw and leave the talk line busy).
        static void TwiceNamed()
        {
            const string twice = "Here you are: {\"say\":\"Gladly.\",\"taught\":\"\",\"mood\":\"calm\",\"claims\":[{\"kind\":\"a\",\"kind\":\"b\"}],\"taught\":\"Trading\",\"learned\":{\"skill\":\"Bee keeping\",\"skill\":\"\"},\"mood\":\"glad\"}";
            string error = "";
            NpcReply r = null;
            FullSerializer.fsData data;
            bool broken = true;
            try
            {
                r = NpcBrain.Parse(twice);
                broken = NpcJsonSafe.Parse("{\"say\":\"cut off", out data) || NpcJsonSafe.Parse("not json at all", out data) || NpcJsonSafe.Parse(null, out data);
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            Check("an answer that names a field twice is still read", r != null && error.Length == 0 && !broken && r.Say == "Gladly." && r.Taught == "Trading" &&
                  r.Mood == "glad" && r.LearnSkill == "Bee keeping",
                  error.Length > 0 ? "it threw: " + error
                                   : "say=\"" + (r == null ? "" : r.Say) + "\", taught=\"" + (r == null ? "" : r.Taught) + "\" (the later, filled one), mood=\"" + (r == null ? "" : r.Mood) +
                                     "\", learned skill=\"" + (r == null ? "" : r.LearnSkill) + "\" (the later one is empty, the first is kept); cut-off or no JSON is refused without an error=" + !broken);
        }

        // 41. The years a person has lived count: the trade of their life starts from them, an old book is put right.
        static void Years(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            var kept = new List<LearnedSkill>(NpcSkills.Of(l));
            string job = p.Occupation;
            int age = p.Age, skill = p.Skill, days = l.Xp;
            try
            {
                p.Occupation = "weaver";
                p.Skill = 20;
                l.Xp = 0;
                int[] at = new int[4];
                string[] from = new string[4];
                int[] ages = { 50, 18, -1, 80 };
                for (int i = 0; i < ages.Length; i++)
                {
                    p.Age = ages[i];
                    l.Skills.Clear();
                    LearnedSkill s = NpcSkills.Trade(p, l);
                    at[i] = s == null ? -1 : s.Level;
                    from[i] = s == null ? "" : s.From;
                }
                // A book written before: the weaver of 50 was put down as a novice; a changed trade is left alone.
                p.Age = 50;
                l.Skills.Clear();
                LearnedSkill old = NpcSkills.Learn(p, l, "Weaving", "craft", "their work at the trade", NpcSkillBook.BasicHow("craft"), 12, false, false, "");
                old.Trade = true;
                LearnedSkill mended = NpcSkills.Trade(p, l);
                bool put = mended == old && old.Level == 40 && old.From == "years at the trade";
                l.Skills.Clear();
                LearnedSkill changed = NpcSkills.Learn(p, l, "Weaving", "craft", "taking up the trade", NpcSkillBook.BasicHow("craft"), 12, false, false, "");
                changed.Trade = true;
                bool left = NpcSkills.Trade(p, l) == changed && changed.Level == 12 && changed.From == "taking up the trade";
                Check("the years a person has lived count toward the trade of their life",
                      at[0] == 40 && from[0] == "years at the trade" && at[1] == 12 && from[1] == "their work at the trade" && at[2] == 12 && at[3] == 40 && put && left,
                      p.Name + " as a weaver with the old skill number 20: at 50 years old Weaving " + at[0] + " (" + NpcSkillBook.Word(at[0]) + ", from " + from[0] + "), at 18 " + at[1] +
                      " (from " + from[1] + "), age unknown " + at[2] + ", at 80 " + at[3] + " (years alone make nobody skilled); an old book that had the weaver of 50 at 12 is put right=" + put +
                      ", a trade taken up later is left as it is=" + left);
            }
            finally
            {
                p.Occupation = job;
                p.Age = age;
                p.Skill = skill;
                l.Xp = days;
                l.Skills.Clear();
                l.Skills.AddRange(kept);
            }
        }

        static string Lesson(NpcProfile p, string skill)
        {
            var r = new NpcReply();
            r.Taught = skill;
            return NpcSkillAsk.OnReply(p, r, "Could you teach me how you do that?");
        }

        /// <summary>The same seeded days at the stall with a full purse; returns what the customers paid in all.</summary>
        static int Takes(TownSim ts, NpcProfile p, LifeState l, int level)
        {
            int paid = 0;
            for (int i = 0; i < TripCount; i++)
            {
                l.Skills.RemoveAll(x => x.Domain == "trade");
                if (level > 0)
                    NpcSkills.Learn(p, l, "Haggling", "trade", "years of it", NpcSkillBook.BasicHow("trade"), level, false, false, "");
                ts.Purse = 1000;
                NpcBusiness.Day(p, ts, new System.Random(500 + i));
                paid += 1000 - ts.Purse;
            }
            return paid;
        }
    }
}
