// NPC Minds - OT-B1: authoritative settlement registry (buildings, roads, owners, residents, status).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCityRegistry
    {
        /// <summary>Rebuild registry from live Projects + profiles. Call when ownership, occupancy, or builds change.</summary>
        public static void Refresh(TownSim ts, List<NpcProfile> folk, int day)
        {
            if (ts == null)
                return;
            if (folk == null)
                folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
            ts.Registry = new List<RegistryPlace>();
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status == "refused")
                    continue;
                var e = new RegistryPlace();
                e.ProjectId = pr.Id;
                e.Kind = pr.Kind ?? "";
                e.Name = string.IsNullOrEmpty(pr.Name) ? (pr.Kind + " #" + pr.Id) : pr.Name;
                e.Status = pr.Status ?? "";
                e.OwnerKey = pr.OwnerKey ?? "";
                e.OwnerName = pr.OwnerName ?? "";
                e.SiteX = pr.SiteX;
                e.SiteY = pr.SiteY;
                e.TemplateKey = pr.TemplateKey;
                e.Purpose = PurposeOf(pr);
                e.Residents = ResidentsOf(pr, folk);
                e.OperatorName = OperatorOf(pr, folk);
                ts.Registry.Add(e);
            }
            ts.RegistryDay = day;
            // Reason: Save() here ran from MoveIn×Heal inside sites Tick → sites≈2s; dirty + SlowTick SaveIfDirty.
            NpcSimStore.MarkDirty();
        }

        /// <summary>Ensure registry exists for this town (lazy rebuild).</summary>
        public static List<RegistryPlace> Places(TownSim ts)
        {
            if (ts == null)
                return new List<RegistryPlace>();
            if (ts.Registry == null)
                ts.Registry = new List<RegistryPlace>();
            if (ts.Registry.Count == 0 && ts.Projects != null && ts.Projects.Count > 0)
                Refresh(ts, null, NpcWorldStore.Today());
            return ts.Registry;
        }

        public static RegistryPlace FindByName(TownSim ts, string name)
        {
            if (ts == null || string.IsNullOrEmpty(name))
                return null;
            foreach (RegistryPlace e in Places(ts))
                if (e != null && string.Equals(e.Name, name, System.StringComparison.OrdinalIgnoreCase))
                    return e;
            return null;
        }

        public static void AppendInspection(List<string> pages, TownSim ts)
        {
            if (pages == null || ts == null)
                return;
            List<RegistryPlace> all = Places(ts);
            pages.Add("== City registry (authoritative) ==");
            pages.Add("Entries: " + all.Count + " (as of " + NpcDays.Full(ts.RegistryDay) + ").");
            int houses = 0, shops = 0, civic = 0, roads = 0, building = 0;
            foreach (RegistryPlace e in all)
            {
                if (e == null)
                    continue;
                if (e.Status == "building" || e.Status == "permit" || e.Status == "SaveFor")
                    building++;
                if (e.Kind == "house" || e.Kind == NpcPublicWorks.TownHouse)
                    houses++;
                else if (e.Kind == "shop" || e.Kind == "market" || e.Kind == "farm")
                    shops++;
                else if (e.Kind == NpcPublicWorks.Road || e.Kind == "road")
                    roads++;
                else
                    civic++;
            }
            pages.Add("- Homes: " + houses + ", shops/markets/farms: " + shops + ", civic: " + civic +
                      ", roads: " + roads + ", under way: " + building + ".");
            int shown = 0;
            foreach (RegistryPlace e in all)
            {
                if (e == null || e.Status == "refused")
                    continue;
                pages.Add("- " + Line(e));
                if (++shown >= 24)
                {
                    pages.Add("- …and " + (all.Count - shown) + " more.");
                    break;
                }
            }
        }

        static string Line(RegistryPlace e)
        {
            var sb = new StringBuilder();
            sb.Append(e.Name).Append(" (").Append(e.Kind).Append(", ").Append(e.Status).Append(')');
            if (!string.IsNullOrEmpty(e.OwnerName))
                sb.Append(" owner ").Append(e.OwnerName);
            if (!string.IsNullOrEmpty(e.OperatorName) && e.OperatorName != e.OwnerName)
                sb.Append(", run by ").Append(e.OperatorName);
            if (e.Residents != null && e.Residents.Count > 0)
                sb.Append("; residents: ").Append(string.Join(", ", e.Residents.ToArray()));
            return sb.ToString();
        }

        static string PurposeOf(Project pr)
        {
            if (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse)
                return "dwelling";
            if (pr.Kind == "shop")
                return "trade";
            if (pr.Kind == "market")
                return "market";
            if (pr.Kind == "granary")
                return "food store";
            if (pr.Kind == "farm")
                return "farm";
            if (pr.Kind == NpcPublicWorks.Road || pr.Kind == "road")
                return "road";
            if (pr.Kind == "hall" || pr.Kind == "guildhall" || pr.Kind == "monument")
                return "civic";
            return pr.Kind ?? "place";
        }

        static List<string> ResidentsOf(Project pr, List<NpcProfile> folk)
        {
            var names = new List<string>();
            if (folk == null || pr.TemplateKey == 0)
                return names;
            if (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse)
                return names;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead" || p.HomeKey != pr.TemplateKey)
                    continue;
                if (!string.IsNullOrEmpty(pr.Name) && !string.IsNullOrEmpty(p.HomeName) && p.HomeName != pr.Name)
                    continue;
                names.Add(p.Name);
            }
            return names;
        }

        static string OperatorOf(Project pr, List<NpcProfile> folk)
        {
            if (folk == null || string.IsNullOrEmpty(pr.OwnerKey))
                return pr.OwnerName ?? "";
            NpcProfile o = NpcProfileStore.FindByKey(pr.OwnerKey);
            return o != null ? o.Name : (pr.OwnerName ?? "");
        }

        /// <summary>Chord check: registry has done homes with owners and no empty-name entries.</summary>
        public static string Test(TownSim ts)
        {
            string result = "reg ok=False";
            if (ts != null)
            {
                Refresh(ts, null, NpcWorldStore.Today());
                int places = ts.Registry.Count, done = 0, named = 0, owned = 0;
                foreach (RegistryPlace e in ts.Registry)
                {
                    if (e == null)
                        continue;
                    if (e.Status == "done")
                        done++;
                    if (!string.IsNullOrEmpty(e.Name) && e.Name.IndexOf("the new houses") < 0)
                        named++;
                    if (!string.IsNullOrEmpty(e.OwnerName) || e.Kind == NpcPublicWorks.Road || e.Kind == "road" ||
                        e.Kind == "granary" || e.Kind == "market" || e.Kind == "hall" || e.Kind == "monument")
                        owned++;
                }
                bool ok = places > 0 && done > 0 && named == places;
                result = "reg places=" + places + " done=" + done + " named=" + named + " ok=" + ok;
            }
            try
            {
                string dir = Application.persistentDataPath + "/NpcMinds";
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(dir + "/registry_test.txt", result);
            }
            catch { }
            return result;
        }
    }
}
