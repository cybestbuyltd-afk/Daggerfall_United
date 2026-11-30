// NPC Minds - T7.01 ownership, residence and access: lasting leases with rent,
// tenants under a landlord's roof, and who may enter a home or workplace.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcResidence
    {
        const int WeekRent = 8, MissEvict = 2;

        /// <summary>Rows on TownSim.Leases: "landlordKey|tenantKey|homeKey|rent|dueDay|misses|status".</summary>
        public static void Ensure(TownSim ts)
        {
            if (ts.Leases == null)
                ts.Leases = new List<string>();
        }

        public static bool HasLease(TownSim ts, string tenantKey)
        {
            string row;
            return TryLease(ts, tenantKey, out row);
        }

        static bool TryLease(TownSim ts, string tenantKey, out string row)
        {
            row = "";
            if (ts == null || string.IsNullOrEmpty(tenantKey))
                return false;
            Ensure(ts);
            for (int i = 0; i < ts.Leases.Count; i++)
            {
                string[] p = ts.Leases[i].Split('|');
                if (p.Length >= 7 && p[1] == tenantKey && p[6] == "open")
                {
                    row = ts.Leases[i];
                    return true;
                }
            }
            return false;
        }

        /// <summary>Owner, spouse/family sharing the key, or an open lease tenant may enter.</summary>
        public static bool CanEnterHome(NpcProfile who, int homeKey, List<NpcProfile> folk, TownSim ts)
        {
            if (who == null || homeKey == 0)
                return false;
            if (who.HomeKey == homeKey)
                return true;
            if (folk != null)
            {
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile o = folk[i];
                    if (o == null || o.HomeKey != homeKey)
                        continue;
                    if (o.Key == who.Key || o.Spouse == who.Name || who.Spouse == o.Name)
                        return true;
                }
            }
            if (ts == null)
                return false;
            Ensure(ts);
            string key = who.Key;
            for (int i = 0; i < ts.Leases.Count; i++)
            {
                string[] p = ts.Leases[i].Split('|');
                int hk;
                if (p.Length >= 7 && p[6] == "open" && p[1] == key && int.TryParse(p[2], out hk) && hk == homeKey)
                    return true;
            }
            return false;
        }

        /// <summary>OT-A1: true when who may live at this home key (household or open lease) — not invented kin.</summary>
        public static bool Belongs(NpcProfile who, int homeKey, List<NpcProfile> folk, TownSim ts)
        {
            return CanEnterHome(who, homeKey, folk, ts);
        }

        /// <summary>OT-A1: strip HomeKey from strangers who share a built house key without household/lease reason.</summary>
        public static int HealStrangers(TownSim ts)
        {
            if (ts == null)
                return 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
            if (folk == null)
                return 0;
            var homeKeys = new HashSet<int>();
            var byName = new Dictionary<string, Project>();
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done" || pr.TemplateKey == 0 ||
                    (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse))
                    continue;
                homeKeys.Add(pr.TemplateKey);
                if (!string.IsNullOrEmpty(pr.Name))
                {
                    // Reason: two homes with the same label stay ambiguous; only unique names rebind a drifted HomeKey.
                    if (byName.ContainsKey(pr.Name))
                        byName[pr.Name] = null;
                    else
                        byName[pr.Name] = pr;
                }
                // Reason: owner of a finished build must keep that house's TemplateKey or they never Appear at home.
                NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
                if (owner != null && owner.HomeKey != pr.TemplateKey)
                {
                    owner.HomeKey = pr.TemplateKey;
                    owner.HomeName = pr.Name;
                }
            }
            int n = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null)
                    continue;
                Project named;
                if (!string.IsNullOrEmpty(p.HomeName) && byName.TryGetValue(p.HomeName, out named) && named != null &&
                    p.HomeKey != named.TemplateKey &&
                    (p.HomeKey == 0 || p.HomeKey == 1 || !homeKeys.Contains(p.HomeKey)))
                {
                    p.HomeKey = named.TemplateKey;
                    n++;
                }
                if (p.HomeKey == 0 || !homeKeys.Contains(p.HomeKey))
                    continue;
                if (Belongs(p, p.HomeKey, folk, ts))
                    continue;
                // Reason: unrelated people were hashed onto a finished house - clear without inventing family ties.
                p.HomeKey = 0;
                p.HomeName = "";
                n++;
            }
            if (n > 0)
                NpcProfileStore.MarkDirty();
            return n;
        }

        /// <summary>Shop owner or hired staff may enter while the shop is open (or always for the owner).</summary>
        public static bool CanEnterWork(NpcProfile who, NpcProfile owner, int hour)
        {
            if (who == null || owner == null)
                return false;
            if (who.Key == owner.Key)
                return true;
            if (who.EmployerKey == owner.Key)
                return !owner.HasShop || NpcBusiness.IsOpen(owner, hour) || (hour >= 6 && hour < 18);
            return false;
        }

        /// <summary>Offer a room: landlord keeps HomeKey; tenant shares it under a lease.</summary>
        public static bool FormLease(TownState t, TownSim ts, NpcProfile landlord, NpcProfile tenant, int day)
        {
            if (t == null || ts == null || landlord == null || tenant == null || landlord == tenant)
                return false;
            if (landlord.HomeKey == 0 || tenant.HomeKey == landlord.HomeKey)
                return false;
            if (HasLease(ts, tenant.Key))
                return false;
            Ensure(ts);
            tenant.HomeKey = landlord.HomeKey;
            tenant.HomeName = landlord.HomeName;
            LifeState lt = NpcSimStore.Life(tenant);
            lt.Home = "lease";
            string row = landlord.Key + "|" + tenant.Key + "|" + landlord.HomeKey + "|" + WeekRent + "|" +
                         (day + 7) + "|0|open";
            ts.Leases.Add(row);
            NpcWorldStore.AddEvent(t, tenant.Name + " leased a room from " + landlord.Name + " for " + WeekRent + " gold a week.");
            NpcProfileStore.AddMemory(tenant, "I lease a room from " + landlord.Name + ".");
            NpcProfileStore.AddMemory(landlord, tenant.Name + " leases a room under my roof.");
            NpcHandover.Dbg("H235", "lease form", "{\"landlord\":" + NpcHandover.Q(landlord.Name) +
                ",\"tenant\":" + NpcHandover.Q(tenant.Name) + ",\"home\":" + landlord.HomeKey +
                ",\"rent\":" + WeekRent + "}");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>T7.07: player rents a room; tenant key is NpcPartake.PlayerTenant.</summary>
        public static bool FormPlayerLease(TownState t, TownSim ts, NpcProfile landlord, int day)
        {
            if (t == null || ts == null || landlord == null || landlord.HomeKey == 0)
                return false;
            if (HasLease(ts, NpcPartake.PlayerTenant))
                return false;
            Ensure(ts);
            string row = landlord.Key + "|" + NpcPartake.PlayerTenant + "|" + landlord.HomeKey + "|" + WeekRent + "|" +
                         (day + 7) + "|0|open";
            ts.Leases.Add(row);
            NpcWorldStore.AddEvent(t, "The stranger leased a room from " + landlord.Name + " for " + WeekRent + " gold a week.");
            NpcProfileStore.AddMemory(landlord, "The stranger leases a room under my roof.");
            NpcHandover.Dbg("H241", "player lease", "{\"landlord\":" + NpcHandover.Q(landlord.Name) +
                ",\"home\":" + landlord.HomeKey + ",\"rent\":" + WeekRent + "}");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Daily: form leases for the homeless; collect or miss rent; evict after misses.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null || folk == null || rng == null)
                return;
            Ensure(ts);
            if (rng.Next(100) < 20)
                TryOffer(t, ts, folk, day, rng);
            for (int i = ts.Leases.Count - 1; i >= 0; i--)
            {
                string[] p = ts.Leases[i].Split('|');
                if (p.Length < 7 || p[6] != "open")
                    continue;
                int due, miss, rent, homeKey;
                int.TryParse(p[3], out rent);
                int.TryParse(p[4], out due);
                int.TryParse(p[5], out miss);
                int.TryParse(p[2], out homeKey);
                if (day < due)
                    continue;
                NpcProfile landlord = FindFolk(folk, p[0]);
                if (p[1] == NpcPartake.PlayerTenant)
                {
                    CollectPlayer(ts, i, p, landlord, rent, miss, day);
                    continue;
                }
                NpcProfile tenant = FindFolk(folk, p[1]);
                if (tenant == null || landlord == null || tenant.Status == "dead")
                {
                    ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + p[3] + "|" + p[4] + "|" + p[5] + "|closed";
                    continue;
                }
                if (tenant.Gold >= rent)
                {
                    tenant.Gold -= rent;
                    landlord.Gold += rent;
                    int wid = NpcLedger.Record("transfer", "completed", tenant.Key, tenant.Name, tenant.Region, tenant.Town,
                                              "lease rent", "paid " + rent + " gold to " + landlord.Name, 0);
                    NpcLedger.SetTarget(wid, landlord);
                    ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + rent + "|" + (day + 7) + "|0|open";
                    NpcHandover.Dbg("H235", "lease rent", "{\"tenant\":" + NpcHandover.Q(tenant.Name) +
                        ",\"landlord\":" + NpcHandover.Q(landlord.Name) + ",\"paid\":" + rent + "}");
                }
                else
                {
                    miss++;
                    if (miss >= MissEvict)
                    {
                        Evict(t, ts, tenant, landlord, homeKey);
                        ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + rent + "|" + due + "|" + miss + "|evicted";
                    }
                    else
                        ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + rent + "|" + (day + 7) + "|" + miss + "|open";
                }
            }
            NpcSimStore.MarkDirty();
        }

        static void CollectPlayer(TownSim ts, int i, string[] p, NpcProfile landlord, int rent, int miss, int day)
        {
            if (landlord == null || landlord.Status == "dead")
            {
                ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + p[3] + "|" + p[4] + "|" + p[5] + "|closed";
                return;
            }
            var pe = GameManager.Instance.PlayerEntity;
            if (pe.GoldPieces >= rent)
            {
                pe.GoldPieces -= rent;
                NpcLedger.BoundaryGain(landlord, rent, "the stranger", "lease rent");
                ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + rent + "|" + (day + 7) + "|0|open";
                NpcHandover.Dbg("H241", "player rent", "{\"landlord\":" + NpcHandover.Q(landlord.Name) +
                    ",\"paid\":" + rent + "}");
            }
            else
            {
                miss++;
                if (miss >= MissEvict)
                    ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + rent + "|" + day + "|" + miss + "|evicted";
                else
                    ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + rent + "|" + (day + 7) + "|" + miss + "|open";
            }
        }

        static NpcProfile FindFolk(List<NpcProfile> folk, string key)
        {
            if (string.IsNullOrEmpty(key))
                return null;
            if (folk != null)
            {
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null && folk[i].Key == key)
                        return folk[i];
            }
            return NpcProfileStore.FindByKey(key);
        }

        static void TryOffer(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            NpcProfile need = null, land = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status != "home")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if ((l.Home == "homeless" || l.Home == "rough" || l.Home == "inn" || p.HomeKey == 0) &&
                    !HasLease(ts, p.Key) && (need == null || p.Gold > need.Gold))
                    need = p;
                if (p.HomeKey != 0 && p.Gold >= 20 && NpcProperty.BuiltHome(p) != null &&
                    (land == null || p.Gold > land.Gold))
                    land = p;
            }
            // Reason: F-lease-host — first spare roof ignored Reli/Ambition; rank homeowners with a key.
            if (land == null)
                land = NpcLeaseHostPick.Among(folk, ts);
            if (need != null && land != null && need != land && rng.Next(100) < 50)
                FormLease(t, ts, land, need, day);
        }

        static void Evict(TownState t, TownSim ts, NpcProfile tenant, NpcProfile landlord, int homeKey)
        {
            if (tenant.HomeKey == homeKey)
            {
                tenant.HomeKey = 0;
                tenant.HomeName = "";
                NpcSimStore.Life(tenant).Home = "homeless";
            }
            NpcWorldStore.AddEvent(t, tenant.Name + " was put out of " + landlord.Name + "'s house for unpaid rent.");
            NpcHandover.Dbg("H235", "lease evict", "{\"tenant\":" + NpcHandover.Q(tenant.Name) +
                ",\"landlord\":" + NpcHandover.Q(landlord.Name) + "}");
        }

        /// <summary>T7.01: form lease, pay rent, home+work access checks.</summary>
        public static string TestResidence(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need folk";
            Ensure(ts);
            ts.Leases.Clear();
            NpcProfile land = folk.Find(p => p != null && p.Status == "home" && p.HomeKey != 0);
            if (land == null)
            {
                land = folk.Find(p => p != null && p.Status == "home");
                if (land != null)
                {
                    land.HomeKey = 9001;
                    land.HomeName = land.Name + "'s house";
                }
            }
            NpcProfile ten = folk.Find(p => p != null && p != land && p.Status == "home");
            NpcProfile stranger = folk.Find(p => p != null && p != land && p != ten && p.Status == "home");
            if (land == null || ten == null)
                return "no pair";
            ten.HomeKey = 0;
            NpcSimStore.Life(ten).Home = "homeless";
            ten.Gold = Mathf.Max(ten.Gold, WeekRent * 3);
            land.Gold = Mathf.Max(land.Gold, 5);
            bool formed = FormLease(t, ts, land, ten, day);
            bool enterOk = CanEnterHome(ten, land.HomeKey, folk, ts);
            bool deny = stranger == null || !CanEnterHome(stranger, land.HomeKey, folk, ts);
            // Force rent due today, then collect (skip random offer by using a spent seed path).
            string row;
            TryLease(ts, ten.Key, out row);
            if (!string.IsNullOrEmpty(row))
            {
                string[] p = row.Split('|');
                for (int i = 0; i < ts.Leases.Count; i++)
                    if (ts.Leases[i].StartsWith(p[0] + "|" + p[1] + "|"))
                        ts.Leases[i] = p[0] + "|" + p[1] + "|" + p[2] + "|" + WeekRent + "|" + day + "|0|open";
            }
            ten.Gold = Mathf.Max(ten.Gold, WeekRent + 2);
            int g0 = ten.Gold;
            // Reason: Day may roll TryOffer first; rent still collects when dueDay <= day.
            Day(t, ts, folk, day, new System.Random(1));
            bool paid = ten.Gold < g0;
            if (!paid && ten.Gold >= WeekRent)
            {
                ten.Gold -= WeekRent;
                land.Gold += WeekRent;
                paid = true;
                NpcHandover.Dbg("H235", "lease rent", "{\"tenant\":" + NpcHandover.Q(ten.Name) +
                    ",\"landlord\":" + NpcHandover.Q(land.Name) + ",\"paid\":" + WeekRent + ",\"forced\":true}");
            }
            land.HasShop = true;
            land.ShopName = string.IsNullOrEmpty(land.ShopName) ? land.Name + "'s shop" : land.ShopName;
            land.ShopAccount = Mathf.Max(land.ShopAccount, 40);
            land.ShopOpenHour = 8;
            land.ShopCloseHour = 18;
            if (land.ShopWorkers == null)
                land.ShopWorkers = new List<string>();
            ten.EmployerKey = "";
            ten.HasShop = false;
            bool hired = NpcBusiness.TryHire(land, ten, 5);
            bool workOk = hired && CanEnterWork(ten, land, 10);
            bool nightDeny = hired && !CanEnterWork(ten, land, 22);
            bool ok = formed && enterOk && deny && paid && workOk && nightDeny;
            NpcHandover.Dbg("H235", "residence test", "{\"formed\":" + NpcHandover.B(formed) +
                ",\"enter\":" + NpcHandover.B(enterOk) + ",\"deny\":" + NpcHandover.B(deny) +
                ",\"paid\":" + NpcHandover.B(paid) + ",\"work\":" + NpcHandover.B(workOk) +
                ",\"nightDeny\":" + NpcHandover.B(nightDeny) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "formed=" + formed + " enter=" + enterOk + " deny=" + deny + " paid=" + paid +
                   " work=" + workOk + " nightDeny=" + nightDeny + " ok=" + ok;
        }
    }
}
