// NPC Minds - the skill book's own checks (D21), run by the "-npcskills" launch switch on a copy of the town the
// save stands in (NpcChordSandbox), so the live game is never changed. Each check is one "NPC skills" line.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        static List<string> lines;
        static int fails;

        public static string Run(string region, string town)
        {
            return NpcChordSandbox.Run(delegate { return RunAll(region, town); });
        }

        static string RunAll(string region, string town)
        {
            lines = new List<string>();
            fails = 0;
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            List<NpcProfile> able = folk.FindAll(p => SocietySim.CanAct(p) && p.Occupation != "child" && !NpcPlayerCouncil.IsPlayerKey(p.Key));
            Say(town + ", " + NpcDays.Full(NpcWorldStore.Today()) + ": " + folk.Count + " people, " + able.Count + " able adults");
            if (able.Count < 3)
            {
                Say("Result: NOT RUN - the save must stand in a town with at least three able adults");
                return string.Join("\n", lines.ToArray());
            }
            int simDay = NpcWorldStore.SimDay;
            try
            {
                AiLesson();
                TradeSkills(able);
                AiNames(able[2]);
                WorkPractises(t, folk, able);
                RankReached(able[0]);
                YieldByLevel(region, town, able[1]);
                LearnedByDoing(t, folk, able);
                Shown(able[0]);
                More(t, folk, able);
                Own(t, folk, able);
                Talks(t, folk, able);
                Fights(t, folk, able);
                SavedAndBack(able[0].Key);
            }
            catch (Exception ex)
            {
                Check("the checks ran without an error", false, ex.ToString());
            }
            finally
            {
                NpcWorldStore.SimDay = simDay;
            }
            Say("Result: " + (fails == 0 ? "ALL PASS" : fails + " FAILED"));
            return string.Join("\n", lines.ToArray());
        }

        static void Say(string text)
        {
            lines.Add(text);
        }

        static void Check(string what, bool ok, string detail)
        {
            if (!ok)
                fails++;
            lines.Add("check '" + what + "': " + (ok ? "PASS" : "FAIL") + " - " + detail);
        }

        static string Sign(NpcProfile p)
        {
            var sb = new StringBuilder();
            foreach (LearnedSkill s in NpcSkills.Of(NpcSimStore.Life(p)))
                sb.Append(s.Name).Append(':').Append(s.Domain).Append(':').Append(s.Level).Append(':').Append(s.Xp).Append(':')
                  .Append(s.From).Append(':').Append(s.How).Append(':').Append(s.Told).Append(':').Append(s.Notes.Count).Append("; ");
            return sb.ToString();
        }

        // 1. Everyone with a trade has its skill, at a level that follows the days they already worked.
        static void TradeSkills(List<NpcProfile> able)
        {
            int have = 0;
            string sample = "";
            foreach (NpcProfile p in able)
            {
                LifeState l = NpcSimStore.Life(p);
                LearnedSkill s = NpcSkills.Trade(p, l);
                if (s == null || !NpcSkillBook.IsDomain(s.Domain))
                    continue;
                have++;
                if (have <= 4)
                    sample += p.Name + " (" + p.Occupation + ", " + l.Xp + " days) " + s.Name + " " + s.Level + " " + NpcSkillBook.Word(s.Level) + "; ";
            }
            Check("everyone with a trade has its skill", have == able.Count, have + " of " + able.Count + " - " + sample);
        }

        // 2. Days of town life: whoever was paid for work practised the skill of their trade.
        static void WorkPractises(TownState t, List<NpcProfile> folk, List<NpcProfile> able)
        {
            var xp = new Dictionary<string, int>();
            var all = new Dictionary<string, int>();
            var worked = new Dictionary<string, int>();
            foreach (NpcProfile p in able)
            {
                LifeState l = NpcSimStore.Life(p);
                xp[p.Key] = NpcSkills.Trade(p, l).Xp;
                all[p.Key] = Practised(l);
                worked[p.Key] = l.Xp;
            }
            int today = NpcWorldStore.Today();
            for (int d = 1; d <= 5; d++)
            {
                NpcWorldStore.SimDay = today + d;
                NpcEconomy.Day(t, folk, today + d, new System.Random((today + d) * 13 + 5));
            }
            int workers = 0, rose = 0, wrong = 0;
            string sample = "";
            foreach (NpcProfile p in able)
            {
                LifeState l = NpcSimStore.Life(p);
                LearnedSkill s = NpcSkills.Trade(p, l);
                if (s == null || !xp.ContainsKey(p.Key))
                    continue;
                // Reason: a changed trade (the town took up land, a graduate) starts a new skill - its points are not a gain.
                bool same = s.Xp >= xp[p.Key];
                int days = l.Xp - worked[p.Key], gain = same ? s.Xp - xp[p.Key] : 0, total = Practised(l) - all[p.Key];
                if (days > 0)
                    workers++;
                if (days > 0 && total > 0)
                    rose++;
                // Reason: every day worked (at the trade, under a mentor, on a building) is practice at something; and
                // the trade's skill never rises on a day without work.
                bool bad = (days > 0 && total < days) || (gain > 0 && days <= 0);
                if (bad)
                {
                    wrong++;
                    sample = "WRONG " + p.Name + " (" + p.Occupation + ") " + s.Name + " +" + gain + ", all skills +" + total + " in " + days + " days; " + sample;
                }
                else if (gain > 0 && sample.Length < 150)
                    sample += p.Name + " " + s.Name + " +" + gain + " in " + days + " days (level " + s.Level + "); ";
            }
            NpcWorldStore.SimDay = -1;
            Check("a day's work practises the trade's skill, and only work does", workers > 0 && rose == workers && wrong == 0,
                  workers + " worked in 5 days, " + rose + " gained, " + wrong + " wrong - " + sample);
        }

        static int Practised(LifeState l)
        {
            int sum = 0;
            foreach (LearnedSkill x in NpcSkills.Of(l))
                sum += x.Xp;
            return sum;
        }

        // 3. Reaching a rank is remembered.
        static void RankReached(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill s = NpcSkills.Trade(p, l);
            s.Xp = NpcSkillBook.XpFor(45) - 5;
            s.Level = NpcSkillBook.LevelOf(s.Xp);
            string before = NpcSkillBook.Word(s.Level);
            NpcSkills.Practice(p, l);
            string want = "With practice I have grown skilled at " + s.Name + ".";
            bool mem = p.Memories.Exists(m => m.Contains(want));
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            bool town = t.Journal.Exists(j => j.Contains(p.Name + " has grown skilled at " + s.Name + "."));
            Check("reaching a rank is remembered and the town notes a skilled hand", before == "capable" && s.Level >= 45 && mem && town,
                  p.Name + ": " + before + " -> " + NpcSkillBook.Word(s.Level) + " (" + s.Level + "), memory=" + mem + ", town journal=" + town);
        }

        // 4. The level changes what the same work yields.
        static void YieldByLevel(string region, string town, NpcProfile p)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            LifeState l = NpcSimStore.Life(p);
            p.Occupation = "farmer";
            LearnedSkill s = NpcSkills.Trade(p, l);
            int[] levels = { 0, 50, 100 };
            int[] sum = new int[3];
            for (int k = 0; k < 3; k++)
            {
                s.Xp = NpcSkillBook.XpFor(levels[k]);
                s.Level = NpcSkillBook.LevelOf(s.Xp);
                s.Part = 0f;
                for (int i = 0; i < 40; i++)
                {
                    // Reason: the same field, tool, rest and weather for every level - only the skill differs.
                    ts.Farmland = 500;
                    l.Energy = 80;
                    l.Tool = 100;
                    sum[k] += NpcSkills.AtTrade(p, l, NpcResources.HarvestFood(ts, "farmer", 1, l, p, new System.Random(100 + i)));
                }
            }
            Check("the level changes what the same work yields", sum[0] < sum[1] && sum[1] < sum[2] && sum[2] >= sum[0] * 1.25f && sum[2] <= sum[0] * 1.4f,
                  "40 harvests of the same field: beginner " + sum[0] + " meals, skilled " + sum[1] + ", master " + sum[2]);
        }

        // 5. Doing a thing for the first time begins a skill: someone who treats a patient starts "Tending the sick".
        static void LearnedByDoing(TownState t, List<NpcProfile> folk, List<NpcProfile> able)
        {
            NpcProfile healer = able.Find(x => NpcRemedy.IsHealer(x));
            if (healer == null)
            {
                healer = able[able.Count - 1];
                healer.Occupation = "herbalist";
            }
            NpcProfile patient = able.Find(x => x != healer);
            LifeState hl = NpcSimStore.Life(healer);
            hl.Skills.RemoveAll(x => x.Domain == "heal");
            int day = NpcWorldStore.Today();
            var pair = new List<NpcProfile> { healer, patient };
            LearnedSkill got = null;
            for (int i = 0; i < 40 && got == null; i++)
            {
                if (patient.Status != "injured")
                    NpcAilment.Strike(patient, day, "injury", 2);
                patient.Gold = Mathf.Max(patient.Gold, 200);
                // Reason: only these two, so the patient goes to this healer and not to a warmer one elsewhere in town.
                NpcAilment.Day(t, pair, day, new System.Random(i * 7 + 1));
                got = NpcSkills.Best(hl, "heal");
            }
            bool treated = patient.Memories.Exists(m => m.Contains(healer.Name + " treated my injury"));
            Check("doing a thing for the first time begins a skill", got != null && treated && got.From == "treating " + patient.Name && got.Uses >= 1,
                  got == null ? healer.Name + " never treated " + patient.Name
                              : healer.Name + " (" + healer.Occupation + ") treated " + patient.Name + " and began \"" + got.Name + "\" (" + got.Domain +
                                ", level " + got.Level + ", from " + got.From + ")");
        }

        // 6. The skills are shown: the AI is told them, the Bio window and the journal page list them.
        static void Shown(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill s = NpcSkills.Trade(p, l);
            var sb = new StringBuilder();
            NpcSkillShow.Describe(sb, p);
            var rows = new List<string>();
            NpcSkillShow.BioRows(p, rows);
            JEntry e = new JEntry();
            NpcSkillShow.Journal(e, p, NpcJournalText.First(p.Name));
            JSection sec = e.Sections.Find(x => x.Title.StartsWith("What ") && x.Title.EndsWith(" can do"));
            bool prompt = sb.ToString().Contains("What you can really do") && sb.ToString().Contains(s.Name + " - " + NpcSkillBook.Word(s.Level));
            bool bio = rows.Exists(r => r.StartsWith("- " + s.Name + " - "));
            bool journal = sec != null && sec.Lines.Exists(x => x.Label == s.Name);
            Check("the skills are told to the AI and shown in the Bio window and the journal", prompt && bio && journal,
                  "prompt=" + prompt + " bio=" + bio + " journal=" + journal + " - " + sb.ToString().Trim().Replace("\n", " / "));
        }

        // 7. The skills are saved with the town's people and come back the same.
        static void SavedAndBack(string key)
        {
            NpcProfile p = NpcProfileStore.FindByKey(key);
            string before = Sign(p);
            LifeState was = NpcSimStore.Life(p);
            NpcSimStore.Save();
            NpcSimStore.DropCache();
            LifeState now = NpcSimStore.Life(p);
            string after = Sign(p);
            Check("the skills are saved and come back the same", !ReferenceEquals(was, now) && before.Length > 0 && before == after,
                  p.Name + ": " + NpcSkills.Of(now).Count + " skills read back from the saved file - " + NpcProfileStore.Clip(after, 200));
        }
    }
}
