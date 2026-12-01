// NPC Minds - OT-A5: family and social tree for the inspection / city overview (truthful kin + household + friends).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFamilyTree
    {
        /// <summary>Inspection page: households, ancestry roles, then friendships (kept separate).</summary>
        public static void AppendInspection(List<string> pages, List<NpcProfile> folk)
        {
            if (pages == null || folk == null)
                return;
            List<NpcProfile> alive = folk.FindAll(p => p != null && p.Status != "dead");
            pages.Add("== Households (shared roof) ==");
            int homes = 0;
            var seenHome = new HashSet<string>();
            foreach (NpcProfile p in alive)
            {
                if (p.HomeKey == 0)
                    continue;
                // Reason: two families can carry one copied plan's key. Each finished house is its own roof.
                string id = NpcHouseholds.HomeId(p, NpcSimStore.Town(p.Region, p.Town));
                if (id.Length == 0 || seenHome.Contains(id))
                    continue;
                seenHome.Add(id);
                List<NpcProfile> roof = alive.FindAll(o => o == p || NpcHouseholds.SameRoof(o, p));
                if (roof.Count == 0)
                    continue;
                homes++;
                if (homes > 12)
                    break;
                pages.Add("- " + HomeLabel(p) + ": " + Names(roof) + ".");
            }
            if (homes == 0)
                pages.Add("- No shared-roof households recorded yet.");

            pages.Add("== Family (ancestry and marriage) ==");
            int kinShown = 0;
            foreach (NpcProfile p in alive)
            {
                string line = KinLine(p);
                if (string.IsNullOrEmpty(line))
                    continue;
                pages.Add("- " + line);
                if (++kinShown >= 16)
                    break;
            }
            if (kinShown == 0)
                pages.Add("- No spouse or parent/child links recorded yet.");

            pages.Add("== Friendships (not ancestry) ==");
            int friends = 0;
            var seenPair = new HashSet<string>();
            foreach (NpcProfile p in alive)
            {
                if (p.Relations == null)
                    continue;
                // Reason: F-tree-friends — RelationTo first friend missed later friend rows.
                for (int i = 0; i < p.Relations.Count; i++)
                {
                    string r = p.Relations[i];
                    if (string.IsNullOrEmpty(r) || !r.StartsWith("friend: ", System.StringComparison.OrdinalIgnoreCase))
                        continue;
                    int colon = r.IndexOf(':');
                    if (colon < 0) continue;
                    string f = r.Substring(colon + 1).Trim();
                    if (string.IsNullOrEmpty(f)) continue;
                    string key = PairKey(p.Name, f);
                    if (seenPair.Contains(key))
                        continue;
                    seenPair.Add(key);
                    pages.Add("- " + p.Name + " and " + f + " are friends.");
                    if (++friends >= 12)
                        break;
                }
                if (friends >= 12)
                    break;
            }
            if (friends == 0)
                pages.Add("- No friend bonds recorded yet.");
        }

        static string HomeLabel(NpcProfile p)
        {
            if (p == null)
                return "a house";
            if (!string.IsNullOrEmpty(p.HomeName))
                return p.HomeName;
            return "home #" + p.HomeKey;
        }

        static string KinLine(NpcProfile p)
        {
            if (p == null)
                return "";
            var bits = new List<string>();
            if (!string.IsNullOrEmpty(p.Spouse))
                bits.Add("spouse " + p.Spouse);
            AddRole(bits, p, "parent", "parent");
            AddRole(bits, p, "child", "child");
            AddRole(bits, p, "sibling", "sibling");
            if (bits.Count == 0)
                return "";
            return p.Name + ": " + string.Join("; ", bits.ToArray());
        }

        static void AddRole(List<string> bits, NpcProfile p, string kind, string label)
        {
            if (p.Relations == null)
                return;
            var names = new List<string>();
            string prefix = kind + ": ";
            foreach (string r in p.Relations)
            {
                if (r == null || r.Length <= prefix.Length)
                    continue;
                if (!r.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                string n = r.Substring(prefix.Length).Trim();
                if (n.Length > 0 && !names.Contains(n))
                    names.Add(n);
            }
            if (names.Count > 0)
                bits.Add(label + (names.Count == 1 ? " " : "s ") + string.Join(", ", names.ToArray()));
        }

        static string Names(List<NpcProfile> list)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                    sb.Append(i == list.Count - 1 ? " and " : ", ");
                sb.Append(list[i].Name);
            }
            return sb.ToString();
        }

        static string PairKey(string a, string b)
        {
            if (string.CompareOrdinal(a, b) <= 0)
                return a + "|" + b;
            return b + "|" + a;
        }

        /// <summary>Chord / file check: at least one household or kin line exists.</summary>
        public static string Test(TownSim ts)
        {
            string result = "tree ok=False";
            if (ts != null)
            {
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
                List<string> pages = new List<string>();
                AppendInspection(pages, folk);
                bool hasHome = false, hasKin = false;
                foreach (string l in pages)
                {
                    if (l == null || !l.StartsWith("- "))
                        continue;
                    if (l.IndexOf("'s house") >= 0 || l.IndexOf("home #") >= 0)
                        hasHome = true;
                    if (l.IndexOf("spouse ") >= 0 || l.IndexOf("parent ") >= 0 || l.IndexOf("child ") >= 0)
                        hasKin = true;
                }
                bool ok = hasHome || hasKin;
                result = "tree homes=" + hasHome + " kin=" + hasKin + " ok=" + ok;
            }
            try
            {
                string dir = Application.persistentDataPath + "/NpcMinds";
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(dir + "/family_tree_test.txt", result);
            }
            catch { }
            return result;
        }
    }
}
