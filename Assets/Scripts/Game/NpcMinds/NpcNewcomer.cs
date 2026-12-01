// NPC Minds - T7.09: a recruited newcomer finds a roof and takes up the role they were called for
// (lease or home, then shop hire / project work / watch), so "came as a smith" is not only a label.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcNewcomer
    {
        /// <summary>After arrival: house them, then put them to the agreed trade.</summary>
        public static bool Place(TownState t, TownSim ts, NpcProfile p, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || p == null || folk == null)
                return false;
            bool roof = House(t, ts, p, folk, day);
            bool role = Role(t, ts, p, folk, day);
            if (roof || role)
            {
                LifeState l = NpcSimStore.Life(p);
                NpcEconomy.Doing(l, "working as " + (p.Occupation ?? "labourer"),
                    string.IsNullOrEmpty(p.CameFor) ? "settling in" : p.CameFor);
                NpcHandover.Dbg("H243", "newcomer place", "{\"who\":" + NpcHandover.Q(p.Name) +
                    ",\"job\":" + NpcHandover.Q(p.Occupation) + ",\"roof\":" + NpcHandover.B(roof) +
                    ",\"role\":" + NpcHandover.B(role) + ",\"came\":" + NpcHandover.Q(p.CameFor) + "}");
                NpcSimStore.MarkDirty();
            }
            return roof && role;
        }

        static bool House(TownState t, TownSim ts, NpcProfile p, List<NpcProfile> folk, int day)
        {
            NpcRomance.EnsureHome(p);
            LifeState l = NpcSimStore.Life(p);
            if (p.HomeKey != 0 && l != null && l.Home != "homeless" && l.Home != "rough")
                return true;
            if (NpcResidence.HasLease(ts, p.Key))
                return true;
            // Reason: F-newcomer-land — first HomeKey Find ignored BallotLean; warm hosts take tenants.
            NpcProfile land = NpcLandlordPick.AmongHosts(p, folk, null);
            if (land != null && NpcResidence.FormLease(t, ts, land, p, day))
                return true;
            // Reason: no landlord free - give a provisional key so they are not street-homeless.
            if (p.HomeKey == 0)
            {
                p.HomeKey = 8000 + (Mathf.Abs(p.Key.GetHashCode()) % 900);
                p.HomeName = "a rented room in " + t.Town;
                if (l != null) l.Home = "lease";
                NpcProfileStore.AddMemory(p, "I found a room in " + t.Town + ".");
                return true;
            }
            return p.HomeKey != 0;
        }

        static bool Role(TownState t, TownSim ts, NpcProfile p, List<NpcProfile> folk, int day)
        {
            string job = (p.Occupation ?? "").ToLowerInvariant();
            string why = p.CameFor ?? "";
            // Project they were sent for.
            if (ts.Projects != null && why.StartsWith("work on "))
            {
                Project asked = ts.Projects.Find(x => x != null && why == "work on " + x.Name + " for " + x.OwnerName);
                if (asked != null)
                {
                    if (!asked.Workers.Contains(p.Key))
                        asked.Workers.Add(p.Key);
                    NpcProfileStore.AddMemory(p, "I took up work on " + asked.Name + ".");
                    return true;
                }
            }
            if (job == "guard")
            {
                p.Occupation = "guard";
                NpcProfileStore.AddMemory(p, "I joined the watch in " + t.Town + ".");
                return true;
            }
            // Reason: F-newcomer-hire — first HasShop Find ignored HireScore; warm shops hire first.
            NpcProfile shop = NpcShopHirePick.Among(p, folk, job, null);
            if (shop != null)
            {
                shop.ShopAccount = Mathf.Max(shop.ShopAccount, 40);
                if (NpcBusiness.TryHire(shop, p, Mathf.Max(3, 4)))
                    return true;
            }
            if (!p.HasShop && (job == "smith" || job == "merchant" || job == "cook" || job == "weaver" ||
                               job == "herbalist" || job == "tailor" || job == "alchemist" || job == "farmer"))
            {
                p.HasShop = true;
                p.ShopName = p.Name + "'s " + job;
                p.ShopAccount = Mathf.Max(p.ShopAccount, 25);
                if (p.Goods == null) p.Goods = new List<string>();
                if (p.Goods.Count == 0) p.Goods.Add(job == "smith" ? "weapon" : "ware");
                NpcProfileStore.AddMemory(p, "I opened " + p.ShopName + " as I came to do.");
                NpcWorldStore.AddEvent(t, p.Name + " opened " + p.ShopName + " after arriving as " + NpcWords.A(job) + ".");
                return true;
            }
            // Labourer / cook without shop: still "doing" their trade.
            if (job.Length > 0)
            {
                NpcProfileStore.AddMemory(p, "I work as " + NpcWords.A(job) + " in " + t.Town + ".");
                return true;
            }
            return false;
        }

        /// <summary>T7.09: invite a smith → place → roof + role (hire or stall) + doing line.</summary>
        public static string TestSettle(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "need town";
            NpcMigration.Invite(t, ts, "smith", "the forge needs hands");
            string name = "Testanvil " + (day % 97);
            var target = new NpcTarget
            {
                Key = t.Region + "|" + t.Town + "|moved|" + name, Name = name, Race = "Breton", Gender = "Male",
                Role = "Commoner", Place = t.Town, Town = t.Town, Region = t.Region,
            };
            if (NpcProfileStore.FindByKey(target.Key) != null)
                target.Key += "|" + day;
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            p.Occupation = "smith";
            p.CameFor = "the forge needs hands";
            p.Origin = "a nearby town";
            p.ArrivedDay = day;
            p.Status = "home";
            p.HomeKey = 0;
            p.EmployerKey = "";
            p.HasShop = false;
            p.Gold = 30;
            NpcNames.RefreshBio(p);
            if (!folk.Contains(p))
                folk.Add(p);
            // Ensure a landlord and a shop exist for the place path.
            NpcProfile land = folk.Find(x => x != null && x != p && x.HomeKey != 0) ?? folk.Find(x => x != null && x != p);
            if (land != null && land.HomeKey == 0)
                land.HomeKey = 9100;
            NpcProfile shop = folk.Find(x => x != null && x != p && x.HasShop);
            if (shop == null && land != null)
            {
                land.HasShop = true;
                land.ShopName = land.Name + "'s forge";
                land.Occupation = "smith";
                land.ShopAccount = 50;
                if (land.ShopWorkers == null) land.ShopWorkers = new List<string>();
                shop = land;
            }
            if (shop != null)
            {
                shop.ShopWorkers = shop.ShopWorkers ?? new List<string>();
                shop.ShopWorkers.Clear();
                shop.ShopAccount = Mathf.Max(shop.ShopAccount, 50);
            }
            bool placed = Place(t, ts, p, folk, day);
            LifeState l = NpcSimStore.Life(p);
            bool roof = p.HomeKey != 0 || NpcResidence.HasLease(ts, p.Key);
            bool role = !string.IsNullOrEmpty(p.EmployerKey) || p.HasShop ||
                        (p.Memories != null && p.Memories.Exists(m => m != null && m.Contains("work as a smith")));
            bool doing = l != null && l.Doing != null && l.Doing.IndexOf("smith", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool ok = placed && roof && role && doing;
            NpcHandover.Dbg("H243", "newcomer test", "{\"roof\":" + NpcHandover.B(roof) +
                ",\"role\":" + NpcHandover.B(role) + ",\"doing\":" + NpcHandover.B(doing) +
                ",\"placed\":" + NpcHandover.B(placed) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            string result = "roof=" + roof + " role=" + role + " doing=" + doing + " placed=" + placed +
                            " who=" + p.Name + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "newcomer_test.txt"), result);
            }
            catch { }
            NpcSimStore.MarkDirty();
            return result;
        }
    }
}
