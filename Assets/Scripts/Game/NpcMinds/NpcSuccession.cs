// NPC Minds - T7.02 succession: when someone dies, assets and obligations pass to an heir,
// and essential roles (guard, priest, council, shop) are filled so the town keeps working.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSuccession
    {
        /// <summary>After the will picks an heir: shop till, home, leases, staff, and essential roles.</summary>
        public static void Apply(NpcProfile dead, NpcProfile heir, TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (dead == null || heir == null || t == null)
                return;
            if (ts == null)
                ts = NpcSimStore.Town(t.Region, t.Town);
            PassShop(dead, heir, t);
            PassHome(dead, heir, t);
            PassLeases(dead, heir, ts);
            PassStaff(dead, heir, folk);
            ReplaceEssential(dead, heir, t, ts, folk);
            NpcHandover.Dbg("H236", "succession", "{\"dead\":" + NpcHandover.Q(dead.Name) +
                ",\"heir\":" + NpcHandover.Q(heir.Name) + ",\"shop\":" + NpcHandover.B(heir.HasShop) +
                ",\"home\":" + heir.HomeKey + ",\"job\":" + NpcHandover.Q(heir.Occupation) + "}");
            NpcSimStore.MarkDirty();
        }

        static void PassShop(NpcProfile dead, NpcProfile heir, TownState t)
        {
            if (!dead.HasShop)
                return;
            // Reason: Family.Settle may already have flipped HasShop - still move the till and stock.
            heir.HasShop = true;
            if (string.IsNullOrEmpty(heir.ShopName))
                heir.ShopName = dead.ShopName;
            heir.ShopAccount += Mathf.Max(0, dead.ShopAccount);
            heir.ShopOpenHour = dead.ShopOpenHour > 0 ? dead.ShopOpenHour : 8;
            heir.ShopCloseHour = dead.ShopCloseHour > heir.ShopOpenHour ? dead.ShopCloseHour : 18;
            if (dead.ShopWorkers != null && dead.ShopWorkers.Count > 0)
            {
                if (heir.ShopWorkers == null)
                    heir.ShopWorkers = new List<string>();
                foreach (string k in dead.ShopWorkers)
                    if (!heir.ShopWorkers.Contains(k) && k != heir.Key)
                        heir.ShopWorkers.Add(k);
            }
            if (dead.Goods != null && dead.Goods.Count > 0)
            {
                if (heir.Goods == null)
                    heir.Goods = new List<string>();
                heir.Goods.AddRange(dead.Goods);
                dead.Goods.Clear();
            }
            dead.HasShop = false;
            dead.ShopAccount = 0;
            dead.ShopWorkers = new List<string>();
            NpcWorldStore.AddEvent(t, heir.Name + " inherited " + heir.ShopName + " and its till.");
        }

        internal static void PassHome(NpcProfile dead, NpcProfile heir, TownState t)
        {
            if (dead.HomeKey == 0)
                return;
            int key = dead.HomeKey;
            if (heir.HomeKey == 0 || heir.HomeKey == key)
            {
                string was = dead.HomeName;
                heir.HomeKey = key;
                heir.HomeName = was;
                // Reason: a house called after the one who died is the heir's house from now on, for all who live in
                // it - it was called after the dead for good (a child heir waits; the grown of the house name it).
                if (was == dead.Name + "'s house" && heir.Occupation != "child")
                {
                    heir.HomeName = heir.Name + "'s house";
                    foreach (NpcProfile p in NpcProfileStore.AllInTown(heir.Region, heir.Town))
                        if (p != dead && p.Status != "dead" && p.Status != "exiled" && p.HomeKey == key && p.HomeName == was)
                            p.HomeName = heir.HomeName;
                }
                NpcSimStore.Life(heir).Home = "";
                NpcWorldStore.AddEvent(t, heir.Name + " inherited the house of " + dead.Name + ".");
            }
            dead.HomeKey = 0;
            dead.HomeName = "";
            NpcHouseName.Publish(key, false, heir.Region, heir.Town);
        }

        static void PassLeases(NpcProfile dead, NpcProfile heir, TownSim ts)
        {
            if (ts == null || ts.Leases == null)
                return;
            NpcResidence.Ensure(ts);
            for (int i = 0; i < ts.Leases.Count; i++)
            {
                NpcLease l = NpcLease.OpenWith(ts.Leases[i], dead.Key);
                if (l == null)
                    continue;
                // Dead was landlord: heir collects (an heir who was the tenant owes nobody). Dead was tenant: lease ends.
                if (l.Landlord == dead.Key && l.Tenant != heir.Key)
                    l.Landlord = heir.Key;
                else
                    l.Status = "closed";
                ts.Leases[i] = l.Row();
            }
        }

        static void PassStaff(NpcProfile dead, NpcProfile heir, List<NpcProfile> folk)
        {
            if (folk == null)
                return;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile w = folk[i];
                if (w != null && w.EmployerKey == dead.Key)
                {
                    w.EmployerKey = heir.Key;
                    NpcProfileStore.AddMemory(w, "I now work for " + heir.Name + " after " + dead.Name + " died.");
                }
            }
        }

        /// <summary>F-replace-pick: among idle labour/adventurers, prefer Ambition + warm lean to the dead.</summary>
        public static NpcProfile AmongReplacers(NpcProfile dead, List<NpcProfile> folk)
        {
            if (dead == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == dead || p.Status != "home" || !SocietySim.CanAct(p))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (p.Occupation != "labourer" && p.Occupation != "adventurer" && l.IdleDays < 2)
                    continue;
                // Reason: F-replace-pick — first Find ignored Ambition and ties to the deceased.
                int score = l.Ambition * 2 + NpcTiesRich.BallotLean(p, dead);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Essential trades and council seats do not stay empty.</summary>
        public static void ReplaceEssential(NpcProfile dead, NpcProfile heir, TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (dead == null || folk == null)
                return;
            string job = dead.Occupation ?? "";
            bool need = job == "guard" || job == "priest" || job == "herbalist" ||
                        (ts != null && ts.Council != null && ts.Council.Contains(dead.Key));
            if (!need)
                return;
            NpcProfile take = heir;
            if (take == null || take.Status == "dead" || take.Occupation == job)
                take = AmongReplacers(dead, folk);
            if (take == null)
                return;
            if (job == "guard" || job == "priest" || job == "herbalist")
            {
                string was = take.Occupation;
                take.Occupation = job;
                NpcWorldStore.AddEvent(t, take.Name + " took up as " + job + " after " + dead.Name + " died" +
                                      (was != job ? " (was " + was + ")" : "") + ".");
            }
            if (ts != null && ts.Council != null && ts.Council.Contains(dead.Key))
            {
                ts.Council.Remove(dead.Key);
                if (!ts.Council.Contains(take.Key))
                    ts.Council.Add(take.Key);
                NpcWorldStore.AddEvent(t, take.Name + " took " + dead.Name + "'s seat on the council.");
            }
        }

        /// <summary>F-dead-shop: Estate settled but dead still HasShop (Gwynyrrya Moorwing cook stall).</summary>
        public static int HealDeadShops()
        {
            int n = 0;
            string sample = "";
            List<NpcProfile> all = NpcProfileStore.All();
            if (all == null)
                return 0;
            for (int i = 0; i < all.Count; i++)
            {
                NpcProfile dead = all[i];
                if (dead == null || dead.Status != "dead" || !dead.HasShop)
                    continue;
                string shop = dead.ShopName ?? "";
                NpcProfile heir = null;
                for (int j = 0; j < all.Count; j++)
                {
                    NpcProfile p = all[j];
                    if (p == null || p == dead || p.Status == "dead")
                        continue;
                    if (!string.IsNullOrEmpty(shop) && p.ShopName == shop)
                    { heir = p; break; }
                }
                if (heir != null && !heir.HasShop)
                {
                    heir.HasShop = true;
                    heir.ShopAccount += Mathf.Max(0, dead.ShopAccount);
                    if (string.IsNullOrEmpty(heir.ShopName))
                        heir.ShopName = shop;
                    NpcProfileStore.AddMemory(heir, "I keep " + shop + " after " + dead.Name + " died.");
                }
                dead.HasShop = false;
                dead.ShopAccount = 0;
                dead.ShopWorkers = new List<string>();
                n++;
                if (sample.Length == 0)
                    sample = dead.Name + "->" + (heir != null ? heir.Name : "?") + " " + shop;
            }
            if (n > 0)
                NpcProfileStore.Save(); // Reason: MarkDirty alone waits 180s; chord evidence needs disk now.
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "dead_shop_test.txt"),
                    "cleared=" + n + " sample=" + sample + " ok=" + (n > 0));
            }
            catch { }
            return n;
        }

        /// <summary>T7.02: shop owner dies; spouse heir gets shop+till+home; staff rebind; role filled.</summary>
        public static string TestSuccession(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcProfile owner = folk.Find(p => p != null && p.Status == "home" && SocietySim.CanAct(p));
            NpcProfile heir = folk.Find(p => p != null && p != owner && p.Status == "home" && SocietySim.CanAct(p));
            NpcProfile worker = folk.Find(p => p != null && p != owner && p != heir && p.Status == "home");
            if (owner == null || heir == null)
                return "no pair";
            owner.HasShop = true;
            owner.ShopName = owner.Name + "'s shop";
            owner.ShopAccount = 50;
            owner.ShopOpenHour = 8;
            owner.ShopCloseHour = 18;
            owner.HomeKey = owner.HomeKey != 0 ? owner.HomeKey : 9100;
            owner.HomeName = owner.Name + "'s house";
            owner.Occupation = "merchant";
            owner.Gold = 40;
            owner.Spouse = heir.Name;
            heir.Spouse = owner.Name;
            heir.HasShop = false;
            heir.HomeKey = 0;
            heir.Gold = 5;
            if (worker != null)
            {
                owner.ShopWorkers = new List<string> { worker.Key };
                worker.EmployerKey = owner.Key;
                worker.WageDay = 5;
                worker.HasShop = false;
            }
            // Simulate death without full PassAway side effects.
            owner.Status = "dead";
            int till = owner.ShopAccount;
            int home = owner.HomeKey;
            Apply(owner, heir, t, ts, folk);
            // Gold will already handled by Family.Settle in life - here Apply does assets.
            bool shopOk = heir.HasShop && heir.ShopAccount >= till;
            bool homeOk = heir.HomeKey == home;
            bool staffOk = worker == null || worker.EmployerKey == heir.Key;
            // Essential: kill a guard and replace.
            NpcProfile guard = folk.Find(p => p != null && p.Status == "home" && p != heir && p != worker);
            bool roleOk = true;
            if (guard != null)
            {
                guard.Occupation = "guard";
                guard.Status = "dead";
                NpcProfile spare = folk.Find(p => p != null && p.Status == "home" && p != heir &&
                    p != worker && p != guard);
                ReplaceEssential(guard, spare, t, ts, folk);
                roleOk = spare != null && spare.Occupation == "guard";
            }
            bool ok = shopOk && homeOk && staffOk && roleOk;
            NpcHandover.Dbg("H236", "succession test", "{\"shop\":" + NpcHandover.B(shopOk) +
                ",\"home\":" + NpcHandover.B(homeOk) + ",\"staff\":" + NpcHandover.B(staffOk) +
                ",\"role\":" + NpcHandover.B(roleOk) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            string result = "shop=" + shopOk + " home=" + homeOk + " staff=" + staffOk + " role=" + roleOk +
                            " heir=" + heir.Name + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "succession_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
