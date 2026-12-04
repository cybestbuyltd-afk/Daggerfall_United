// NPC Minds - a town whose province is at war (Living World: Politics).
// The provinces of the Bay go to war and make peace on the map. No army comes to the town. What the town's own
// people do about it is real: word of the war reaches them and frightens them, the watch and the fighters of the
// town drill while it lasts, and they are glad when it ends. Nobody here claims to have seen a battle.
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcWarTime
    {
        const int DrillEvery = 4;       // days between drills while the war lasts
        const int Most = 6;             // people at one drill

        /// <summary>One town day: the war's beginning, its drills, and its end.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return;
            LivingPolitics.WarNow war = LivingPolitics.War(t.Region);
            string known = Known(t);
            bool fighting = war != null && war.State == "War";
            if (fighting && known != war.Enemy)
            {
                foreach (NpcProfile p in folk)
                {
                    if (p == null || !SocietySim.CanAct(p))
                        continue;
                    NpcFeelings.Feel(p, 0, 0, 8, 0, 0, t.Region + " is at war with " + war.Enemy);
                    NpcProfileStore.AddMemory(p, "Word came that " + t.Region + " is at war with " + war.Enemy + ". I have seen none of the fighting myself.");
                }
                NpcWorldStore.AddEvent(t, Begin(t, war.Enemy) + (war.Cause.Length > 0 ? " The cause, they say: " + war.Cause + "." : ""));
                return;
            }
            if (!fighting && known.Length > 0)
            {
                foreach (NpcProfile p in folk)
                    if (p != null && SocietySim.CanAct(p))
                        NpcFeelings.Feel(p, 6, 0, -6, 0, 0, "the war with " + known + " is over");
                NpcWorldStore.AddEvent(t, End(t, known));
                return;
            }
            if (!fighting || (Hash(t.Town) + day) % DrillEvery != 0)
                return;
            List<NpcProfile> band = Band(folk, day);
            string head = "The watch and the fighters of " + t.Town + " drilled because of the war with " + war.Enemy;
            if (band.Count == 0 || t.Journal.Exists(e => e.StartsWith(day + "|" + head)))
                return;
            string names = "";
            foreach (NpcProfile p in band)
            {
                NpcSkills.Did(p, "fight", "Drill", "the drills in the war with " + war.Enemy, NpcSkills.DayPoints, true);
                names += (names.Length > 0 ? ", " : "") + p.Name;
            }
            NpcWorldStore.AddEvent(t, head + ": " + names + ".");
        }

        /// <summary>Prompt: the war their province is in, as they know it.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            TownState t = p != null ? NpcWorldStore.Town(p.Region, p.Town) : null;
            string enemy = t != null ? Known(t) : "";
            if (enemy.Length > 0)
                sb.Append("WAR: ").Append(p.Region).Append(" is at war with ").Append(enemy)
                  .Append(". Word of it reached ").Append(p.Town).Append("; no army has come here and you have seen no fighting. Do not describe a battle as if you saw it.\n");
        }

        static string Begin(TownState t, string enemy)
        {
            return "Word reached " + t.Town + " that " + t.Region + " is at war with " + enemy + ".";
        }

        static string End(TownState t, string enemy)
        {
            return "Word reached " + t.Town + " that the war with " + enemy + " is over.";
        }

        // The enemy of the war the town has heard of and not yet heard ended ("" = none).
        static string Known(TownState t)
        {
            string mark = "that " + t.Region + " is at war with ";
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                string e = t.Journal[i];
                if (e.Contains("that the war with ") && e.Contains(" is over."))
                    return "";
                int at = e.IndexOf(mark);
                if (at < 0)
                    continue;
                string rest = e.Substring(at + mark.Length);
                int dot = rest.IndexOf('.');
                return dot > 0 ? rest.Substring(0, dot) : rest;
            }
            return "";
        }

        static List<NpcProfile> Band(List<NpcProfile> folk, int day)
        {
            var all = folk.FindAll(p => p != null && SocietySim.CanAct(p) &&
                (p.Occupation == "guard" || p.Occupation == "mercenary" || p.Occupation == "adventurer" || (p.Guild ?? "").Contains("Fighters")));
            var band = new List<NpcProfile>();
            for (int i = 0; i < all.Count && band.Count < Most; i++)
                band.Add(all[(day / DrillEvery + i) % all.Count]);
            return band;
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char c in s ?? "")
                h = h * 31 + c;
            return h & 0x7fffffff;
        }

        /// <summary>The picture test: the war this town's province is in and what the town would do. Nothing of the town is changed.</summary>
        public static string Test(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (t == null || folk == null || folk.Count == 0)
                return "no town";
            LivingPolitics.WarNow war = LivingPolitics.War(region);
            List<NpcProfile> band = Band(folk, NpcWorldStore.Today());
            string names = "";
            foreach (NpcProfile p in band)
                names += (names.Length > 0 ? ", " : "") + p.Name;
            return "war=" + (war != null ? war.State + " with " + war.Enemy + " (" + war.Name + "; cause: " + war.Cause + "; battles " + war.Battles + ")" : "none") +
                   " | the town knows of: " + (Known(t).Length > 0 ? Known(t) : "no war") +
                   " | would record: " + (war != null && Known(t) != war.Enemy ? Begin(t, war.Enemy) : "nothing") + " | would drill: " + names;
        }
    }
}