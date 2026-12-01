// NPC Minds - life checks, second part (Request M): growing old and dying, the body a person keeps.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static partial class NpcLifeTest
    {
        /// <summary>Every roll succeeds: the rule under test is reached without waiting for luck.</summary>
        class Sure : System.Random
        {
            public override double NextDouble() { return 0.0; }
        }

        static void More(TownState t)
        {
            List<NpcProfile> free = Folk(t).FindAll(p => NpcLifeStage.Mortal(p) && SocietySim.CanAct(p) &&
                                                         !NpcPlayerCouncil.IsPlayerKey(p.Key) && NpcInventory.Count(p, "potion") < 1);
            if (free.Count < 3)
            {
                Check("the old and the sick can die", false, "need three grown people of the town who may die (" + free.Count + " here)");
                return;
            }
            OldAge(t, free[0]);
            Sickness(t, free[1], free[2]);
        }

        // 3. Old age: a birthday late in life can be the last; the town hears, the family is told, the will is read.
        static void OldAge(TownState t, NpcProfile old)
        {
            int day = NpcWorldStore.Today();
            List<NpcProfile> folk = Folk(t);
            NpcProfile keeper = folk.Find(p => p != old && p.Protected && !NpcLifeStage.IsChild(p) && p.Status != "dead" && !NpcPlayerCouncil.IsPlayerKey(p.Key));
            old.Age = 94;
            old.AgeDay = day - NpcLifeStage.Year;
            int keeperAge = keeper != null ? keeper.Age : -1, keeperDay = keeper != null ? keeper.AgeDay : -1;
            if (keeper != null)
            {
                keeper.Age = 94;
                keeper.AgeDay = day - NpcLifeStage.Year;
            }
            int kin = folk.FindAll(o => o != old && o.Status != "dead" && NpcFamily.IsKin(o, old)).Count;
            NpcFamily.Day(t, folk, day, new Sure(), new EventBudget(0));
            bool told = t.Events.Exists(e => e.Contains(old.Name) && e.Contains("passed away peacefully"));
            bool kinTold = kin == 0 || folk.Exists(o => NpcFamily.IsKin(o, old) && o.Memories.Exists(m => m.Contains(old.Name) && m.Contains("died of old age")));
            Check("the old die of old age", old.Status == "dead" && old.Estate && told && kinTold,
                  old.Name + " at " + old.Age + ": status=" + old.Status + ", in the town journal=" + told + ", will read=" + old.Estate +
                  ", kin in town=" + kin + ", kin told=" + kinTold);
            Check("a keeper or story person the game needs is not taken by age", keeper == null || keeper.Status != "dead",
                  keeper == null ? "no such person in this town (nothing to take)" : keeper.Name + " at " + keeper.Age + ": status=" + keeper.Status);
            if (keeper != null)
            {
                keeper.Age = keeperAge;
                keeper.AgeDay = keeperDay;
            }
        }

        // 4. Sickness: grave and untreated it can kill; treated it never does. Through the daily sickness step itself.
        static void Sickness(TownState t, NpcProfile sick, NpcProfile tended)
        {
            int day = NpcWorldStore.Today();
            var alone = new List<NpcProfile> { sick };          // nobody in reach to treat or care: no healer, no kin
            sick.Age = 30;                                        // on the copy: not old, so the sickness begins at the grade given
            NpcAilment.Strike(sick, day, "illness", 2);
            string first = NpcSimStore.Life(sick).Ailment;
            NpcAilment.Day(t, alone, day, new Sure());            // day one: it worsens to its worst
            string second = sick.Status == "dead" ? "(dead)" : NpcSimStore.Life(sick).Ailment;
            bool aliveAfterOne = sick.Status != "dead";
            NpcAilment.Day(t, alone, day + 1, new Sure());        // day two: at its worst and untreated
            bool told = t.Events.Exists(e => e.Contains(sick.Name) && e.Contains("died of a sickness nobody treated"));
            Check("a grave sickness nobody treats can kill", aliveAfterOne && sick.Status == "dead" && told,
                  sick.Name + ": struck '" + first + "', after a day '" + second + "', after two: status=" + sick.Status +
                  ", in the town journal=" + told + ", will read=" + sick.Estate);

            NpcAilment.Strike(tended, day, "illness", 3);
            LifeState l = NpcSimStore.Life(tended);
            l.Ailment = l.Ailment.Substring(0, l.Ailment.Length - 3) + "1|0";   // a healer saw to them
            var one = new List<NpcProfile> { tended };
            for (int d = 0; d < 6 && tended.Status == "injured"; d++)
                NpcAilment.Day(t, one, day + d, new Sure());
            Check("a treated sickness never kills", tended.Status != "dead",
                  tended.Name + ": grave illness, treated; after the days of it: status=" + tended.Status);

            NpcProfile child = Folk(t).Find(p => NpcLifeStage.IsChild(p) && p.Status == "home");
            if (child != null)
            {
                NpcAilment.Strike(child, day, "illness", 3);
                var kid = new List<NpcProfile> { child };
                for (int d = 0; d < 4; d++)
                    NpcAilment.Day(t, kid, day + d, new Sure());
            }
            Check("a child is never taken by sickness", child == null || child.Status != "dead",
                  child == null ? "no child at home in this town (nothing to take)" : child.Name + " (" + child.Age + "): grave illness, untreated, four days: status=" + child.Status);
        }
    }
}
