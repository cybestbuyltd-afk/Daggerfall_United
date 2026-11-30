// NPC Minds - F-works-fail: abandoning a saved works motion drops council OfficeRep via PenalizeFailed.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksFailHeal
    {
        /// <summary>F-works-fail: RunSaveFor past SaveDays → PenalizeFailed OfficeRep −4 + memory.</summary>
        public static int HealWorksFail(string hereR, string hereT)
        {
            int n = 0, hurt = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 5)
                    continue;
                NpcProfile by = null;
                if (ots.Council != null && ots.Council.Count > 0)
                    by = NpcProfileStore.FindByKey(ots.Council[0]);
                if (by == null)
                    by = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (by == null)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ot == null)
                    continue;
                n++;
                if (ots.Council == null || ots.Council.Count == 0)
                {
                    ots.Council = new List<string>();
                    ots.Council.Add(by.Key);
                }
                if (ots.Motions == null)
                    ots.Motions = new List<CouncilMotion>();
                const int baseRep = 50;
                foreach (string ck in ots.Council)
                {
                    NpcProfile c = NpcProfileStore.FindByKey(ck);
                    if (c == null) continue;
                    NpcOfficial.SetRepPublic(c, baseRep);
                    if (c.Memories != null)
                        c.Memories.RemoveAll(m => m != null && m.Contains("my standing fell"));
                    if (c.MemoryRecords != null)
                        c.MemoryRecords.RemoveAll(r => r != null && r.Text != null &&
                            r.Text.Contains("my standing fell"));
                }
                // Reason: past SaveDays with unpaid cost forces give-up → PenalizeFailed.
                ots.Motions.RemoveAll(m => m != null &&
                    (m.Status == "saving" || (m.Text != null && m.Text.IndexOf("heal fail") >= 0)));
                ots.Motions.Add(new CouncilMotion
                {
                    Id = NpcSimStore.NextId(),
                    Kind = "works",
                    Text = "heal fail abandon granary fund",
                    ByKey = by.Key,
                    ByName = by.Name,
                    Target = NpcPublicWorks.Granary,
                    Cost = 900,
                    Saved = 12,
                    Day = day - 45,
                    Status = "saving",
                    Why = "heal fail"
                });
                ots.Purse = 0;
                NpcCouncil.RunSaveFor(ot, ots, day, folk);
                int after = NpcOfficial.OfficeRep(by);
                bool fellMem = (by.Memories != null &&
                    by.Memories.Exists(m => m != null && m.Contains("my standing fell"))) ||
                    (by.MemoryRecords != null &&
                     by.MemoryRecords.Exists(r => r != null && r.Text != null &&
                         r.Text.Contains("my standing fell")));
                CouncilMotion done = ots.Motions.Find(m => m != null &&
                    m.Text != null && m.Text.IndexOf("heal fail") >= 0);
                bool ok = done != null && done.Status == "failed" &&
                          after == baseRep - 4 && fellMem;
                if (ok)
                {
                    hurt++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + by.Name + " rep=" + after + " mem=True";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " status=" + (done != null ? done.Status : "none") +
                             " rep=" + after + " mem=" + fellMem;
            }
            if (hurt > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "works_fail_test.txt"),
                    "towns=" + n + " hurt=" + hurt + " sample=" + sample +
                    " ok=" + (hurt > 0 && hurt * 2 >= n));
            }
            catch { }
            return hurt + NpcStandingBallotHeal.HealStandingBallot(hereR, hereT);
        }
    }
}
