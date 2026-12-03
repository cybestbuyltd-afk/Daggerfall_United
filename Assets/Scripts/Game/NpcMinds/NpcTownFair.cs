// NPC Minds - fairs the council votes for. A holiday of this world, a market day, or a feast already
// kept for a real deed. People gather in the square, the town is decorated, and those with wares sell them.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTownFair
    {
        const int Cost = 25, Ahead = 6, MarketGap = 36;

        static readonly string[] Big =
        {
            "Witches Festival", "Saturalia", "New Life", "Merchants Festival", "North Winds Festival",
            "Tales and Tallow", "Harvest End"
        };

        /// <summary>One fair motion, if a real holiday is coming or the square has had no market day for a while.</summary>
        public static bool Propose(TownState t, TownSim ts, NpcProfile by, int day)
        {
            if (t == null || ts == null || by == null)
                return false;
            if (ts.Fairs == null)
                ts.Fairs = new List<string>();
            for (int i = 2; i <= Ahead; i++)
            {
                string holiday = NpcLife.HolidayName(day + i, t.Region);
                if (!BigOne(holiday) || Known(ts, holiday))
                    continue;
                NpcCouncil.Put(ts, by, "fair", "Hold a fair for " + holiday + ": decorate the square and let people sell",
                    holiday + "|" + (day + i), Cost, "the calendar keeps " + holiday, day);
                return true;
            }
            if (!RecentMarket(ts, day))
            {
                NpcCouncil.Put(ts, by, "fair", "Hold a market day in the square: stalls, and people may sell what they have",
                    "Market day|" + (day + 2), Cost, "the square has had no market day for a while", day);
                return true;
            }
            return false;
        }

        /// <summary>The vote passed. The fair is on the day the motion named, not today unless that day is today.</summary>
        public static void Found(TownState t, TownSim ts, CouncilMotion m)
        {
            if (t == null || ts == null || m == null)
                return;
            if (ts.Fairs == null)
                ts.Fairs = new List<string>();
            string name = NameOf(m.Target);
            int when = WhenOf(m.Target, m.Day);
            ts.Fairs.Add(when + "|" + name + "|open");
            while (ts.Fairs.Count > 12)
                ts.Fairs.RemoveAt(0);
            string text = "The council of " + t.Town + " voted to hold " + name + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            NpcSimStore.Remember(ts, "festival", text);
        }

        /// <summary>The fair day: decorate, gather, and let people with real wares sell.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Fairs == null)
                ts.Fairs = new List<string>();
            for (int i = 0; i < ts.Fairs.Count; i++)
            {
                string row = ts.Fairs[i];
                if (row == null || !row.StartsWith(day + "|") || row.EndsWith("|held"))
                    continue;
                string name = NameOf(row.Substring(row.IndexOf('|') + 1));
                Hold(t, ts, folk, day, name);
                ts.Fairs[i] = day + "|" + name + "|held|" + lastSellers;
            }
            int doy = NpcSimStore.DayOfYear(day);
            if (ts.Festivals != null)
                foreach (Festival feast in ts.Festivals)
                    if (feast != null && feast.DayOfYear == doy && !Known(ts, feast.Name))
                    {
                        Hold(t, ts, folk, day, feast.Name);
                        ts.Fairs.Add(day + "|" + feast.Name + "|held|" + lastSellers);
                    }
        }

        static string lastSellers = "";

        /// <summary>The fair this person is selling at today, or empty.</summary>
        public static string StallOf(NpcProfile p)
        {
            if (p == null)
                return "";
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (ts == null || ts.Fairs == null)
                return "";
            int day = NpcWorldStore.Today();
            foreach (string row in ts.Fairs)
            {
                if (row == null || !row.StartsWith(day + "|") || row.IndexOf("|held|") < 0)
                    continue;
                int at = row.IndexOf("|held|");
                string sellers = row.Substring(at + 6);
                if (sellers.IndexOf(p.Name) < 0)
                    continue;
                string rest = row.Substring((day + "|").Length);
                return NameOf(rest);
            }
            return "";
        }

        /// <summary>A fair the council opened for today, or null.</summary>
        public static string Today(string region, string town)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            if (ts == null || ts.Fairs == null)
                return null;
            int day = NpcProfileStore.CurrentDay();
            foreach (string row in ts.Fairs)
                if (row != null && row.StartsWith(day + "|"))
                    return NameOf(row.Substring((day + "|").Length));
            return null;
        }

        public static void Describe(System.Text.StringBuilder sb, NpcProfile p)
        {
            if (sb == null || p == null)
                return;
            string name = Today(p.Region, p.Town);
            if (string.IsNullOrEmpty(name))
                return;
            sb.Append("TODAY the council holds ").Append(name).Append(" in the square. The town is decorated for it. People gather. ");
            if (StallOf(p).Length > 0)
                sb.Append("You have a stall and you are selling what you really have.\n");
            else
                sb.Append("You may go and look, and you buy only if you have coin and someone is selling.\n");
        }

        static void Hold(TownState t, TownSim ts, List<NpcProfile> folk, int day, string name)
        {
            string dress = Dress(name);
            NpcWorldStore.AddEvent(t, "The square of " + t.Town + " was decorated with " + dress + " for " + name + ".");
            var came = new List<string>();
            var sellers = new List<NpcProfile>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead" || NpcLifeStage.IsChild(p) && p.Age < 5)
                    continue;
                if (!SocietySim.CanAct(p) && p.Occupation != "child")
                    continue;
                if (came.Count < 16)
                {
                    came.Add(p.Name);
                    NpcProfileStore.AddMemory(p, "I went to " + name + " in the square.");
                    NpcFeelings.Feel(p, 8, 0, 0, -4, 0, "I was at " + name);
                }
                if (sellers.Count < 6 && CanSell(p))
                    sellers.Add(p);
            }
            var sold = new List<string>();
            foreach (NpcProfile s in sellers)
            {
                int pay = 8;
                if (ts.Purse >= pay)
                    ts.Purse -= pay;
                else
                    pay = 0;
                NpcProfile buyer = folk.Find(b => b != null && b != s && SocietySim.CanAct(b) && b.Gold >= 6 && !sellers.Contains(b));
                if (buyer != null)
                {
                    buyer.Gold -= 6;
                    pay += 6;
                    NpcProfileStore.AddMemory(buyer, "I bought something at " + s.Name + "'s stall at " + name + ".");
                }
                if (pay <= 0)
                    continue;
                s.Gold += pay;
                sold.Add(s.Name);
                NpcProfileStore.AddMemory(s, "I sold my wares at " + name + " and took " + pay + " gold.");
                NpcEconomy.Doing(NpcSimStore.Life(s), "selling their wares at " + name, "the council opened the square to sellers");
            }
            lastSellers = string.Join(";", sold.ToArray());
            string text = name + " was held in the square of " + t.Town + ". " + came.Count + " people gathered.";
            if (sold.Count > 0)
                text += " " + string.Join(", ", sold.ToArray()) + " sold their wares.";
            else
                text += " Nobody had wares to sell.";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            UnityEngine.Debug.Log("NPC Minds fair " + t.Town + ": " + text);
        }

        static bool CanSell(NpcProfile p)
        {
            if (p == null || NpcLifeStage.IsChild(p) || !SocietySim.CanAct(p))
                return false;
            if (p.HasShop || (p.Goods != null && p.Goods.Count > 0))
                return true;
            string job = (p.Occupation ?? "").ToLowerInvariant();
            return job.IndexOf("merchant") >= 0 || job.IndexOf("smith") >= 0 || job.IndexOf("tailor") >= 0 ||
                   job.IndexOf("alchem") >= 0 || job.IndexOf("baker") >= 0 || job.IndexOf("trader") >= 0 ||
                   job.IndexOf("hunter") >= 0 || job.IndexOf("cloth") >= 0;
        }

        static string Dress(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.IndexOf("witch") >= 0 || n.IndexOf("tallow") >= 0 || n.IndexOf("dead") >= 0)
                return "lanterns and straw figures";
            if (n.IndexOf("saturalia") >= 0 || n.IndexOf("north wind") >= 0 || n.IndexOf("new life") >= 0)
                return "greenery and candles";
            if (n.IndexOf("market") >= 0 || n.IndexOf("merchant") >= 0 || n.IndexOf("harvest") >= 0)
                return "stalls and coloured cloth";
            return "banners and flowers";
        }

        static bool BigOne(string holiday)
        {
            if (string.IsNullOrEmpty(holiday))
                return false;
            foreach (string b in Big)
                if (holiday.IndexOf(b, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        static bool Known(TownSim ts, string name)
        {
            if (ts.Fairs != null)
                foreach (string f in ts.Fairs)
                    if (f != null && f.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
            return ts.Motions != null && ts.Motions.Exists(m => m != null && m.Kind == "fair" && m.Target != null &&
                m.Target.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0 && (m.Status == "open" || m.Status == "saving"));
        }

        static bool RecentMarket(TownSim ts, int day)
        {
            if (ts.Fairs != null)
                foreach (string f in ts.Fairs)
                {
                    if (f == null || f.IndexOf("Market day", System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    int when = WhenOf(f, -1);
                    if (when >= 0 && day - when < MarketGap)
                        return true;
                }
            return ts.Motions != null && ts.Motions.Exists(m => m != null && m.Kind == "fair" && m.Text != null &&
                m.Text.StartsWith("Hold a market day") && day - m.Day < MarketGap);
        }

        static string NameOf(string target)
        {
            if (string.IsNullOrEmpty(target))
                return "the fair";
            int cut = target.IndexOf('|');
            string name = cut > 0 ? target.Substring(0, cut) : target;
            if (name.EndsWith("|open") || name.EndsWith("|held"))
                name = name.Substring(0, name.LastIndexOf('|'));
            return name;
        }

        static int WhenOf(string target, int fallback)
        {
            if (string.IsNullOrEmpty(target))
                return fallback;
            int cut = target.LastIndexOf('|');
            int when;
            if (cut > 0 && int.TryParse(target.Substring(cut + 1), out when))
                return when;
            cut = target.IndexOf('|');
            if (cut > 0 && int.TryParse(target.Substring(0, cut), out when))
                return when;
            return fallback;
        }
    }
}
