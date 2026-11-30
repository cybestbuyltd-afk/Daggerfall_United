// NPC Minds - who belongs with a finished build: shops keep the trade that asked for them; granary/market/watch get
// a fitting keeper as workplace - never an unrelated herbalist "owning" a granary.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSiteStaff
    {
        /// <summary>After a works finishes (or on heal): set owner/workplace so the person matches the building kind.</summary>
        public static void Assign(Project pr, TownSim ts, List<NpcProfile> folk)
        {
            if (pr == null || ts == null || pr.Status != "done")
                return;
            if (pr.Kind == "shop")
            {
                FixShop(pr, folk);
                return;
            }
            if (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse)
                return;
            if (pr.Kind == NpcPublicWorks.Granary)
                SetWork(pr, ts, folk, new[] { "farmer", "merchant", "labourer", "miller" }, "the town granary");
            else if (pr.Kind == NpcPublicWorks.Market)
                SetWork(pr, ts, folk, new[] { "merchant", "cook", "farmer", "fisher" }, "the town market");
            else if (pr.Kind == NpcPublicWorks.Farm)
                // Reason: farmland staff are growers/hands - herbalists belong in an apothecary shop, not the farm.
                SetWork(pr, ts, folk, new[] { "farmer", "labourer" }, "the town farmland");
            else if (pr.Kind == NpcPublicWorks.Watchhouse)
                SetWork(pr, ts, folk, new[] { "guard" }, "the watch house");
            else if (pr.Kind == NpcWorksPick.Guildhall)
                SetWork(pr, ts, folk, new[] { "smith", "carpenter", "weaver", "builder", "tailor" }, "the guild hall");
            else if (pr.Kind == NpcWorksPick.Hall)
            {
                // Reason: hall belongs to the council, not a private owner.
                pr.OwnerKey = "";
                pr.OwnerName = "the council of " + ts.Town;
            }
        }

        static void FixShop(Project pr, List<NpcProfile> folk)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
            // Reason: a child may inherit the shop (OwnerKey stays theirs); an adult guardian runs the counter.
            NpcProfile childOwner = null;
            if (owner != null && owner.Occupation == "child" && owner.Status != "dead" && owner.Status != "exiled")
            {
                childOwner = owner;
                owner = GuardianOf(childOwner, folk);
            }
            else if (owner != null && (!AdultTrade(owner) || !TradeOk(owner.Occupation, GuessTrade(pr.Name))))
                owner = null;
            if (owner == null && folk != null)
            {
                // Reason: F-shop-owner — Ambition*2+Skill among fitting traders, not first foreach.
                string want = GuessTrade(pr.Name);
                owner = NpcShopOwnerPick.Among(folk, want);
                if (owner != null && childOwner == null)
                {
                    pr.OwnerKey = owner.Key;
                    pr.OwnerName = owner.Name;
                }
            }
            if (owner == null)
                return;
            // Reason: herbalist who asked for an apothecary must not be recorded as granary staff.
            if (childOwner == null && !TradeOk(owner.Occupation, GuessTrade(pr.Name)) && TradeJob(owner.Occupation))
            {
                // Rename shop to match their real trade rather than invent a false job.
                string word = ShopWord(owner.Occupation);
                if (!pr.Name.Contains(word))
                    pr.Name = owner.Name.Split(' ')[0] + "'s " + word;
            }
            if (childOwner != null)
            {
                // Reason: child keeps ownership; guardian keeps the till and stands behind the counter.
                childOwner.HasShop = true;
                childOwner.ShopName = pr.Name;
                childOwner.WorkKey = 0;
                childOwner.WorkName = "";
                owner.HasShop = true;
                owner.ShopName = pr.Name;
                if (pr.TemplateKey != 0)
                {
                    owner.WorkKey = pr.TemplateKey;
                    owner.WorkName = pr.Name;
                }
                NpcProfileStore.AddMemory(owner, "I run " + pr.Name + " for " + childOwner.Name + " until they come of age.");
                NpcProfileStore.AddMemory(childOwner, owner.Name + " runs " + pr.Name + " for me until I come of age.");
            }
            else
            {
                owner.HasShop = true;
                if (string.IsNullOrEmpty(owner.ShopName) || owner.ShopName != pr.Name)
                    owner.ShopName = pr.Name;
                if (pr.TemplateKey != 0)
                {
                    // Reason: WorkKey stays the borrowed plan; the door the player opens is KeyOf. WorksHere maps both.
                    owner.WorkKey = pr.TemplateKey;
                    owner.WorkName = pr.Name;
                }
                NpcProfileStore.AddMemory(owner, "I keep " + pr.Name + " - it is my shop.");
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>Adult kin who can stand the counter for a child owner; else any adult trade.</summary>
        public static NpcProfile GuardianOf(NpcProfile child, List<NpcProfile> folk)
        {
            // Reason: F-shop-guardian — warm BallotLean kin (else trade adult), not first foreach.
            return NpcShopGuardianPick.Among(child, folk);
        }

        /// <summary>F-shop-guardian: adult trade eligible to stand a child's counter.</summary>
        public static bool IsAdultTrade(NpcProfile p)
        {
            return AdultTrade(p);
        }

        /// <summary>On enter: put the shopkeeper (or guardian) back at this shop if their WorkKey drifted.</summary>
        public static void HealShopDuty(Project pr)
        {
            if (pr == null || pr.Kind != "shop" || pr.TemplateKey == 0 || string.IsNullOrEmpty(pr.OwnerKey))
                return;
            NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
            if (owner == null)
                return;
            NpcProfile keeper = owner;
            if (owner.Occupation == "child")
            {
                List<NpcProfile> folk = NpcProfileStore.AllInTown(owner.Region, owner.Town);
                keeper = GuardianOf(owner, folk);
            }
            if (keeper == null || !SocietySim.CanAct(keeper))
                return;
            if (keeper.WorkKey == pr.TemplateKey && keeper.WorkName == pr.Name)
                return;
            keeper.WorkKey = pr.TemplateKey;
            keeper.WorkName = pr.Name;
            keeper.HasShop = true;
            if (string.IsNullOrEmpty(keeper.ShopName))
                keeper.ShopName = pr.Name;
            NpcProfileStore.MarkDirty();
        }

        /// <summary>Chord: child keeps OwnerKey; kin guardian gets WorkKey and runs the counter.</summary>
        public static string TestChildShop(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || folk == null)
                return WriteChild("childShop ok=False need town");
            NpcProfile child = null, parent = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Occupation != "child" || p.Status == "dead" || p.Status == "exiled")
                    continue;
                NpcProfile g = GuardianOf(p, folk);
                if (g != null && NpcFamily.IsKin(g, p))
                {
                    child = p;
                    parent = g;
                    break;
                }
            }
            if (child == null || parent == null)
                return WriteChild("childShop ok=False needKin");
            string savedOwner = "", savedName = "";
            int savedTpl = 0;
            Project shop = ts.Projects != null
                ? ts.Projects.Find(x => x != null && x.Kind == "shop" && x.Status == "done") : null;
            bool made = false;
            if (shop == null)
            {
                shop = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = "shop", Name = child.Name.Split(' ')[0] + "'s shop",
                    Status = "done", Progress = 100, TemplateKey = 9101, OwnerKey = child.Key, OwnerName = child.Name,
                };
                if (ts.Projects == null) ts.Projects = new List<Project>();
                ts.Projects.Add(shop);
                made = true;
            }
            else
            {
                savedOwner = shop.OwnerKey;
                savedName = shop.OwnerName;
                savedTpl = shop.TemplateKey;
                shop.OwnerKey = child.Key;
                shop.OwnerName = child.Name;
                if (shop.TemplateKey == 0)
                    shop.TemplateKey = 9101;
            }
            string keepWork = parent.WorkName;
            int keepKey = parent.WorkKey;
            bool keepShop = parent.HasShop;
            string keepShopName = parent.ShopName;
            FixShop(shop, folk);
            bool owned = shop.OwnerKey == child.Key;
            bool run = parent.WorkKey == shop.TemplateKey && parent.WorkName == shop.Name;
            bool childIdle = child.WorkKey == 0;
            bool mem = parent.Memories != null && parent.Memories.Exists(m =>
                m != null && m.IndexOf("run " + shop.Name, System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool ok = owned && run && childIdle && mem;
            // Reason: strip chord scaffolding so the live town is not left with a false child shop.
            if (made)
                ts.Projects.Remove(shop);
            else
            {
                shop.OwnerKey = savedOwner;
                shop.OwnerName = savedName;
                shop.TemplateKey = savedTpl;
            }
            parent.WorkKey = keepKey;
            parent.WorkName = keepWork;
            parent.HasShop = keepShop;
            parent.ShopName = keepShopName;
            if (parent.Memories != null)
                parent.Memories.RemoveAll(m => m != null && m.IndexOf("until they come of age", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (child.Memories != null)
                child.Memories.RemoveAll(m => m != null && m.IndexOf("until I come of age", System.StringComparison.OrdinalIgnoreCase) >= 0);
            child.HasShop = false;
            child.ShopName = "";
            return WriteChild("childShop owned=" + owned + " run=" + run + " childIdle=" + childIdle +
                              " mem=" + mem + " who=" + child.Name + " by=" + parent.Name + " ok=" + ok);
        }

        static string WriteChild(string line)
        {
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "child_shop_test.txt"), line);
            }
            catch { }
            return line;
        }

        /// <summary>F-shop-owner: adult trade that fits an orphan shop's GuessTrade want.</summary>
        public static bool FitsOrphanShop(NpcProfile p, string want)
        {
            return AdultTrade(p) && TradeOk(p.Occupation, want);
        }

        static bool AdultTrade(NpcProfile p)
        {
            if (p == null || !SocietySim.CanAct(p))
                return false;
            string job = p.Occupation ?? "";
            // Reason: children and non-trades must never be recorded as shopkeepers.
            return job != "child" && TradeJob(job);
        }

        static void SetWork(Project pr, TownSim ts, List<NpcProfile> folk, string[] jobs, string label)
        {
            if (folk == null)
                return;
            NpcProfile keep = null;
            // Prefer existing owner if they already fit and are not a shopkeeper of another place.
            NpcProfile cur = NpcProfileStore.FindByKey(pr.OwnerKey);
            if (cur != null && Fits(cur.Occupation, jobs) && !cur.HasShop && (cur.Occupation ?? "") != "child")
                keep = cur;
            // Reason: F-site-keeper — Ambition*2+Skill among fitting idle hands, not first job foreach.
            if (keep == null)
                keep = NpcSiteKeeperPick.Among(folk, jobs);
            if (keep == null)
                return;
            pr.OwnerKey = keep.Key;
            pr.OwnerName = keep.Name;
            // Reason: public-works keeper is not a private shop owner - drop stray stall flags from earlier mis-assign.
            if (keep.HasShop && (string.IsNullOrEmpty(keep.ShopName) || keep.ShopName != pr.Name))
            {
                keep.HasShop = false;
                keep.ShopName = "";
            }
            if (pr.TemplateKey != 0)
            {
                keep.WorkKey = pr.TemplateKey;
                keep.WorkName = string.IsNullOrEmpty(pr.Name) ? label : pr.Name;
            }
            else
                keep.WorkName = string.IsNullOrEmpty(pr.Name) ? label : pr.Name;
            NpcProfileStore.AddMemory(keep, "I work at " + (string.IsNullOrEmpty(pr.Name) ? label : pr.Name) + " in " + ts.Town + ".");
            NpcSimStore.MarkDirty();
        }

        /// <summary>F-site-keeper: occupation is one of the public-work job slots.</summary>
        public static bool FitsJobList(string job, string[] jobs)
        {
            return Fits(job, jobs);
        }

        static bool Fits(string job, string[] jobs)
        {
            if (string.IsNullOrEmpty(job) || jobs == null)
                return false;
            foreach (string j in jobs)
                if (j == job)
                    return true;
            return false;
        }

        static bool TradeJob(string job)
        {
            return job == "smith" || job == "tailor" || job == "alchemist" || job == "herbalist" || job == "merchant" ||
                   job == "cook" || job == "jeweller" || job == "weaver" || job == "fisher" || job == "farmer" || job == "hunter";
        }

        static string GuessTrade(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("apothecar") || n.Contains("herb")) return "herbalist";
            if (n.Contains("smith")) return "smith";
            if (n.Contains("cook")) return "cook";
            if (n.Contains("farm")) return "farmer";
            if (n.Contains("fish")) return "fisher";
            if (n.Contains("cloth") || n.Contains("tailor")) return "tailor";
            if (n.Contains("jewel")) return "jeweller";
            return "merchant";
        }

        static bool TradeOk(string job, string want)
        {
            if (string.IsNullOrEmpty(want))
                return TradeJob(job);
            if (want == "herbalist")
                return job == "herbalist" || job == "alchemist";
            return job == want;
        }

        static string ShopWord(string job)
        {
            switch (job)
            {
                case "smith": return "smithy";
                case "alchemist":
                case "herbalist": return "apothecary";
                case "cook": return "cookshop";
                case "fisher": return "fish stall";
                case "farmer": return "farm stall";
                case "tailor":
                case "weaver": return "cloth shop";
                default: return "shop";
            }
        }

        /// <summary>Heal pass: assign staff for every done public/shop build in town.</summary>
        public static int Heal(TownSim ts)
        {
            if (ts == null)
                return 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
            int n = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done")
                    continue;
                string before = pr.OwnerKey + "|" + pr.OwnerName;
                Assign(pr, ts, folk);
                if (pr.OwnerKey + "|" + pr.OwnerName != before)
                    n++;
            }
            return n;
        }
    }
}
