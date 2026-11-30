// NPC Minds - the real things a "find and bring" task can ask for. Whatever the NPC speaks of ("a couple of gemstones
// and some silver or gold", "troll blood", "red roses") is matched against Daggerfall's own gem and ingredient items,
// so the task asks for things that exist - a gem request never turns into a herb hunt.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DaggerfallWorkshop;

namespace NpcMinds
{
    public static class NpcMaterials
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        const int PlantsA = (int)DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients1;
        const int PlantsB = (int)DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients2;

        static readonly DaggerfallWorkshop.Game.Items.ItemGroups[] Groups =
        {
            DaggerfallWorkshop.Game.Items.ItemGroups.Gems,
            DaggerfallWorkshop.Game.Items.ItemGroups.MetalIngredients,
            DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients1,
            DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients2,
            DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients3,
            DaggerfallWorkshop.Game.Items.ItemGroups.MiscellaneousIngredients1,
        };

        // Reason: "it costs 20 gold" / "gold pieces" is payment, never the metal to bring.
        static readonly Regex Coin = new Regex(@"\b\d+\s*gold\b|\bgold\s+(pieces?|coins?|septims?|crowns?)\b|\b(pay\w*|costs?|price|charge\w*|fee|worth|free|cheap)\b[^.?!]{0,30}\bgold\b", I);

        // A kind spoken without a name ("bring me gemstones") -> the group to choose from.
        static readonly Regex[] CategoryWords =
        {
            new Regex(@"\b(gem\w*|jewels?|precious\s+stones?|crystals?)\b", I),
            new Regex(@"\b(metals?|ores?|ingots?|nuggets?)\b", I),
            new Regex(@"\b(monster|creature|beast)\s+(parts?|bits|blood|remains)\b", I),
        };
        static readonly DaggerfallWorkshop.Game.Items.ItemGroups[] CategoryGroups =
        {
            DaggerfallWorkshop.Game.Items.ItemGroups.Gems,
            DaggerfallWorkshop.Game.Items.ItemGroups.MetalIngredients,
            DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients1,
        };

        static readonly HashSet<string> Everyday = new HashSet<string> { "lead", "tin", "iron", "mercury", "brass", "copper" };
        // Reason: gold and silver are what people pay with ("I haven't handed out any gold yet") - the metal needs a clear cue.
        static readonly HashSet<string> Money = new HashSet<string> { "gold", "silver" };
        static readonly Regex MoneyMetal = new Regex(@"\b(bars?|ingots?|ores?|nuggets?|chunks?|lumps?|raw|pure|solid)\s+(of\s+)?(gold|silver)\b|\b(gold|silver)\s+(ores?|ingots?|bars?|nuggets?|dust|metal|for\s+(the|a|my|your)\s+\w+)\b|\b(silver|gold)\s+(or|and)\s+(some\s+)?(silver|gold)\b", I);

        static List<int[]> all;

        /// <summary>Every gem and non-plant ingredient as {group, template}.</summary>
        public static List<int[]> All()
        {
            if (all != null)
                return all;
            var list = new List<int[]>();
            foreach (DaggerfallWorkshop.Game.Items.ItemGroups g in Groups)
                list.AddRange(Of(g));
            all = list;
            return all;
        }

        static HashSet<string> itemNames;

        /// <summary>The words are the name of a real gem, metal, creature part or plant ("Red Rose", "root tendrils").</summary>
        public static bool IsItemName(string words)
        {
            if (string.IsNullOrEmpty(words))
                return false;
            if (itemNames == null)
            {
                var set = new HashSet<string>();
                foreach (int[] t in All())
                    set.Add(Plain(t));
                foreach (int[] t in Plants())
                    set.Add(Plain(t));
                itemNames = set;
            }
            string w = words.Trim().ToLowerInvariant().Replace("'", "");
            return itemNames.Contains(w) || (w.EndsWith("s") && itemNames.Contains(w.Substring(0, w.Length - 1))) || itemNames.Contains(w + "s");
        }

        public static bool IsPlant(int[] t)
        {
            return t != null && (t[0] == PlantsA || t[0] == PlantsB);
        }

        /// <summary>The words speak of gems, metals or creature parts (by name or kind) - not herbs.</summary>
        public static bool Speaks(string words)
        {
            return Named(words, 1, null).Count > 0;
        }

