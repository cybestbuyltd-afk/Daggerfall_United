// NPC Minds - one more "-npclife" check in the world: a vacant house is let by the town itself.
// Reason: letting a house nobody was left in wrote a councillor into it as its landlord - out of their own home,
// also when no tenant was found - and the household steps moved them back every few days (seen in a plain run of
// days: a councillor's house stood empty and was theirs again two days later). The check makes a vacant house and
// tries it: with nobody in need of a house nobody is moved; a person without a house becomes the town's tenant and
// lives there; the rent goes to the town's purse; unpaid rent puts them out and the house stands vacant again.
// It also pays the rent of a room under a landlord's roof and of the player's own room: a lease row holds two keys
// with bars in them and was never read back - no rent was ever collected until the row was read by its fields.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeVacant
    {
        const string What = "a vacant house is let by the town itself: nobody is moved into it to be its landlord";

        static bool Roofless(NpcProfile p)
        {
            string home = NpcSimStore.Life(p).Home;
            return p.HomeKey == 0 || home == "homeless" || home == "rough" || home == "inn";
        }

        static string Homes(List<NpcProfile> list)
        {
            var sb = new System.Text.StringBuilder();
            foreach (NpcProfile p in list)
                sb.Append(p.Key).Append('=').Append(p.HomeKey).Append('/').Append(p.HomeName).Append(';');
            return sb.ToString();
        }

        public static void Check()
        {
            string region = NpcLifeLive.region, town = NpcLifeLive.town;
            TownSim ts = NpcSimStore.Town(region, town);
            Project pr = null;
            NpcProfile tenant = null, host = null;
            List<string> leases = null;
            int purse = ts != null ? ts.Purse : 0, hostGold = 0, playerGold = GameManager.Instance.PlayerEntity.GoldPieces;
            try
            {
                GameManager gm = GameManager.Instance;
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownState t = NpcWorldStore.Town(region, town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
                int key = 0;
                if (dir != null && ts != null && ts.Projects != null)
                    foreach (int k in NpcHomes.AllHouses(dir))
                        if (NpcHomes.Occupants(folk, k) == 0 && !ts.Projects.Exists(x => x != null && x.TemplateKey == k))
                        {
                            key = k;
                            break;
                        }
                // Reason: the people the old rule took for a landlord - councillors first, then anybody with gold.
                List<NpcProfile> settled = folk.FindAll(p => p.Status == "home" && p.Occupation != "child" && !Roofless(p) &&
                                                             ts != null && ts.Council != null && ts.Council.Contains(p.Key));
                foreach (NpcProfile p in folk)
                    if (settled.Count < 6 && p.Status == "home" && p.Occupation != "child" && !Roofless(p) && p.Gold >= 10 && !settled.Contains(p))
                        settled.Add(p);
                if (key == 0 || settled.Count == 0)
                {
                    NpcLifeLive.Say("the check on letting a vacant house was NOT RUN - " +
                                    (key == 0 ? "no empty house here to stand for it" : "nobody settled at home here"));
                    return;
                }
                int day = NpcWorldStore.Today();
                pr = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = "house", Name = "Check Vacant's house", Status = "abandoned", Progress = 100,
                    OwnerKey = region + "|" + town + "|987670|gone", OwnerName = "Check Vacant", TemplateKey = key
                };
                ts.Projects.Add(pr);
                // 1. nobody needs a house: nobody is moved, the house stays vacant
                string before = Homes(settled);
                NpcVacant.TryLet(t, ts, pr, settled, day);
                bool still = Homes(settled) == before && pr.Status == "abandoned";
                // 2. somebody without a house: the town's tenant, living in the house; nobody else moved
                tenant = NpcProfileStore.GetOrCreate(new NpcTarget
                {
                    Key = region + "|" + town + "|987669|n2", Name = "Check Tenant", Race = "Breton", Gender = "Male",
                    Role = "Townsperson", Town = town, Region = region, Place = town
                });
                tenant.Occupation = "carter";
                tenant.Status = "home";
                tenant.Age = 30;
                tenant.AgeDay = day;
                tenant.HomeKey = 0;
                tenant.HomeName = "";
                tenant.Gold = 30;
                NpcSimStore.Life(tenant).Home = "homeless";
                var asked = new List<NpcProfile>(settled);
                asked.Add(tenant);
                NpcVacant.TryLet(t, ts, pr, asked, day);
                string row = ts.Leases == null ? null : ts.Leases.Find(r => r != null && r.Contains("|" + tenant.Key + "|"));
                bool let = pr.Status == "done" && string.IsNullOrEmpty(pr.OwnerKey) && tenant.HomeKey == key && tenant.HomeName == pr.Name &&
                           row != null && row.StartsWith(NpcResidence.TownLandlord + "|") && row.EndsWith("|open") &&
                           NpcSiteDoors.BuiltOn(tenant, key, true) == pr;
                bool others = Homes(settled) == before;
                bool news = t.Events != null && t.Events.Exists(e => e != null && e.IndexOf("Vacant " + pr.Name + " was let to " + tenant.Name) >= 0);
                bool knows = tenant.Memories != null && tenant.Memories.Exists(m => m != null && m.IndexOf("I lease " + pr.Name + " from the town") >= 0);
                // 3. rent day: from the tenant's gold into the town's purse. Reason: only this lease is looked at -
                // the real leases of the town are not run a week ahead by a check.
                leases = ts.Leases;
                ts.Leases = new List<string>();
                if (row != null)
                    ts.Leases.Add(row);
                var only = new List<NpcProfile> { tenant };
                int gold0 = tenant.Gold, purse0 = ts.Purse;
                NpcResidence.Day(t, ts, only, day + 7, new System.Random(1));
                int paidBy = gold0 - tenant.Gold, paidTo = ts.Purse - purse0;
                bool paid = paidBy > 0 && paidBy == paidTo && tenant.HomeKey == key;
                // 4. no gold for two rent days: put out, the house stands vacant again
                tenant.Gold = 0;
                NpcResidence.Day(t, ts, only, day + 14, new System.Random(1));
                bool warned = tenant.HomeKey == key && pr.Status == "done";
                NpcResidence.Day(t, ts, only, day + 21, new System.Random(1));
                bool put = tenant.HomeKey == 0 && NpcSimStore.Life(tenant).Home == "homeless" && pr.Status == "abandoned" &&
                           !NpcResidence.HasLease(ts, tenant.Key);
                bool told = t.Events != null && t.Events.Exists(e => e != null && e.IndexOf(tenant.Name + " was put out of Check Vacant's house for unpaid rent") >= 0);
                // 5. a room under somebody's roof: the rent goes from the tenant to the landlord (two keys with bars)
                host = settled[0];
                hostGold = host.Gold;
                tenant.Gold = 20;
                ts.Leases.Clear();
                bool room = NpcResidence.FormLease(t, ts, host, tenant, day + 21) && tenant.HomeKey == host.HomeKey &&
                            NpcResidence.HasLease(ts, tenant.Key) && NpcResidence.CanEnterHome(tenant, host.HomeKey, null, ts);
                var both = new List<NpcProfile> { tenant, host };
                NpcResidence.Day(t, ts, both, day + 28, new System.Random(1));
                int roomBy = 20 - tenant.Gold, roomTo = host.Gold - hostGold;
                bool roomPaid = room && roomBy > 0 && roomBy == roomTo && NpcResidence.HasLease(ts, tenant.Key);
                // 6. the player's own room: the rent leaves their purse on the rent day and is written down for them
                var pe = GameManager.Instance.PlayerEntity;
                ts.Leases.Clear();
                host.Gold = hostGold;
                pe.GoldPieces = 50;
                bool mine = NpcResidence.FormPlayerLease(t, ts, host, day + 28) && NpcResidence.HasLease(ts, NpcPartake.PlayerTenant);
                NpcResidence.Day(t, ts, both, day + 35, new System.Random(1));
                int mineBy = 50 - pe.GoldPieces, mineTo = host.Gold - hostGold;
                bool noted = NpcStoryLog.OfKind("note").Exists(e => e != null && e.Text != null && e.Text.IndexOf("You paid " + host.Name + " ") >= 0);
                bool minePaid = mine && mineBy > 0 && mineBy == mineTo && noted && NpcResidence.HasLease(ts, NpcPartake.PlayerTenant);
                pe.GoldPieces = 0;
                NpcResidence.Day(t, ts, both, day + 42, new System.Random(1));
                bool mineWarned = NpcResidence.HasLease(ts, NpcPartake.PlayerTenant);
                NpcResidence.Day(t, ts, both, day + 49, new System.Random(1));
                bool mineLost = mineWarned && !NpcResidence.HasLease(ts, NpcPartake.PlayerTenant) && host.Gold == hostGold + mineTo &&
                                NpcStoryLog.OfKind("note").Exists(e => e != null && e.Text != null && e.Text.IndexOf("the room is no longer yours") >= 0);
                NpcLifeLive.Check(What, still && let && others && news && knows && paid && warned && put && told && roomPaid && minePaid && mineLost,
                    "a vacant house ('" + pr.Name + "', plan " + key + ") and " + settled.Count + " settled people at home (" + settled[0].Name +
                    (ts.Council != null && ts.Council.Contains(settled[0].Key) ? ", of the council" : "") + "): with nobody in need of a house nobody was moved and it stayed vacant=" + still +
                    "; " + tenant.Name + ", who has no house: let to him by the town=" + let + " (lease '" + (row != null ? row.Substring(0, row.IndexOf('|')) : "none") +
                    "', his home by name '" + (let ? pr.Name : tenant.HomeName) + "', the house's owner on record '" + pr.OwnerName + "'), the settled people where they were=" + others +
                    ", the town's events tell it=" + news + ", he remembers it=" + knows + "; rent day: " + paidBy + " gold from him, " + paidTo +
                    " gold more in the town's purse (right=" + paid + "); one rent day without gold: still there=" + warned +
                    "; a second: put out and the house vacant again=" + put + ", the town's events tell it=" + told +
                    "; a room under " + host.Name + "'s roof: leased=" + room + ", rent day: " + roomBy + " gold from him, " + roomTo +
                    " gold more with the landlord (right=" + roomPaid + "); the player's room there: leased=" + mine + ", rent day: " + mineBy +
                    " gold from the player, " + mineTo + " gold more with the landlord, written down for the player=" + noted + " (right=" + minePaid +
                    "); two rent days with an empty purse: the room is lost and nothing was paid=" + mineLost);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            // Reason: the made house, lease and person do not stay in the town of this window.
            GameManager.Instance.PlayerEntity.GoldPieces = playerGold;
            if (host != null)
            {
                host.Gold = hostGold;
                if (host.Memories != null)
                    host.Memories.RemoveAll(m => m != null && (m.IndexOf("Check Tenant leases a room") >= 0 || m.IndexOf("The stranger leases a room") >= 0));
            }
            if (leases != null && ts != null)
                ts.Leases = leases;
            if (ts != null && ts.Leases != null && tenant != null)
                ts.Leases.RemoveAll(r => r != null && r.Contains("|" + tenant.Key + "|"));
            if (ts != null)
                ts.Purse = purse;
            if (pr != null && ts != null && ts.Projects != null)
                ts.Projects.Remove(pr);
            if (tenant != null)
            {
                tenant.HomeKey = 0;
                tenant.HomeName = "";
                tenant.Status = "exiled";
            }
        }
    }
}
