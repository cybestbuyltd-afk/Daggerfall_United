// NPC Minds - life checks, third part (Request M): a person's look is never replaced. Two weeks of the whole town
// simulation are lived on the copy, with birthdays falling due in them, and every person's look is compared before
// and after: nothing that was set may differ, except the one change of a child who came of age in those days.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static partial class NpcLifeTest
    {
        const int LookDays = 14;

        static void Looks(TownState t, string region, string town)
        {
            List<NpcProfile> folk = Folk(t);
            int day = NpcWorldStore.Today();

            // What is set stays set: asking again for a look, or for a walker's look on someone who has a picture.
            NpcProfile walker = folk.Find(p => !NpcLifeStage.IsChild(p) && !NpcLook.HasFlat(p) && p.Status != "dead");
            string firstLook = "", again = "";
            if (walker != null)
            {
                NpcLook.Ensure(walker);
                firstLook = NpcLook.Sig(walker);
                NpcLook.Ensure(walker);
                NpcLook.Seen(walker, null);
                again = NpcLook.Sig(walker);
            }
            Check("asking twice gives the same look", walker != null && firstLook == again && walker.Outfit >= 0,
                  walker == null ? "need a grown person without a standing picture" : walker.Name + ": " + firstLook + " / " + again);

            // Birthdays that fall due inside the two weeks: three children turn sixteen through the whole simulation.
            var due = new List<NpcProfile>();
            for (int i = 0; i < 3; i++)
            {
                NpcProfile c = NpcProfileStore.GetOrCreate(new NpcTarget
                {
                    Key = region + "|" + town + "|born|Check Youth" + i, Name = "Check Youth" + i, Race = "Breton",
                    Gender = i == 1 ? "Female" : "Male", Role = "Child", Town = town, Region = region, Place = town
                });
                c.Occupation = "child";
                c.Protected = true;
                c.Status = "home";
                c.Age = NpcLifeStage.ComeOfAge - 1;
                c.AgeDay = day - NpcLifeStage.Year + 2 + i * 3;   // sixteen on the 2nd, 5th and 8th day
                NpcLook.Ensure(c);
                due.Add(c);
            }

            folk = Folk(t);
            var before = new Dictionary<string, int[]>();
            var raceBefore = new Dictionary<string, string>();
            var sigBefore = new Dictionary<string, string>();
            int pictures = 0, walkers = 0, unset = 0;
            // Reason: "dead by the end" alone says nothing - who was dead before the two weeks is counted apart.
            var wasDead = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || string.IsNullOrEmpty(p.Key))
                    continue;
                before[p.Key] = NpcLook.Fields(p);
                if (p.Status == "dead") wasDead.Add(p.Key);
                raceBefore[p.Key] = p.LookRace ?? "";
                sigBefore[p.Key] = NpcLook.Sig(p);
                if (NpcLook.HasFlat(p)) pictures++;
                else if (p.Outfit >= 0) walkers++;
                else unset++;
            }

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            int y = now.Year, mo = now.Month, d = now.Day, h = now.Hour, mi = now.Minute;
            float sec = now.Second;
            string error = "";
            try
            {
                for (int w = 0; w < LookDays / 7; w++)
                {
                    now.RaiseTime(7 * 86400f);
                    SocietySim.Simulate(region, town);
                }
            }
            catch (Exception ex)
            {
                error = ex.ToString();
            }
            // Reason: the clock is the game's own - it goes back exactly, within the same frame, so no day event fires.
            now.Year = y; now.Month = mo; now.Day = d; now.Hour = h; now.Minute = mi; now.Second = sec;

            int changed = 0, grown = 0, grownOk = 0, born = 0, died = 0, seen = 0;
            var faults = new List<string>();
            var gone = new List<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || string.IsNullOrEmpty(p.Key))
                    continue;
                if (!before.ContainsKey(p.Key))
                {
                    if (p.Key.Contains("|born|")) born++;
                    continue;
                }
                seen++;
                if (p.Status == "dead" && !wasDead.Contains(p.Key))
                {
                    died++;
                    if (gone.Count < 8)
                        gone.Add(p.Name + " (" + p.Age + ", " + p.Town + ")");
                }
                bool cameOfAge = p.GrownDay > day && sigBefore[p.Key].StartsWith("picture ");
                if (cameOfAge)
                {
                    grown++;
                    if (!NpcLook.HasFlat(p) && p.Outfit >= 0 && !string.IsNullOrEmpty(p.LookRace))
                        grownOk++;
                    else
                        faults.Add(p.Name + " came of age without a grown body: " + NpcLook.Sig(p));
                    continue;
                }
                string diff = NpcLook.Differs(before[p.Key], raceBefore[p.Key], p);
                if (diff.Length > 0)
                {
                    changed++;
                    if (faults.Count < 5)
                        faults.Add(p.Name + ": " + diff);
                }
            }
            int dueGrown = due.FindAll(c => !NpcLifeStage.IsChild(c) && c.GrownDay > day).Count;
            Check("children whose sixteenth birthday falls in the two weeks come of age in the town's own days",
                  error.Length == 0 && dueGrown == due.Count,
                  dueGrown + " of " + due.Count + " came of age" + (error.Length > 0 ? "; error: " + error : "") +
                  (due.Count > 0 ? "; " + due[0].Name + " is now " + NpcWords.A(due[0].Occupation) + ", " + NpcLook.Sig(due[0]) : ""));
            Check("nobody's look is replaced while the town lives", changed == 0 && grown == grownOk && error.Length == 0,
                  LookDays + " days, " + seen + " people (" + pictures + " with a standing picture, " + walkers + " with a walking body, " +
                  unset + " never seen yet): looks changed " + changed + "; came of age " + grown + " (each got one grown body: " +
                  (grown == grownOk) + "); born in those days " + born + "; died in those days " + died + " of " + (seen - wasDead.Count) + " living" +
                  (gone.Count > 0 ? " (" + string.Join(", ", gone.ToArray()) + ")" : "") +
                  (faults.Count > 0 ? " - " + string.Join("; ", faults.ToArray()) : ""));
        }
    }
}
