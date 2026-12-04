// NPC Minds - one of the blood (Living World: Vampire Society and Nightstalkers).
// The book names the vampire house of the region. Now and then one of the town's own people is of that blood, in
// secret. Every few nights they feed on a sleeping neighbour, who wakes ill and marked and does not know by whom.
// A guard on the night watch may see them leave; seen three times, they are named and flee the town.
// The same person, the same body - nobody new is placed, and nobody knows until the watch does.
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcBloodline
    {
        const int FeedEvery = 5, SeenChance = 25, SeenToName = 3, QuietDays = 30;

        /// <summary>Whether the house reaches into this town at all: a fixed answer for each house and town.</summary>
        public static bool Reaches(LivingVampireSociety.FamilyNow f, string town)
        {
            return f != null && Hash(f.Id + "|" + town) % 100 < 20 + f.Influence / 5;
        }

        /// <summary>Who would be of the blood here: someone alone, with little feeling for others. Nothing is changed.</summary>
        public static NpcProfile Candidate(List<NpcProfile> folk)
        {
            NpcProfile best = null;
            int low = int.MaxValue;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || p.Protected || !string.IsNullOrEmpty(p.Spouse) || p.Occupation == "guard" || p.Occupation == "priest")
                    continue;
                int empathy = NpcSimStore.Life(p).Empathy;
                if (empathy < low)
                {
                    low = empathy;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Who they would feed on this night: someone at home and well, not close to them.</summary>
        public static NpcProfile Prey(NpcProfile v, List<NpcProfile> folk, int day)
        {
            var able = folk.FindAll(p => p != null && p != v && p.Status == "home" && p.Occupation != "child" && !p.Protected &&
                                         NpcSimStore.Life(p).Ailment.Length == 0 && !NpcClose.SoftBondName(v, p.Name));
            return able.Count == 0 ? null : able[Hash(v.Key + "|" + day) % able.Count];
        }

        /// <summary>One town day.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            LivingVampireSociety.FamilyNow f = LivingVampireSociety.Family(t.Region);
            if (f == null)
                return;
            NpcProfile v = ts.VampireKey.Length > 0 ? NpcProfileStore.FindByKey(ts.VampireKey) : null;
            if (v == null || v.Status == "dead" || v.Status == "exiled" || v.Town != t.Town)
            {
                if (ts.VampireKey.Length > 0)
                {
                    ts.VampireKey = "";
                    ts.VampireFedDay = day;
                    NpcSimStore.MarkDirty();
                }
                // Reason: after one is gone the house waits before it reaches into the town again.
                if (!Reaches(f, t.Town) || (ts.VampireFedDay >= 0 && day - ts.VampireFedDay < QuietDays))
                    return;
                Turn(ts, Candidate(folk), f, day);
                return;
            }
            if (day - ts.VampireFedDay >= FeedEvery && SocietySim.CanAct(v))
                Feed(t, ts, folk, v, f, day, new System.Random(Hash(t.Town + "|blood|" + day)).Next(100) < SeenChance);
        }

        internal static void Turn(TownSim ts, NpcProfile v, LivingVampireSociety.FamilyNow f, int day)
        {
            if (v == null)
                return;
            ts.VampireKey = v.Key;
            ts.VampireFedDay = day;
            ts.VampireSeen = 0;
            NpcProfileStore.AddMemory(v, "I was taken into the blood of " + f.Name + " (" + f.Bloodline + "). I am a vampire now. Nobody in town knows, and nobody must.");
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H308", "of the blood", "{\"who\":" + NpcHandover.Q(v.Name) + ",\"house\":" + NpcHandover.Q(f.Name) + "}");
            // #endregion
        }

        internal static void Feed(TownState t, TownSim ts, List<NpcProfile> folk, NpcProfile v, LivingVampireSociety.FamilyNow f, int day, bool seen)
        {
            NpcProfile prey = Prey(v, folk, day);
            if (prey == null)
                return;
            ts.VampireFedDay = day;
            NpcAilment.Strike(prey, day, "illness", 1);
            NpcProfileStore.AddMemory(prey, "I woke pale and weak, with two small wounds at my neck. I do not know what happened in the night.");
            NpcFeelings.Feel(prey, 0, 0, 10, 0, 0, "I woke with wounds at my neck");
            NpcProfileStore.AddMemory(v, "I fed on " + prey.Name + " in the night while they slept. They did not see me.");
            NpcSimStore.Life(v).Hunger = 0;
            NpcWorldStore.AddEvent(t, prey.Name + " woke pale and weak, with two small wounds at the neck. Nobody knows what came in the night.");
            List<NpcProfile> watch = NpcNightCrime.Watch(folk);
            if (seen && watch.Count > 0)
            {
                NpcProfile guard = watch[Hash(v.Key + "|seen|" + day) % watch.Count];
                ts.VampireSeen++;
                NpcProfileStore.AddMemory(guard, "Before dawn I saw " + v.Name + " slip away from " + prey.Name + "'s house. In the morning " + prey.Name + " was found pale, with wounds at the neck.");
                SocietyDrama.AdjustBelief(guard, "vampire", v.Name, 35, "witness");
                if (ts.VampireSeen >= SeenToName)
                {
                    v.Status = "exiled";
                    v.StatusUntilDay = -1;
                    string text = "The night watch named " + v.Name + " a vampire of " + f.Name + ". " + v.Name + " fled " + t.Town + " before they could be taken.";
                    NpcProfileStore.AddMemory(v, "The watch of " + t.Town + " named me a vampire. I fled before dawn.");
                    NpcWorldStore.AddEvent(t, text);
                    NpcWorldStore.AddNews(t.Region, t.Town, text);
                    foreach (NpcProfile p in folk)
                        if (p != null && p != v && SocietySim.CanAct(p))
                            NpcProfileStore.AddMemory(p, v.Name + " was named a vampire by the night watch and fled the town.");
                    ts.VampireKey = "";
                    ts.VampireSeen = 0;
                }
            }
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H308", "fed", "{\"who\":" + NpcHandover.Q(v.Name) + ",\"on\":" + NpcHandover.Q(prey.Name) + ",\"seen\":" + NpcHandover.B(seen) + "}");
            // #endregion
        }

        /// <summary>Prompt: the secret, for the one who carries it.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            TownSim ts = p != null ? NpcSimStore.Town(p.Region, p.Town) : null;
            if (ts == null || ts.VampireKey.Length == 0 || ts.VampireKey != p.Key)
                return;
            sb.Append("YOUR SECRET: you are a vampire and feed on sleeping neighbours at night. Nobody in town knows. You never admit it, never hint at it, and speak of the pale and wounded as a puzzled neighbour would.\n");
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char ch in s ?? "")
                h = h * 31 + ch;
            uint m = unchecked((uint)h);
            m ^= m >> 16;
            m = unchecked(m * 0x7feb352dU);
            m ^= m >> 15;
            m = unchecked(m * 0x846ca68bU);
            m ^= m >> 16;
            return (int)(m & 0x7fffffff);
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (ts == null || folk == null || folk.Count == 0)
                return "no town";
            LivingVampireSociety.FamilyNow f = LivingVampireSociety.Family(region);
            if (f == null)
                return "ok=False no house in the book for " + region;
            NpcProfile v = ts.VampireKey.Length > 0 ? NpcProfileStore.FindByKey(ts.VampireKey) : null;
            NpcProfile c = v ?? Candidate(folk);
            NpcProfile prey = c != null ? Prey(c, folk, NpcWorldStore.Today()) : null;
            return "ok=" + (f.Name.Length > 0 && c != null) + " house=" + f.Name + " (" + f.Bloodline + ", " + f.Temperament + ", influence " + f.Influence + ", seat " + f.Seat + ")" +
                   " | reaches " + town + ": " + Reaches(f, town) + " | of the blood now: " + (v != null ? v.Name : "nobody") +
                   " | would be: " + (c != null ? c.Name + " (" + c.Occupation + ")" : "nobody") + " | would feed on: " + (prey != null ? prey.Name : "nobody") +
                   " | night watch: " + NpcNightCrime.Watch(folk).Count + " | seen " + ts.VampireSeen + " of " + SeenToName + ", last fed day " + ts.VampireFedDay;
        }
    }
}