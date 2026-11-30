// NPC Minds - who people become from what they did. Every theft, brave deed and adventure is counted; the town's
// own record decides what it calls someone (a hero of the town, a known thief) - never the AI. A dishonest person
// who keeps getting away with it grows bolder and in time lives by stealing; one caught again and again is shunned.
// Victims grow warier, heroes braver; and what the town calls you is told to you and to everyone who talks of you.
using System.Text;

namespace NpcMinds
{
    public static class NpcReputation
    {
        const int HeroDeeds = 3, ThiefThefts = 3;

        public static void AfterTheft(TownState t, NpcProfile thief, NpcProfile victim, bool caught, string text)
        {
            if (!NpcEconomy.On)
                return;
            LifeState l = NpcSimStore.Life(thief);
            l.Thefts++;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            NpcSimStore.Remember(ts, "crime", text, caught ? thief.Name : "");
            NpcTraits.Shape(victim, "caution", 3, "lock the door and watch my purse");
            NpcTraits.Shape(victim, "generosity", -1, null);
            if (caught)
                NpcTraits.Shape(thief, "caution", 4, "the watch has sharp eyes");
            else
                NpcTraits.Shape(thief, "honesty", -3, "taking is easier than earning");
            // Reason: crime becomes a way of life only after repeated success, not after one bad day.
            if (l.Thefts >= ThiefThefts && thief.Occupation != "thief" && thief.Occupation != "child" && !thief.Protected && l.Honesty < 30)
            {
                NpcProfileStore.AddMemory(thief, "I gave up honest work. I live by what I take now.");
                NpcWorldStore.AddEvent(t, thief.Name + " has given up honest work - folk say they live by stealing now.");
                thief.Occupation = "thief";
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>A plan or own deed ended: those who did it are shaped by it, and brave deeds are counted.</summary>
        public static void FromPlan(ActivePlan plan, bool success, string summary)
        {
            if (plan == null || !NpcEconomy.On)
                return;
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            NpcTraits.FromDeed(owner, plan.Goal, success);
            NpcFestivals.FromPlan(plan, success, summary);
            if (!success || owner == null)
                return;
            NpcSimStore.Life(owner).Deeds++;
            foreach (string k in plan.Allies)
            {
                NpcProfile a = NpcProfileStore.FindByKey(k);
                if (a != null)
                {
                    NpcSimStore.Life(a).Deeds++;
                    NpcTraits.FromDeed(a, plan.Goal, true);
                }
            }
        }

        public static void Adventure(NpcProfile p, TownState t, string place, bool won)
        {
            if (!NpcEconomy.On)
                return;
            if (won)
            {
                NpcSimStore.Life(p).Deeds++;
                NpcTraits.Shape(p, "courage", 2, "fortune favours the bold - " + place + " paid well");
                NpcSimStore.Remember(NpcSimStore.Town(t.Region, t.Town), "deed", p.Name + " came back from " + place + " with treasure.", p.Name);
            }
            else
                NpcTraits.Shape(p, "caution", 4, place + " nearly killed me - go better prepared");
        }

        /// <summary>What the town calls this person, from their record alone; "" when nothing stands out. With a viewer,
        /// only what that viewer knows counts (see Knows).</summary>
        public static string Title(NpcProfile p, NpcProfile viewer = null)
        {
            bool firsthand;
            return Title(p, viewer, out firsthand);
        }

        static string Title(NpcProfile p, NpcProfile viewer, out bool firsthand)
        {
            firsthand = false;
            if (!NpcEconomy.On)
                return "";
            LifeState l = NpcSimStore.Life(p);
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            int defences = 0, caught = 0;
            foreach (string h in ts.History)
            {
                string[] f = h.Split('|');
                if (f.Length < 4 || !f[3].Contains(p.Name))
                    continue;
                bool seen = false;
                if (viewer != null && !Knows(viewer, p, f, out seen))
                    continue;
                if (viewer != null && seen) firsthand = true;
                if (f[1] == "defence") defences++;
                if (f[1] == "crime") caught++;
            }
            // Reason: deeds far from home are only known to those who were there or who heard the tale.
            if (viewer != null && viewer.Key != p.Key && l.Deeds >= HeroDeeds && defences == 0 && (Hash(viewer.Key, p.Key) % 100) >= NpcSimStore.Life(viewer).Sociability)
                l = new LifeState();
            if (viewer != null && viewer.Key != p.Key && p.Occupation == "thief" && caught == 0)
                return "";
            if (caught >= 2 || (p.Occupation == "thief" && caught >= 1))
                return "a known thief";
            if (defences >= 1 && l.Deeds >= HeroDeeds)
                return "a hero of " + p.Town;
            if (defences >= 1)
                return "one who stood up for " + p.Town;
            if (l.Deeds >= HeroDeeds)
                return "a seasoned adventurer";
            return "";
        }

        /// <summary>
        /// Does this viewer know of this record entry about someone? Firsthand when named in it (they were there);
        /// a defence of the town and a thief the watch caught are public in that town; anything else only reaches
        /// sociable people as rumour. Reason: reputation must follow what each person could know, not the whole record.
        /// </summary>
        static bool Knows(NpcProfile viewer, NpcProfile subject, string[] entry, out bool firsthand)
        {
            firsthand = viewer.Key == subject.Key || entry[3].Contains(viewer.Name);
            if (firsthand)
                return true;
            bool local = viewer.Region == subject.Region && viewer.Town == subject.Town;
            if (local && (entry[1] == "defence" || entry[1] == "crime"))
                return true;
            return (Hash(viewer.Key, entry[0] + entry[2]) % 100) < NpcSimStore.Life(viewer).Sociability / 2;
        }

        static int Hash(string a, string b)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in a + "|" + b)
                    h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        const int MaxKnownOthers = 3, MaxScan = 60;

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            string title = Title(p);
            if (title.Length > 0)
                sb.Append("The town knows you as ").Append(title).Append(" - that is your true reputation here; carry it.\n");
            if (NpcSimStore.Life(p).Thefts > 0 && title != "a known thief")
                sb.Append("Secretly, you have stolen ").Append(NpcSimStore.Life(p).Thefts).Append(" time(s); nobody must find out.\n");
            // What this person knows of others here - only what they saw or heard, marked as such.
            int told = 0, scanned = 0;
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
            {
                if (told >= MaxKnownOthers || scanned++ >= MaxScan)
                    break;
                if (o.Key == p.Key || o.Status == "dead")
                    continue;
                bool firsthand;
                string t = Title(o, p, out firsthand);
                if (t.Length == 0)
                    continue;
                sb.Append(o.Name).Append(" is ").Append(t).Append(firsthand ? " (you saw it yourself).\n" : " (so folk say - a rumour, not something you saw).\n");
                told++;
            }
        }
    }
}
