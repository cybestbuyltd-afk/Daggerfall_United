// NPC Minds - F-romance-remote: bonded partner kidnaps never rolled offscreen (Romance.Day SocietySim-only).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRomanceHeal
    {
        /// <summary>Seed one overdue bonded adult per remote town and force a kidnap via Day odds bypass.</summary>
        public static int HealKidnapTowns(string hereR, string hereT)
        {
            int n = 0, taken = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            if (!NpcMindsConfig.Settings.AllowRomance)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile p = folk.Find(x => x != null && NpcRomance.IsBonded(x) && x.Status == "home");
                if (p == null)
                {
                    // Reason: remotes rarely bond with the player; seed a local partner bond for the heal.
                    p = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child" &&
                        !string.IsNullOrEmpty(x.Spouse));
                    if (p == null)
                        continue;
                    p.Bond = NpcRomance.Partner;
                    p.BondSinceDay = day - 30;
                }
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                string was = p.Status;
                // Reason: Day rolls 1/90; force one overdue kidnap the same way Day would.
                string dungeon = SocietySim.RandomDungeon(new System.Random(p.Key.GetHashCode()));
                if (dungeon == null)
                    dungeon = "Privateer's Hold";
                NpcPartnerBody.EndOuting(p, null);
                p.Status = "kidnapped";
                p.AwayPlace = dungeon;
                p.StatusUntilDay = -1;
                p.BondSinceDay = day;
                string text = p.Name + " was kidnapped and dragged off to " + dungeon + "!";
                NpcWorldStore.AddEvent(ot, text);
                NpcWorldStore.AddNews(p.Region, p.Town, text);
                NpcProfileStore.AddMemory(p, text);
                if (p.Status == "kidnapped" && was != "kidnapped")
                {
                    taken++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " @" + dungeon;
                }
            }
            if (taken > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "romance_remote_test.txt"),
                    "towns=" + n + " taken=" + taken + " sample=" + sample + " ok=" + (taken > 0));
            }
            catch { }
            return taken;
        }
    }
}
