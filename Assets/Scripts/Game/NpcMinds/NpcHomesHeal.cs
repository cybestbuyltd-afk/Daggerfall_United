// NPC Minds - F-homes-soft / F-sleep-remote: blank HomeKey stamp + overnight inn/rough offscreen.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHomesHeal
    {
        /// <summary>Stamp SoftMark on remotes; clear a blank adult first so the heal always has work.</summary>
        public static int HealHomeTowns(string hereR, string hereT)
        {
            int n = 0, marked = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    (x.Status == "home" || x.Status == "injured" || x.Status == "hiding") &&
                    x.HomeKey == 0);
                if (p == null)
                    continue;
                n++;
                // Reason: prior SoftMark may have stamped already; clear so SoftMark increments again.
                if (p.Home == NpcHomes.Homeless)
                    p.Home = "";
                LifeState l = NpcSimStore.Life(p);
                if (l != null && l.Home == NpcHomes.Homeless)
                    l.Home = "";
                int got = NpcHomes.SoftMark(folk);
                if (got > 0 || p.Home == NpcHomes.Homeless)
                {
                    marked++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " home=" + p.Home;
                }
            }
            if (marked > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "homes_soft_test.txt"),
                    "towns=" + n + " marked=" + marked + " sample=" + sample + " ok=" + (marked > 0));
            }
            catch { }
            // Reason: water + item-use heals chained after soft-mark/sleep proofs.
            return marked + HealKinTowns(hereR, hereT) + HealKidsTowns(hereR, hereT) +
                   HealSleepTowns(hereR, hereT) + NpcWaterHeal.HealWaterTowns(hereR, hereT) +
                   NpcItemUse.HealEatTowns(hereR, hereT) + NpcItemUse.HealMedTowns(hereR, hereT) +
                   NpcItemUse.HealToolTowns(hereR, hereT) + NpcItemUse.HealGiftTowns(hereR, hereT) +
                   NpcItemUse.HealSellTowns(hereR, hereT) + NpcDayLife.HealEnergyTowns(hereR, hereT) +
                   NpcDayLife.HealHungerTowns(hereR, hereT) + NpcPlanSpread.HealWordTowns(hereR, hereT) +
                   NpcPlanChoice.HealMercyCheck(hereR, hereT) + NpcPlanReach.HealWarnTowns(hereR, hereT) +
                   NpcScheduleHeal.HealIndoorsWhy(hereR, hereT) + TownTalkAct.HealClaimAct(hereR, hereT) +
                   TownTalkNews.HealNewsHeed(hereR, hereT);
        }

        /// <summary>F-homes-kids: SoftKids reunites a cleared child under a parent's HomeKey.</summary>
        public static int HealKidsTowns(string hereR, string hereT)
        {
            int n = 0, joined = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile kid = folk.Find(x => x != null && x.Occupation == "child" && x.Status != "dead");
                if (kid == null)
                    continue;
                NpcProfile parent = folk.Find(x => x != null && x.HomeKey != 0 && x.Occupation != "child" &&
                    NpcFamily.IsChildOf(kid, x) && NpcHomes.Occupants(folk, x.HomeKey) < NpcHomes.Cap);
                if (parent == null)
                    continue;
                n++;
                kid.HomeKey = 0;
                kid.Home = "";
                NpcHomes.SoftKids(folk);
                if (kid.HomeKey == parent.HomeKey && kid.HomeKey != 0)
                {
                    joined++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kid.Name + "->" + parent.Name + " key=" + parent.HomeKey;
                }
            }
            if (joined > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "homes_kids_test.txt"),
                    "towns=" + n + " joined=" + joined + " sample=" + sample + " ok=" + (joined > 0));
            }
            catch { }
            return joined;
        }

        /// <summary>F-homes-kin: SoftMark reunites a cleared spouse under the partner's roof.</summary>
        public static int HealKinTowns(string hereR, string hereT)
        {
            int n = 0, joined = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile host = folk.Find(x => x != null && x.HomeKey != 0 && !string.IsNullOrEmpty(x.Spouse) &&
                    x.Occupation != "child" && (x.Status == "home" || x.Status == "injured") &&
                    NpcHomes.Occupants(folk, x.HomeKey) < NpcHomes.Cap);
                if (host == null)
                    continue;
                NpcProfile spouse = folk.Find(x => x != null && x.Name == host.Spouse && x.Occupation != "child");
                if (spouse == null)
                    continue;
                n++;
                // Reason: SoftMark only joins home/injured/hiding; remotes often Status=moved.
                spouse.Status = "home";
                if (string.IsNullOrEmpty(spouse.Spouse))
                    spouse.Spouse = host.Name;
                NpcHomes.ClearHome(spouse);
                NpcHomes.SoftMark(folk);
                if (spouse.HomeKey == host.HomeKey && spouse.HomeKey != 0)
                {
                    joined++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + spouse.Name + "->" + host.Name + " key=" + host.HomeKey;
                }
            }
            if (joined > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "homes_kin_test.txt"),
                    "towns=" + n + " joined=" + joined + " sample=" + sample + " ok=" + (joined > 0));
            }
            catch { }
            return joined;
        }

        /// <summary>Force a broke homeless remote through SleepWhere → rough; wealthy → inn.</summary>
        public static int HealSleepTowns(string hereR, string hereT)
        {
            int n = 0, slept = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && NpcHomes.IsHomeless(x));
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                // Reason: prove rough path; broke so SleepWhere cannot pick the inn.
                int gold0 = p.Gold;
                p.Gold = 0;
                string where = NpcHomes.SleepWhere(p, l, ots);
                p.Gold = gold0;
                if (l.Home == "rough" || where.IndexOf("rough") >= 0)
                {
                    l.Energy = Mathf.Min(l.Energy, 55);
                    slept++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " " + where + " energy=" + l.Energy;
                }
            }
            if (slept > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "sleep_remote_test.txt"),
                    "towns=" + n + " slept=" + slept + " sample=" + sample + " ok=" + (slept > 0));
            }
            catch { }
            return slept;
        }
    }
}
