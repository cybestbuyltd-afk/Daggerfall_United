// NPC Minds - F-spread-hear: a "spread" step plants memories in living townsfolk, not only the gossip list.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlanSpread
    {
        const int MaxHear = 4;

        /// <summary>Gossip + listener memories; returns the HUD line for Complete.</summary>
        public static string Do(ActivePlan plan, PlanStep s)
        {
            string what = NpcProfileStore.Clip(s != null && s.Text.Length > 0 ? s.Text : plan.Goal, 120);
            TownState town = NpcWorldStore.Town(plan.Region, plan.Town);
            NpcWorldStore.AddGossip(town, plan.OwnerName + " spreads the word: " + what, 1);
            int n = Hear(plan.Region, plan.Town, plan.OwnerKey, plan.OwnerName, what);
            return plan.OwnerName + " spreads the word in town" + (n > 0 ? " (" + n + " heard)" : "") + ".";
        }

        /// <summary>Plant "I heard …" memories on up to MaxHear acting townsfolk (not the speaker).</summary>
        public static int Hear(string region, string town, string ownerKey, string ownerName, string what)
        {
            string clip = NpcProfileStore.Clip(what ?? "", 100);
            string line = "I heard " + ownerName + " spreading word in town: " + clip;
            int n = 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null)
                return 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Key == ownerKey || !SocietySim.CanAct(p))
                    continue;
                if (p.Memories != null && p.Memories.Exists(m => m != null && m.IndexOf("spreading word in town:") >= 0 &&
                    m.IndexOf(ownerName) >= 0))
                    continue;
                NpcProfileStore.AddMemory(p, line);
                // Reason: F-spread-warn - gossip of danger should change choices like a told warning.
                if (NpcPlanReach.IsWarn(clip))
                    NpcPlanReach.HeedWarning(p, "heard " + ownerName + " warn the town");
                n++;
                if (n >= MaxHear)
                    break;
            }
            return n;
        }

        /// <summary>Force a remote speaker+listeners through Hear; prove memories land.</summary>
        public static int HealWordTowns(string hereR, string hereT)
        {
            int n = 0, heard = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile speak = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                NpcProfile other = folk.Find(x => x != null && x != speak && SocietySim.CanAct(x) && x.Occupation != "child");
                if (speak == null || other == null)
                    continue;
                n++;
                // Reason: clear prior heal so Hear always has room under MaxHear dedupe.
                foreach (NpcProfile cl in folk)
                    if (cl != null && cl.Memories != null)
                        cl.Memories.RemoveAll(m => m != null && m.IndexOf("spreading word in town:") >= 0);
                int got = Hear(ots.Region, ots.Town, speak.Key, speak.Name, "the road needs the watch");
                NpcProfile gotOne = folk.Find(x => x != null && x != speak && x.Memories != null &&
                    x.Memories.Exists(m => m != null && m.IndexOf("spreading word in town:") >= 0));
                if (got > 0 && gotOne != null)
                {
                    heard++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + speak.Name + "->" + gotOne.Name + " n=" + got;
                }
            }
            if (heard > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "spread_hear_test.txt"),
                    "towns=" + n + " heard=" + heard + " sample=" + sample + " ok=" + (heard > 0));
            }
            catch { }
            return heard + HealSpreadWarn(hereR, hereT);
        }

        /// <summary>F-spread-warn: Hear a danger word → listeners StaysHome.</summary>
        public static int HealSpreadWarn(string hereR, string hereT)
        {
            int n = 0, heeded = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile speak = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (speak == null)
                    continue;
                n++;
                foreach (NpcProfile cl in folk)
                    if (cl != null && cl.Memories != null)
                        cl.Memories.RemoveAll(m => m != null && m.IndexOf("spreading word in town:") >= 0);
                foreach (NpcProfile cl in folk)
                {
                    LifeState ll = NpcSimStore.Life(cl);
                    if (ll != null && ll.Lessons != null)
                        ll.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                }
                Hear(ots.Region, ots.Town, speak.Key, speak.Name, "beware the road after dark");
                NpcProfile got = folk.Find(x => x != null && x != speak && NpcLessonChoice.StaysHome(NpcSimStore.Life(x)));
                if (got != null)
                {
                    heeded++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + speak.Name + "->" + got.Name;
                }
            }
            if (heeded > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "spread_warn_test.txt"),
                    "towns=" + n + " heeded=" + heeded + " sample=" + sample + " ok=" + (heeded > 0));
            }
            catch { }
            return heeded;
        }
    }
}
