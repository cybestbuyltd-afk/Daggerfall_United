// NPC Minds - the stages of a life (Request M): baby, child, grown, old. One place decides what a birthday
// does: a child who turns sixteen comes of age and takes a place among the grown, the old may die in their sleep.
using System.Collections.Generic;
using System.Text;

namespace NpcMinds
{
    public static class NpcLifeStage
    {
        public const int Year = 360, Walks = 3, ComeOfAge = 16, Elder = 60, OldAge = 70;

        public static bool IsChild(NpcProfile p)
        {
            return p != null && p.Occupation == "child";
        }

        /// <summary>A child too small to leave the cradle. Daggerfall has no picture of one, so none is ever shown.</summary>
        public static bool IsBaby(NpcProfile p)
        {
            return IsChild(p) && p.Age >= 0 && p.Age < Walks;
        }

        public static bool IsElder(NpcProfile p)
        {
            return p != null && !IsChild(p) && p.Age >= Elder;
        }

        /// <summary>"baby", "child", "grown" or "old" - for the journal, the prompt and the checks.</summary>
        public static string Name(NpcProfile p)
        {
            return IsBaby(p) ? "baby" : IsChild(p) ? "child" : IsElder(p) ? "old" : "grown";
        }

        /// <summary>True when the person behind this key was a child here and has come of age.</summary>
        public static bool GrownKey(string key)
        {
            NpcProfile p = NpcProfileStore.FindByKey(key);
            return p != null && p.GrownDay >= 0 && !IsChild(p);
        }

        /// <summary>
        /// May age or sickness take this person? Reason: the game's own quest and story people, the keepers its shops,
        /// guilds and temples need (Protected), children, and the people bound to the player are never taken by a roll.
        /// </summary>
        public static bool Mortal(NpcProfile p)
        {
            return p != null && p.Status != "dead" && !p.Protected && !p.StoryPerson && !IsChild(p) &&
                   !NpcRomance.IsBonded(p) && NpcMindsConfig.Settings.AllowDeaths;
        }

        /// <summary>The stage of life in the person's own prompt: a child speaks as one, a parent knows which of their
        /// children is still in the cradle, the old feel their years. Only what the simulation holds.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || p.Age < 0)
                return;
            if (IsChild(p))
            {
                string kin = NpcChildMind.Parents(p);
                sb.Append(" You are a child of ").Append(p.Age).Append(". ");
                if (kin.Length > 0)
                    sb.Append("You live with ").Append(kin).Append(". Those are your parents. You know their names and you say them when asked. You never say you do not know them. ");
                else
                    sb.Append("You live at home in this town. Nothing is recorded about your parents, so you name none, you do not say you live alone, and you do not say that something happened to them. ");
                sb.Append("You have no trade, no stall, no shop, no goods and no money. You play by your own door around midday and you are home by evening. ")
                  .Append("Speak in one or two short sentences a child of ").Append(p.Age).Append(" would use. You do not offer work, food, gold or a quest.");
            }
            else if (p.GrownDay >= 0)
                sb.Append(" You were a child in this town and came of age ").Append(NpcWorldStore.Today() - p.GrownDay).Append(" days ago.");
            if (IsElder(p))
                sb.Append(" You are old now; your body is slower than it was.");
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (o.Status != "dead" && IsChild(o) && NpcFamily.IsChildOf(o, p))
                    sb.Append(' ').Append(o.Name.Split(' ')[0]).Append(IsBaby(o) ? " is still a baby in the cradle at home." : " is " + o.Age + " years old.");
        }

        /// <summary>One person's day in the calendar of their life: a first age for someone never counted, a year
        /// more when 360 days went by, and what that birthday brings.</summary>
        public static void Birthday(NpcProfile p, TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (p.Age < 0)
            {
                p.Age = IsChild(p) ? 6 + rng.Next(0, 9) : 18 + rng.Next(0, 45);
                p.AgeDay = day;
            }
            if (day - p.AgeDay < Year)
                return;
            p.Age++;
            p.AgeDay += Year;
            if (IsChild(p))
            {
                // Reason: childhood itself sets Protected (no trial, exile or harm) - the old rule asked for an
                // unprotected child, so nobody born in town ever came of age. Only the game's story children stay.
                if (p.Age >= ComeOfAge && !p.StoryPerson)
                    NpcFamily.GrowUp(p, t, folk, rng);
            }
            else if (p.Age >= OldAge && Mortal(p) && rng.NextDouble() < (p.Age - OldAge + 5) * 0.04)
                NpcFamily.PassAway(p, t, folk);
        }
    }
}
