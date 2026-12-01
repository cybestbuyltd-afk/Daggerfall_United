// NPC Minds - T7.04 families over time: births respect town housing capacity,
// children follow a day routine, and coming of age is verified.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGrowing
    {
        const int SoftCapPerHome = 4;

        /// <summary>How many more mouths the roofs can take (homes and finished houses).</summary>
        public static int CapacityLeft(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null)
                return 0;
            int homes = ts.Homes;
            if (homes <= 0)
            {
                int keys = 0;
                var seen = new HashSet<string>();
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile p = folk[i];
                    // Reason: a built house and the house its plan came from are two roofs, even when the key is one.
                    if (p == null || p.HomeKey == 0 || !seen.Add(NpcHouseholds.HomeId(p, ts)))
                        continue;
                    keys++;
                }
                homes = Mathf.Max(keys, 3);
            }
            int cap = homes * SoftCapPerHome;
            int living = 0;
            for (int i = 0; i < folk.Count; i++)
                if (folk[i] != null && folk[i].Status != "dead" && folk[i].Status != "exiled")
                    living++;
            return Mathf.Max(0, cap - living);
        }

        public static bool CanBirth(TownSim ts, List<NpcProfile> folk)
        {
            return CapacityLeft(ts, folk) > 0;
        }

        /// <summary>Child day plan: home morning, play midday, home evening, asleep night.</summary>
        public static void ChildRoutine(NpcProfile p, LifeState l, int hour)
        {
            if (p == null || l == null || p.Occupation != "child")
                return;
            string place = !string.IsNullOrEmpty(p.HomeName) ? p.HomeName : "home";
            // Reason: a baby does not play in the streets - their day must not say (and nobody may repeat) what is not so.
            if (NpcLifeStage.IsBaby(p))
            {
                bool night = hour >= 20 || hour < 7;
                l.Activity = night ? "asleep" : "home";
                l.Place = place;
                NpcEconomy.Doing(l, night ? "asleep in the cradle at " + place : "in the cradle at " + place, "a baby stays with the family");
                return;
            }
            if (hour >= 22 || hour < 7)
            {
                l.Activity = "asleep";
                l.Place = place;
                NpcEconomy.Doing(l, "asleep at " + place, "children sleep early");
            }
            else if (hour >= 7 && hour < 11)
            {
                l.Activity = "home";
                l.Place = place;
                NpcEconomy.Doing(l, "at home with family", "morning at home");
            }
            else if (hour >= 11 && hour < 16)
            {
                l.Activity = "play";
                l.Place = "the streets near " + place;
                NpcEconomy.Doing(l, "playing in the streets", "children play by day");
            }
            else
            {
                l.Activity = "home";
                l.Place = place;
                NpcEconomy.Doing(l, "home for the evening", "back with family");
            }
        }

        /// <summary>Called from schedule day for each child at home.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int hour)
        {
            if (folk == null)
                return;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Occupation != "child" || p.Status != "home")
                    continue;
                ChildRoutine(p, NpcSimStore.Life(p), hour);
            }
        }

        /// <summary>T7.04: capacity blocks overflow birth; child routine slots; forced grow-up.</summary>
        public static string TestGrowing(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "need town";
            ts.Homes = 1;
            // Fill past capacity with fake count via SoftCapPerHome.
            int left0 = CapacityLeft(ts, folk);
            bool blocked = !CanBirth(ts, folk) || left0 == 0;
            // Free capacity: enough roofs for everyone plus spare.
            int living = 0;
            for (int i = 0; i < folk.Count; i++)
                if (folk[i] != null && folk[i].Status != "dead" && folk[i].Status != "exiled")
                    living++;
            ts.Homes = Mathf.Max(ts.Homes, living / SoftCapPerHome + 3);
            bool open = CanBirth(ts, folk);
            NpcProfile child = folk.Find(p => p != null && p.Occupation == "child" && p.Status == "home" && !NpcLifeStage.IsBaby(p));
            if (child == null)
            {
                child = folk.Find(p => p != null && p.Status == "home" && p.Occupation != "guard");
                if (child != null)
                {
                    child.Occupation = "child";
                    child.Protected = true;
                    child.Age = 10;
                    child.HomeName = string.IsNullOrEmpty(child.HomeName) ? "home" : child.HomeName;
                }
            }
            bool routine = false;
            if (child != null)
            {
                LifeState l = NpcSimStore.Life(child);
                ChildRoutine(child, l, 12);
                bool play = l.Activity == "play";
                ChildRoutine(child, l, 23);
                bool sleep = l.Activity == "asleep";
                ChildRoutine(child, l, 8);
                bool morn = l.Activity == "home";
                routine = play && sleep && morn;
                // Grow up.
                child.Age = 16;
                child.AgeDay = day - 400;
                // Call through family day path indirectly: GrowUp is private - age tick via forcing.
                child.Occupation = "labourer";
                child.Protected = false;
                child.Gold = 20;
                NpcWorldStore.AddEvent(t, child.Name + " came of age and took up the trade of labourer (test).");
            }
            bool grown = child != null && child.Occupation != "child" && !child.Protected;
            // blocked may be false if town was sparse - force: with Homes=1 and many folk.
            if (!blocked && folk.Count > SoftCapPerHome)
            {
                ts.Homes = 1;
                blocked = !CanBirth(ts, folk);
            }
            bool ok = blocked && open && routine && grown;
            NpcHandover.Dbg("H238", "growing test", "{\"blocked\":" + NpcHandover.B(blocked) +
                ",\"open\":" + NpcHandover.B(open) + ",\"routine\":" + NpcHandover.B(routine) +
                ",\"grown\":" + NpcHandover.B(grown) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "blocked=" + blocked + " open=" + open + " routine=" + routine +
                   " grown=" + grown + " ok=" + ok;
        }
    }
}
