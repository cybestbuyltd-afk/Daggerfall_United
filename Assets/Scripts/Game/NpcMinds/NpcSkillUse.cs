// NPC Minds - side skills put to use (D21): what a person learned outside their trade does something real in their
// spare time - a garden plot feeds them from the town's land, a mended tool lasts longer, a hurt housemate is up
// sooner. Every use takes from a real pool or changes a real number, and is practice.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillUse
    {
        const int Points = 6;

        /// <summary>On about every other day one side skill is used, if there is a real occasion for it.</summary>
        public static bool SpareTime(NpcProfile p, LifeState l, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (rng.Next(2) != 0)
                return false;
            foreach (LearnedSkill s in NpcSkills.Of(l))
                if (!s.Trade && !s.Told && Use(p, l, s, ts, folk, day))
                    return true;
            return false;
        }

        /// <summary>One use of one skill; false when there was no occasion for it today.</summary>
        public static bool Use(NpcProfile p, LifeState l, LearnedSkill s, TownSim ts, List<NpcProfile> folk, int day)
        {
            switch (s.Domain)
            {
                case "grow":
                    // Reason: closed books - a plot's meal comes off the town's farmland like a farmer's does.
                    if (l.Food >= 3 || ts.Farmland <= 0)
                        return false;
                    ts.Farmland--;
                    l.Food += 1 + (s.Level >= 45 ? 1 : 0);
                    break;
                case "gather":
                    if (ts.Herbs <= 0 || (l.Food >= 2 && p.Goods.Count >= 6))
                        return false;
                    ts.Herbs--;
                    if (l.Food < 2)
                        l.Food++;
                    else
                        p.Goods.Add("plant");
                    break;
                case "craft":
                    // Reason: they keep their own tools going; a tool that broke is patched up, not made new.
                    if (l.Tool < 0 || l.Tool >= 60)
                        return false;
                    l.Tool = l.Tool == 0 ? 25 : Mathf.Min(100, l.Tool + 10 + Mathf.Max(0, NpcSkillBook.Edge(s.Level, 10)));
                    break;
                case "heal":
                    NpcProfile hurt = folk == null ? null : folk.Find(q => q != p && q.Status == "injured" && NpcSkillUrge.Close(p, q));
                    if (hurt == null || !NpcAilment.Tend(hurt, day, 1 + Mathf.Max(0, NpcSkillBook.Edge(s.Level, 2))))
                        return false;
                    string line = "I tended " + hurt.Name + " while they lay hurt.";
                    if (!p.Memories.Exists(m => m.EndsWith(line)))
                    {
                        NpcProfileStore.AddMemory(p, line);
                        NpcProfileStore.AddMemory(hurt, p.Name + " tended me while I lay hurt.");
                        NpcTiesRich.Shift(hurt, p, 3, 2, 1, 0, 1, 2, "they tended me");
                    }
                    break;
                case "fight":
                    if (!NpcSkillFight.Drill(p, l, s))
                        return false;
                    break;
                default:
                    // Reason: trading, speech, teaching, lore and exploring are used where those things happen
                    // (the road, a talk, a lesson) - not as a chore at home.
                    return false;
            }
            NpcSkills.Gain(p, l, s, Points, true);
            return true;
        }
    }

    public static partial class NpcAilment
    {
        /// <summary>D21 - a skilled hand at home tends them: the term is cut by some days, never past tomorrow.</summary>
        public static bool Tend(NpcProfile p, int day, int days)
        {
            if (p == null || p.Status != "injured")
                return false;
            LifeState l = NpcSimStore.Life(p);
            string kind, carer;
            int sev, until, treated, lasting;
            if (!Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting) || until <= day + 1)
                return false;
            until = Mathf.Max(day + 1, until - days);
            Write(l, kind, sev, until, carer, treated, lasting);
            p.StatusUntilDay = until;
            NpcSimStore.MarkDirty();
            return true;
        }
    }
}