        /// <summary>
        /// The real non-plant items the words ask for, at most want: named items first (in spoken order; "silver or
        /// gold" is one of them), then one per kind spoken without a name - from prefer when it holds one of that kind.
        /// </summary>
        public static List<int[]> Named(string words, int want, List<int[]> prefer)
        {
            var picked = new List<int[]>();
            if (string.IsNullOrEmpty(words) || want <= 0)
                return picked;
            string w = Coin.Replace(words.ToLowerInvariant().Replace("'", "").Replace("\u2019", ""), " ");
            var hits = new List<KeyValuePair<int, int[]>>();
            var seen = new HashSet<string>();
            foreach (int[] t in All())
            {
                string plain = Plain(t);
                if (plain.Length < 3 || !seen.Add(plain))
                    continue;
                Match m = Regex.Match(w, @"\b" + Regex.Escape(plain).Replace(@"\ ", @"\s+") + @"(s|es)?\b");
                if (!m.Success && plain.EndsWith("y"))
                    m = Regex.Match(w, @"\b" + Regex.Escape(plain.Substring(0, plain.Length - 1)) + @"ies\b");
                // Reason: "lead the way", "an iron will" are not metals - those names need a material cue next to them.
                if (m.Success && Everyday.Contains(plain) &&
                    !Regex.IsMatch(w, @"\b(some|of|bars?|ingots?|ores?|pieces?|chunks?|lumps?|nuggets?|and|or)\s+" + plain + @"\b|\b" + plain + @"\s+(ores?|ingots?|bars?|nuggets?|and|or)\b"))
                    continue;
                if (m.Success && Money.Contains(plain) && !MoneyMetal.IsMatch(w))
                    continue;
                if (m.Success)
                    hits.Add(new KeyValuePair<int, int[]>(m.Index, t));
            }
            hits.Sort((a, b) => a.Key.CompareTo(b.Key));
            int lastEnd = -1;
            foreach (var h in hits)
            {
                // Reason: "silver or gold" asks for one of the two, not both.
                bool alternative = lastEnd >= 0 && h.Key > lastEnd && Regex.IsMatch(w.Substring(lastEnd, h.Key - lastEnd), @"^\W*(or|either)\s+(some\s+|a\s+|an\s+)?$");
                lastEnd = h.Key + Plain(h.Value).Length;
                if (!alternative && picked.Count < want)
                    picked.Add(h.Value);
            }
            for (int c = 0; c < CategoryWords.Length && picked.Count < want; c++)
            {
                int g = (int)CategoryGroups[c];
                if (!CategoryWords[c].IsMatch(w) || picked.Exists(t => t[0] == g))
                    continue;
                int[] keep = prefer != null ? prefer.Find(t => t[0] == g) : null;
                if (keep == null)
                {
                    List<int[]> pool = Of(CategoryGroups[c]);
                    keep = pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : null;
                }
                if (keep != null)
                    picked.Add(keep);
            }
            return picked;
        }

        /// <summary>How many real things the words name: gems, metals, creature parts and plants together.</summary>
        public static int CountNamed(string words, int max)
        {
            string w = (words ?? "").ToLowerInvariant();
            int n = Named(w, max, null).Count;
            var said = new HashSet<string>();
            foreach (int[] t in Plants())
            {
                string plain = Plain(t);
                if (w.Contains(plain) && said.Add(plain))
                    n++;
            }
            return System.Math.Min(n, max);
        }

        /// <summary>The pack name without "(northern)" etc., lower case - what people say.</summary>
        public static string Plain(int[] t)
        {
            string n = Name(t);
            int paren = n.IndexOf(" (");
            return (paren > 0 ? n.Substring(0, paren) : n).ToLowerInvariant().Replace("'", "");
        }

        /// <summary>Real plant ingredients as {group, template}; common = the first group (grows anywhere).</summary>
        public static List<int[]> Plants(bool commonOnly = false)
        {
            var list = new List<int[]>();
            foreach (int v in System.Enum.GetValues(typeof(DaggerfallWorkshop.Game.Items.PlantIngredients1)))
                list.Add(new[] { (int)DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients1, v });
            if (commonOnly)
                return list;
            foreach (int v in System.Enum.GetValues(typeof(DaggerfallWorkshop.Game.Items.PlantIngredients2)))
                if (!list.Exists(x => x[1] == v))
                    list.Add(new[] { (int)DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients2, v });
            return list;
        }

        static readonly Dictionary<string, string> names = new Dictionary<string, string>();

        /// <summary>The item's name as the game shows it in the pack (so lists and words match).</summary>
        public static string Name(int[] t)
        {
            string key = t[0] + ":" + t[1], n;
            if (names.TryGetValue(key, out n))
                return n;
            try { n = DaggerfallWorkshop.Game.Items.ItemBuilder.CreateItem((DaggerfallWorkshop.Game.Items.ItemGroups)t[0], t[1]).LongName; }
            catch (System.Exception) { n = EnumName(t); }
            names[key] = n;
            return n;
        }

        static string EnumName(int[] t)
        {
            System.Type e = t[0] == (int)DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients1
                ? typeof(DaggerfallWorkshop.Game.Items.PlantIngredients1) : typeof(DaggerfallWorkshop.Game.Items.PlantIngredients2);
            string n = System.Enum.GetName(e, t[1]);
            return n != null ? n.Replace('_', ' ') : "item " + t[0] + ":" + t[1];
        }

        static List<int[]> Of(DaggerfallWorkshop.Game.Items.ItemGroups g)
        {
            var list = new List<int[]>();
            try
            {
                foreach (object v in DaggerfallUnity.Instance.ItemHelper.GetEnumArray(g))
                    list.Add(new[] { (int)g, (int)v });
            }
            catch (System.Exception) { }
            return list;
        }
    }
}
