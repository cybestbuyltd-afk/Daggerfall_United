// NPC Minds - the journal's Townsfolk chapter: everyone living in the town the player is standing in, children
// included, each real family kept together. Open a person and the page names their kin and their work, and only
// that. Sharing a house never makes a family (D29). A dungeon or the road has no such list.
using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcJournalTownsfolk
    {
        public static void Add(List<JEntry> all)
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm != null ? gm.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return;
            DFRegion.LocationTypes kind = gps.CurrentLocation.MapTableData.LocationType;
            // Reason: only a town has citizens. A dungeon, a temple and a house in the wild are locations too.
            if (kind != DFRegion.LocationTypes.TownCity && kind != DFRegion.LocationTypes.TownHamlet && kind != DFRegion.LocationTypes.TownVillage)
                return;
            string region = gps.CurrentRegionName ?? "";
            string town = gps.CurrentLocation.Name ?? "";
            // Reason: the list is everyone the game stands in this town, including people not spoken to yet.
            BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
            NpcTownChildren.Register(region, town, dir);
            NpcTownCensus.Register(region, town, dir);
            NpcFoundingKin.Link(region, town);
            var living = new List<NpcProfile>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
                if (p != null && !string.IsNullOrEmpty(p.Name) && p.Status != "dead" && p.Status != "exiled")
                    living.Add(p);
            if (living.Count == 0)
                return;

            var up = new Dictionary<string, string>();
            foreach (NpcProfile p in living)
                Root(up, p.Key);
            foreach (NpcProfile p in living)
            {
                if (!string.IsNullOrEmpty(p.Spouse))
                {
                    NpcProfile spouse = living.Find(o => string.Equals(o.Name, p.Spouse, StringComparison.OrdinalIgnoreCase));
                    if (spouse != null)
                        Join(up, p.Key, spouse.Key);
                }
                // Reason: a "family:" note is wider than a household. The list groups spouse, parent, child and sibling only.
                foreach (NpcProfile other in living)
                    if (other != p && CloseKin(p, other))
                        Join(up, p.Key, other.Key);
            }

            var buckets = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in living)
            {
                string root = Root(up, p.Key);
                List<NpcProfile> list;
                if (!buckets.TryGetValue(root, out list))
                {
                    list = new List<NpcProfile>();
                    buckets[root] = list;
                }
                list.Add(p);
            }

            var families = new List<List<NpcProfile>>();
            var alone = new List<NpcProfile>();
            foreach (List<NpcProfile> list in buckets.Values)
            {
                if (list.Count < 2)
                    alone.Add(list[0]);
                else
                {
                    list.Sort(ByAge);
                    families.Add(list);
                }
            }
            var labels = new List<string>();
            foreach (List<NpcProfile> list in families)
                labels.Add(LabelOf(list));
            for (int i = 0; i < labels.Count; i++)
            {
                int same = 0;
                for (int j = 0; j < labels.Count; j++)
                    if (labels[j] == labels[i])
                        same++;
                if (same > 1)
                    labels[i] = labels[i] + " (" + First(families[i][0].Name) + ")";
            }
            var order = new List<int>();
            for (int i = 0; i < families.Count; i++)
                order.Add(i);
            order.Sort((a, b) => string.CompareOrdinal(labels[a], labels[b]));
            foreach (int i in order)
                Emit(all, families[i], labels[i], town);
            alone.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            if (alone.Count > 0)
                Emit(all, alone, "No family on record", town);
        }

        static void Emit(List<JEntry> all, List<NpcProfile> people, string group, string town)
        {
            foreach (NpcProfile p in people)
            {
                bool child = NpcLifeStage.IsChild(p);
                var e = new JEntry
                {
                    Id = "citizen:" + p.Key,
                    Cat = JCat.Townsfolk,
                    PersonKey = p.Key,
                    Title = p.Name,
                    Open = true,
                    Town = town,
                    Group = group,
                    Summary = WorkOf(p),
                    Location = p.HomeName ?? "",
                    Description = p.Name + " lives in " + town + ".",
                    Source = "The town's own record",
                    Confirm = "Living in " + town,
                    Status = child ? JStatus.Info : JStatus.Active,
                    StatusText = child ? (NpcLifeStage.IsBaby(p) ? "Baby" : "Child") : NpcJournalText.Cap(string.IsNullOrEmpty(p.Occupation) ? "Grown" : p.Occupation),
                };
                if (p.Age >= 0)
                    e.Fact("Age", p.Age + " years");
                e.Fact("Lives", string.IsNullOrEmpty(p.HomeName) ? "" : p.HomeName);
                NpcProfile who = p;
                e.More = x => Fill(x, who);
                NpcJournalData.Link("citizen", p.Key, e.Id);
                all.Add(e);
            }
        }

        static void Fill(JEntry e, NpcProfile p)
        {
            Family(e, p);
            Work(e, p);
        }

        static void Work(JEntry e, NpcProfile p)
        {
            JSection s = e.Section("Work", "What the records say they do.");
            if (NpcLifeStage.IsBaby(p))
                s.Add("", "A baby. No trade yet.");
            else if (NpcLifeStage.IsChild(p))
                s.Add("", "A child. No trade yet.");
            else
            {
                string job = !string.IsNullOrEmpty(p.Occupation) ? NpcJournalText.Cap(p.Occupation) : NpcJournalText.Cap(p.Role);
                if (string.IsNullOrEmpty(job))
                    s.Add("", "No trade on record.");
                else
                    s.Add("Trade", job);
                if (p.HasShop && !string.IsNullOrEmpty(p.ShopName))
                    s.Add("Shop", p.ShopName);
                if (NpcBusiness.Employed(p))
                {
                    NpcProfile boss = NpcProfileStore.FindByKey(p.EmployerKey);
                    string forWhom = boss != null ? boss.Name : "";
                    if (boss != null && boss.HasShop && !string.IsNullOrEmpty(boss.ShopName))
                        forWhom += " at " + boss.ShopName;
                    s.Add("Works for", forWhom);
                }
                if (p.WageDay > 0)
                    s.Add("Wage", p.WageDay + " gold a day");
                if (!string.IsNullOrEmpty(p.WorkName))
                    s.Add("Found at", p.WorkName);
            }
            LifeState life = NpcSimStore.Life(p);
            if (life != null && !string.IsNullOrEmpty(life.Doing))
                s.Add("Doing now", life.Doing);
        }

        /// <summary>Kin named on this person's own record. A name with no person in town is not turned into one.</summary>
        static void Family(JEntry e, NpcProfile p)
        {
            JSection s = e.Section("Family", "Only people the records name as kin. Sharing a house does not make a family.");
            var seen = new List<string>();
            if (!string.IsNullOrEmpty(p.Spouse))
                KinLine(s, seen, p, "Married to", p.Spouse);
            if (p.Relations != null)
                foreach (string r in p.Relations)
                {
                    string name;
                    if (Take(r, "parent: ", out name))
                        KinLine(s, seen, p, "Parent", name);
                    else if (Take(r, "child: ", out name))
                        KinLine(s, seen, p, "Child", name);
                    else if (Take(r, "sibling: ", out name))
                        KinLine(s, seen, p, "Sibling", name);
                    else if (Take(r, "family: ", out name))
                        KinLine(s, seen, p, "Kin", name);
                }
            if (s.Lines.Count == 0)
                s.Add("", "No spouse, parent, child or sibling is on record.");
        }

        static void KinLine(JSection s, List<string> seen, NpcProfile p, string role, string name)
        {
            if (string.IsNullOrEmpty(name))
                return;
            string key = name.ToLowerInvariant();
            if (seen.Contains(key))
                return;
            seen.Add(key);
            NpcProfile o = NpcProfileStore.FindByName(p.Region, p.Town, name);
            string text = name;
            string link = "";
            if (o == null)
                text += " - named on the record, not living in this town";
            else if (o.Status == "dead")
                text += " - died";
            else if (o.Status == "exiled")
                text += " - exiled";
            else
            {
                text += " - " + WorkOf(o);
                link = "citizen:" + o.Key;
            }
            s.Add(role, text, link);
        }

        /// <summary>Spouse, parent, child or sibling, in either direction. A bare "family:" note does not join the household.</summary>
        static bool CloseKin(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null)
                return false;
            if (string.Equals(a.Spouse, b.Name, StringComparison.OrdinalIgnoreCase) || string.Equals(b.Spouse, a.Name, StringComparison.OrdinalIgnoreCase))
                return true;
            return Role(a, b.Name, "parent") || Role(a, b.Name, "child") || Role(a, b.Name, "sibling") ||
                   Role(b, a.Name, "parent") || Role(b, a.Name, "child") || Role(b, a.Name, "sibling");
        }

        static bool Role(NpcProfile p, string otherName, string kind)
        {
            if (p == null || string.IsNullOrEmpty(otherName) || p.Relations == null)
                return false;
            string want = kind + ": " + otherName;
            foreach (string r in p.Relations)
                if (r != null && string.Equals(r, want, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        static bool Take(string row, string prefix, out string name)
        {
            name = "";
            if (row == null || !row.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;
            name = row.Substring(prefix.Length).Trim();
            return name.Length > 0;
        }

        /// <summary>One line for the list and for a kin row: a child is a child, a trade is the trade on record.</summary>
        static string WorkOf(NpcProfile p)
        {
            if (p == null)
                return "";
            if (NpcLifeStage.IsBaby(p))
                return "a baby";
            if (NpcLifeStage.IsChild(p))
                return "a child" + (p.Age >= 0 ? " of " + p.Age : "");
            string job = !string.IsNullOrEmpty(p.Occupation) ? p.Occupation : p.Role;
            if (string.IsNullOrEmpty(job))
                return "no trade on record";
            if (p.HasShop && !string.IsNullOrEmpty(p.ShopName))
                return job + " at " + p.ShopName;
            if (NpcBusiness.Employed(p))
            {
                NpcProfile boss = NpcProfileStore.FindByKey(p.EmployerKey);
                if (boss != null)
                    return job + ", works for " + boss.Name;
            }
            return job;
        }

        static string LabelOf(List<NpcProfile> people)
        {
            NpcProfile head = people[0];
            foreach (NpcProfile p in people)
                if (!NpcLifeStage.IsChild(p))
                {
                    head = p;
                    break;
                }
            string last = Last(head.Name);
            return "The " + (last.Length > 0 ? last : head.Name) + " family";
        }

        static int ByAge(NpcProfile a, NpcProfile b)
        {
            int ca = NpcLifeStage.IsChild(a) ? 1 : 0;
            int cb = NpcLifeStage.IsChild(b) ? 1 : 0;
            if (ca != cb)
                return ca - cb;
            return ca == 0 ? b.Age.CompareTo(a.Age) : a.Age.CompareTo(b.Age);
        }

        static string First(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "";
            int sp = name.IndexOf(' ');
            return sp > 0 ? name.Substring(0, sp) : name;
        }

        static string Last(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "";
            int sp = name.LastIndexOf(' ');
            return sp > 0 ? name.Substring(sp + 1) : name;
        }

        static string Root(Dictionary<string, string> up, string key)
        {
            string parent;
            if (!up.TryGetValue(key, out parent) || parent == key)
            {
                up[key] = key;
                return key;
            }
            string root = Root(up, parent);
            up[key] = root;
            return root;
        }

        static void Join(Dictionary<string, string> up, string a, string b)
        {
            string ra = Root(up, a), rb = Root(up, b);
            if (ra != rb)
                up[rb] = ra;
        }
    }
}
