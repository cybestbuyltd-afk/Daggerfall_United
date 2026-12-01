// NPC Minds - the checks of a whole life (Request M), run by the "-npclife" launch switch on a copy of the town
// the save stands in (NpcChordSandbox), so the live game is never changed. Each check is one "NPC life" line.
// Every check goes through the rule the game itself uses (the daily family step, the daily sickness step).
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static partial class NpcLifeTest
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
            Say(town + ", " + NpcDays.Full(NpcWorldStore.Today()) + ": " + folk.Count + " people - " +
                folk.FindAll(NpcLifeStage.IsChild).Count + " children, " + folk.FindAll(NpcLifeStage.IsElder).Count +
                " old, " + folk.FindAll(p => p.Status == "dead").Count + " dead");
            int simDay = NpcWorldStore.SimDay;
            try
            {
                NpcProfile child = Born(t);
                if (child != null)
                    ComesOfAge(t, child);
                More(t);
                Looks(t, region, town);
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

        static List<NpcProfile> Folk(TownState t)
        {
            return NpcProfileStore.AllInTown(t.Region, t.Town);
        }

        // 1. A birth makes a whole person: a record in town, a home, both parents, a place in the family.
        static NpcProfile Born(TownState t)
        {
            List<NpcProfile> folk = Folk(t);
            string made = "";
            if (!folk.Exists(m => m.Gender == "Female" && SocietySim.CanAct(m) && !string.IsNullOrEmpty(m.Spouse) &&
                                  folk.Exists(f => f.Name == m.Spouse && f.Status != "dead")))
            {
                // Reason: a town of ten may have no married couple yet; the copy weds two so the birth rule can run.
                NpcProfile w = folk.Find(p => p.Gender == "Female" && SocietySim.CanAct(p) && !NpcLifeStage.IsChild(p) && string.IsNullOrEmpty(p.Spouse));
                NpcProfile m = folk.Find(p => p.Gender == "Male" && SocietySim.CanAct(p) && !NpcLifeStage.IsChild(p) && string.IsNullOrEmpty(p.Spouse));
                if (w == null || m == null)
                {
                    Check("a birth makes a whole person", false, "need a woman and a man who can be wed on the copy");
                    return null;
                }
                w.Spouse = m.Name;
                m.Spouse = w.Name;
                w.Age = 28;
                made = " (the copy wed " + w.Name + " and " + m.Name + " first)";
            }
            foreach (NpcProfile m in folk)
                if (m.Gender == "Female" && m.Age > 40)
                    m.Age = 30;   // only on the copy: the forced birth below asks for a mother of bearing age
            string said = NpcFamily.TestBirth();
            int cut = said.IndexOf(" born to ");
            NpcProfile c = cut > 0 ? NpcProfileStore.FindByName(t.Region, t.Town, said.Substring(0, cut)) : null;
            if (c == null)
            {
                Check("a birth makes a whole person", false, "the birth rule answered '" + said + "'" + made);
                return null;
            }
            int parents = c.Relations.FindAll(r => r.StartsWith("parent: ")).Count;
            bornLook = NpcLook.Sig(c);
            Check("a child has their own picture from the day they are born", NpcLook.HasFlat(c) && ChildPicture(c),
                  c.Name + " (" + c.Gender + "): " + bornLook + (ChildPicture(c) ? " - one of Daggerfall's own pictures of a child" : " - not a child's picture"));
            bool inTown = Folk(t).Contains(c);
            bool ok = NpcLifeStage.IsBaby(c) && c.Protected && c.Age == 0 && parents == 2 && inTown && c.Key.Contains("|born|");
            Check("a birth makes a whole person", ok, c.Name + " (" + c.Gender + "), stage=" + NpcLifeStage.Name(c) + " age=" + c.Age +
                  " parents=" + parents + " home='" + c.HomeName + "' in the town's list=" + inTown + " kept from harm=" + c.Protected + made);
            return c;
        }

        static string bornLook = "";

        static bool ChildPicture(NpcProfile p)
        {
            return DaggerfallWorkshop.Utility.TextureReader.IsChildNPCTexture(p.FlatArchive, p.FlatRecord);
        }

        // 2. Sixteen birthdays through the town's own daily family step: a child until then, grown from that day.
        static void ComesOfAge(TownState t, NpcProfile c)
        {
            var rng = new System.Random(7);
            int day = NpcWorldStore.Today();
            string at15 = "", lookAt15 = "";
            for (int year = 1; year <= NpcLifeStage.ComeOfAge; year++)
            {
                c.AgeDay = day - NpcLifeStage.Year;   // a year went by for this child
                NpcFamily.Day(t, Folk(t), day, rng, new EventBudget(0));
                if (year == NpcLifeStage.ComeOfAge - 1)
                    lookAt15 = NpcLook.Sig(c);
                if (year == NpcLifeStage.ComeOfAge - 1)
                    at15 = "at " + c.Age + ": " + NpcLifeStage.Name(c) + ", trade '" + c.Occupation + "', kept from harm=" + c.Protected;
            }
            bool was = at15.Contains(": child,") && at15.EndsWith("True");
            bool journal = t.Events.Exists(e => e.Contains(c.Name) && e.Contains("came of age"));
            bool memory = c.Memories.Exists(m => m.Contains("I am grown now"));
            bool grown = !NpcLifeStage.IsChild(c) && !c.Protected && c.GrownDay == day && c.Age == NpcLifeStage.ComeOfAge &&
                         !string.IsNullOrEmpty(c.Occupation) && c.Gold == 20;
            Check("a child comes of age at sixteen and takes a trade", was && grown && journal && memory,
                  at15 + "; at " + c.Age + ": " + NpcLifeStage.Name(c) + ", trade '" + c.Occupation + "', purse " + c.Gold +
                  ", kept from harm=" + c.Protected + ", came of age on day " + c.GrownDay + ", in the town journal=" + journal +
                  ", remembers it=" + memory + ", at ten in the morning: " + NpcRoutine.Usual(c, 10));

            // The picture of the child is kept all childhood long; the grown body comes once, on that day, and stays.
            string grownLook = NpcLook.Sig(c);
            NpcLook.Ensure(c);
            c.AgeDay = day - NpcLifeStage.Year;
            NpcFamily.Day(t, Folk(t), day, rng, new EventBudget(0));
            bool one = lookAt15 == bornLook && !NpcLook.HasFlat(c) && c.Outfit >= 0 && !string.IsNullOrEmpty(c.LookRace) &&
                       grownLook.StartsWith("walker ") && NpcLook.Sig(c) == grownLook;
            Check("coming of age gives one grown body, once", one,
                  "born: " + bornLook + "; at fifteen: " + lookAt15 + "; at sixteen: " + grownLook + "; a year later: " + NpcLook.Sig(c));

            // A story child of the game itself never ages out of their part.
            NpcProfile s = NpcProfileStore.GetOrCreate(new NpcTarget
            {
                Key = t.Region + "|" + t.Town + "|born|Check Storychild", Name = "Check Storychild", Race = "Breton", Gender = "Male",
                Role = "Child", Town = t.Town, Region = t.Region, Place = t.Town
            });
            s.Occupation = "child";
            s.Protected = true;
            s.StoryPerson = true;
            s.Age = NpcLifeStage.ComeOfAge - 1;
            s.AgeDay = day - NpcLifeStage.Year;
            NpcFamily.Day(t, Folk(t), day, rng, new EventBudget(0));
            Check("a story child of the game stays a child", NpcLifeStage.IsChild(s) && s.Age == NpcLifeStage.ComeOfAge && s.Protected,
                  "at " + s.Age + ": " + NpcLifeStage.Name(s) + ", kept from harm=" + s.Protected);
        }
    }
}
