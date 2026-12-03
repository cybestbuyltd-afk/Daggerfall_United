// NPC Minds - counted goods inventories (T4.04). Goods stay as a list of kinds (each entry = one unit);
// helpers add/take by count instead of scattering random one-offs.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcInventory
    {
        public const int MaxUnits = 8;

        static readonly Dictionary<string, string> GoodsByJob = new Dictionary<string, string>
        {
            { "farmer", "plant" }, { "herbalist", "plant" }, { "hunter", "creature" }, { "fisher", "creature" },
            { "alchemist", "potion" }, { "cook", "potion" }, { "innkeeper", "potion" }, { "smith", "weapon|armor" },
            { "tailor", "clothing" }, { "weaver", "clothing" }, { "jeweller", "gem|jewellery" }, { "miner", "gem" },
            { "scholar", "book" }, { "priest", "religious" }, { "merchant", "plant|potion|clothing|weapon|book" },
            { "adventurer", "loot" }, { "thief", "jewellery|gem" },
        };

        static readonly Dictionary<string, int> restocked = new Dictionary<string, int>();

        public static int Count(NpcProfile p, string kind)
        {
            if (p == null || p.Goods == null || string.IsNullOrEmpty(kind))
                return 0;
            int n = 0;
            for (int i = 0; i < p.Goods.Count; i++)
                if (KindOf(p.Goods[i]) == kind)
                    n++;
            return n;
        }

        public static int Add(NpcProfile p, string kind, int n)
        {
            if (p == null || n <= 0 || string.IsNullOrEmpty(kind))
                return 0;
            int added = 0;
            string pin = NpcGoods.Pin(kind);
            while (added < n && p.Goods.Count < MaxUnits)
            {
                p.Goods.Add(pin);
                added++;
            }
            return added;
        }

        public static int Take(NpcProfile p, string kind, int n)
        {
            if (p == null || n <= 0 || string.IsNullOrEmpty(kind))
                return 0;
            int got = 0;
            for (int i = p.Goods.Count - 1; i >= 0 && got < n; i--)
                if (KindOf(p.Goods[i]) == kind)
                {
                    p.Goods.RemoveAt(i);
                    got++;
                }
            return got;
        }

        /// <summary>Empty stock is refilled once a day with counted units of their trade goods.</summary>
        public static void Restock(NpcProfile p)
        {
            string kinds;
            int today = NpcWorldStore.Today(), last;
            NpcGoods.PinAll(p);
            if (p == null || p.Goods.Count > 0 || p.Status == "dead" || !GoodsByJob.TryGetValue(p.Occupation ?? "", out kinds) ||
                (restocked.TryGetValue(p.Key, out last) && last == today))
                return;
            restocked[p.Key] = today;
            string[] options = kinds.Split('|');
            var rng = new System.Random((p.Key + today).GetHashCode());
            // Reason: three counted units of their trade - not three random rolls that looked like inventing stock.
            for (int i = 0; i < 3; i++)
                Add(p, options[rng.Next(options.Length)], 1);
            NpcHandover.Dbg("H199", "inventory restock", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"job\":" + NpcHandover.Q(p.Occupation ?? "") +
                ",\"units\":" + p.Goods.Count + ",\"summary\":" + NpcHandover.Q(Summary(p)) + "}");
        }

        /// <summary>Daily craft chance: add one counted unit of their trade good if under cap.</summary>
        public static bool CraftDay(NpcProfile p, System.Random rng)
        {
            string kinds;
            if (p == null || !GoodsByJob.TryGetValue(p.Occupation ?? "", out kinds) || p.Goods.Count >= MaxUnits || rng.NextDouble() >= 0.3)
                return false;
            string[] options = kinds.Split('|');
            string kind = options[rng.Next(options.Length)];
            int n = Add(p, kind, 1);
            if (n > 0)
                NpcHandover.Dbg("H199", "inventory craft", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(kind) +
                    ",\"have\":" + Count(p, kind) + ",\"units\":" + p.Goods.Count + "}");
            return n > 0;
        }

        public static string Summary(NpcProfile p)
        {
            if (p == null || p.Goods == null || p.Goods.Count == 0)
                return "none";
            var tallies = new Dictionary<string, int>();
            for (int i = 0; i < p.Goods.Count; i++)
            {
                string k = KindOf(p.Goods[i]);
                int c;
                tallies.TryGetValue(k, out c);
                tallies[k] = c + 1;
            }
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in tallies)
                parts.Add(kv.Key + " x" + kv.Value);
            return string.Join(", ", parts.ToArray());
        }

        public static bool KnowsJob(string job)
        {
            return !string.IsNullOrEmpty(job) && GoodsByJob.ContainsKey(job);
        }

        public static string JobKinds(string job)
        {
            string k;
            return GoodsByJob.TryGetValue(job ?? "", out k) ? k : "";
        }

        /// <summary>"You make and sell X. " for a trade that has goods of its own, "" for one that has none (a guild member, a guard).</summary>
        public static string MakesLine(NpcProfile p)
        {
            return string.IsNullOrEmpty(JobKinds(p.Occupation)) ? "" : "You make and sell " + SocietySim.GoodsWord(p) + ". ";
        }

        /// <summary>First goods kind on hand, or empty.</summary>
        public static string FirstKind(NpcProfile p)
        {
            if (p == null || p.Goods == null || p.Goods.Count == 0)
                return "";
            return KindOf(p.Goods[p.Goods.Count - 1]);
        }

        /// <summary>Primary kind a job usually stocks (first token of JobKinds).</summary>
        public static string MainKind(string job)
        {
            string k = JobKinds(job);
            if (string.IsNullOrEmpty(k))
                return "";
            int c = k.IndexOf('|');
            if (c < 0)
                c = k.IndexOf(',');
            return c > 0 ? k.Substring(0, c).Trim() : k.Trim();
        }

        static string KindOf(string entry)
        {
            if (string.IsNullOrEmpty(entry))
                return "";
            // Reason: Pin stores exact items ("item:10:3"); Count/Take must still match by goods kind ("plant").
            if (!entry.Contains(":"))
                return entry;
            string[] parts = entry.Split(':');
            string head = parts[0];
            if (head == "weapon" || head == "armor" || head == "potion")
                return head;
            if (head == "enchanted" && parts.Length > 1)
                return KindOf(entry.Substring(head.Length + 1));
            if (head == "item" && parts.Length >= 2)
            {
                int group;
                if (int.TryParse(parts[1], out group))
                    return CategoryOf(group);
            }
            return head;
        }

        /// <summary>Map DFU ItemGroups ints back to inventory kinds used by jobs and Buy.</summary>
        static string CategoryOf(int group)
        {
            var g = (DaggerfallWorkshop.Game.Items.ItemGroups)group;
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients1 ||
                g == DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients2)
                return "plant";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients1 ||
                g == DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients2 ||
                g == DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients3)
                return "creature";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.MensClothing ||
                g == DaggerfallWorkshop.Game.Items.ItemGroups.WomensClothing)
                return "clothing";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.Gems)
                return "gem";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.Jewellery)
                return "jewellery";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.Books)
                return "book";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.ReligiousItems)
                return "religious";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.Weapons)
                return "weapon";
            if (g == DaggerfallWorkshop.Game.Items.ItemGroups.Armor)
                return "armor";
            return "loot";
        }
    }
}
