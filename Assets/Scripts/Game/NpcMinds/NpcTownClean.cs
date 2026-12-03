// NPC Minds - the town's cleaning crew. A body left in the streets is written down, and the next day
// two townspeople are sent to take it to the temple. Nothing is cleared that was not recorded.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcTownClean
    {
        /// <summary>A death in the streets of this town, from the same note the journal already keeps.</summary>
        public static void Note(TownState t, string who)
        {
            if (t == null || string.IsNullOrEmpty(who))
                return;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts.Bodies == null)
                ts.Bodies = new List<string>();
            int day = NpcWorldStore.Today();
            string row = day + "|" + who;
            if (ts.Bodies.Contains(row))
                return;
            ts.Bodies.Add(row);
            while (ts.Bodies.Count > 12)
                ts.Bodies.RemoveAt(0);
            NpcSimStore.MarkDirty();
        }

        /// <summary>True while this person is one of the crew and a body from before today is still in the streets.</summary>
        public static bool OnDuty(NpcProfile p)
        {
            if (p == null || NpcLifeStage.IsChild(p))
                return false;
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (ts == null || string.IsNullOrEmpty(ts.Cleaners))
                return false;
            bool mine = false;
            foreach (string k in ts.Cleaners.Split('|'))
                if (k == p.Key)
                    mine = true;
            if (!mine)
                return false;
            return Waiting(ts, NpcWorldStore.Today()) > 0;
        }

        /// <summary>Sends the crew for bodies left yesterday or earlier, and takes those bodies off the street.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Bodies == null)
                ts.Bodies = new List<string>();
            int waiting = Waiting(ts, day);
            if (waiting == 0)
                return;
            EnsureCrew(ts, folk);
            var crew = new List<NpcProfile>();
            foreach (NpcProfile p in folk)
                if (p != null && OnDuty(p))
                    crew.Add(p);
            if (crew.Count == 0)
                return;
            var names = new List<string>();
            foreach (NpcProfile p in crew)
            {
                names.Add(p.Name);
                NpcProfileStore.AddMemory(p, "The town sent me to take the dead off the streets.");
                NpcEconomy.Doing(NpcSimStore.Life(p), "taking the dead off the streets", "the town sent them to clear the bodies");
            }
            ts.Bodies.RemoveAll(r => Older(r, day));
            string text = string.Join(" and ", names.ToArray()) + " of the cleaning crew took " + waiting +
                          (waiting == 1 ? " body" : " bodies") + " off the streets of " + t.Town + " to the temple.";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            HideCleared(t.Town);
            NpcSimStore.MarkDirty();
            UnityEngine.Debug.Log("NPC Minds clean " + t.Town + ": " + text);
        }

        static int Waiting(TownSim ts, int day)
        {
            if (ts == null || ts.Bodies == null)
                return 0;
            int n = 0;
            foreach (string r in ts.Bodies)
                if (Older(r, day))
                    n++;
            return n;
        }

        static bool Older(string row, int day)
        {
            if (string.IsNullOrEmpty(row))
                return false;
            int cut = row.IndexOf('|');
            int when;
            return cut > 0 && int.TryParse(row.Substring(0, cut), out when) && when < day;
        }

        static void EnsureCrew(TownSim ts, List<NpcProfile> folk)
        {
            if (!string.IsNullOrEmpty(ts.Cleaners))
            {
                string[] keys = ts.Cleaners.Split('|');
                int alive = 0;
                foreach (string k in keys)
                {
                    NpcProfile p = NpcProfileStore.FindByKey(k);
                    if (p != null && p.Status != "dead" && p.Status != "exiled")
                        alive++;
                }
                if (alive >= 2)
                    return;
            }
            var pick = new List<NpcProfile>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || NpcLifeStage.IsChild(p) || p.StoryPerson)
                    continue;
                string job = (p.Occupation ?? "").ToLowerInvariant();
                if (job.IndexOf("priest") >= 0 || job.IndexOf("heal") >= 0 || job.IndexOf("labor") >= 0 || job.IndexOf("grave") >= 0)
                    pick.Insert(0, p);
                else
                    pick.Add(p);
            }
            if (pick.Count == 0)
                return;
            string a = pick[0].Key;
            string b = pick.Count > 1 ? pick[1].Key : pick[0].Key;
            ts.Cleaners = a + "|" + b;
            NpcProfileStore.AddMemory(pick[0], "The town named me to the crew that clears the streets.");
            if (pick.Count > 1)
                NpcProfileStore.AddMemory(pick[1], "The town named me to the crew that clears the streets.");
        }

        /// <summary>Dead foes still lying in this town are taken away once the crew has done the day's work.</summary>
        static void HideCleared(string town)
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded || gps.CurrentLocation.Name != town)
                return;
            if (gm.PlayerEnterExit != null && gm.PlayerEnterExit.IsPlayerInsideDungeon)
                return;
            foreach (DaggerfallEntityBehaviour b in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (b == null || b.Entity == null || b.Entity.CurrentHealth > 0)
                    continue;
                if (b.gameObject != null)
                    b.gameObject.SetActive(false);
            }
        }
    }
}
