// NPC Minds - OT-G2: owned goods are actually used (eaten, medicated, tooled, gifted, sold).
// Buying alone never counts as use — that is NpcItemOwn.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcItemUse
    {
        /// <summary>Alive adult may use goods (injured still take medicine / eat).</summary>
        static bool MayUse(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Occupation != "child";
        }

        /// <summary>Eat one personal/household plant or creature unit from goods. True when stock and hunger change.</summary>
        public static bool EatGoods(NpcProfile p)
        {
            if (!MayUse(p))
                return false;
            string kind = FirstEdible(p);
            if (string.IsNullOrEmpty(kind))
                return false;
            string why = NpcItemOwn.IntentOf(p, kind);
            if (why == NpcItemOwn.Gift || why == NpcItemOwn.Resale || why == NpcItemOwn.Business)
                return false;
            if (NpcInventory.Take(p, kind, 1) <= 0)
                return false;
            LifeState l = NpcSimStore.Life(p);
            int hunger0 = l.Hunger;
            l.Hunger = Mathf.Max(0, l.Hunger - 45);
            ClearIntentIfGone(p, kind);
            NpcProfileStore.AddMemory(p, "I ate my " + kind + " (owned stock).");
            NpcEconomy.Doing(l, "eating owned food", "they had " + kind + " on hand");
            NpcSimStore.MarkDirty();
            return l.Hunger < hunger0;
        }

        /// <summary>Drink one potion while ailing; marks treated and shortens recovery. Consumes the unit.</summary>
        public static bool Medicate(NpcProfile p)
        {
            if (!MayUse(p))
                return false;
            LifeState l = NpcSimStore.Life(p);
            if (string.IsNullOrEmpty(l.Ailment) || NpcInventory.Count(p, "potion") < 1)
                return false;
            if (NpcInventory.Take(p, "potion", 1) <= 0)
                return false;
            string kind; int sev, until, treated, lasting; string carer;
            if (!ParseAilment(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting))
            {
                ClearIntentIfGone(p, "potion");
                return false;
            }
            int day = NpcWorldStore.Today();
            treated = 1;
            until = Mathf.Max(day + 1, until - 3 - sev);
            l.Ailment = (carer ?? "") + "|" + kind + "|" + sev + "|" + until + "|" + treated + "|" + lasting;
            if (p.Status == "injured")
                p.StatusUntilDay = until;
            ClearIntentIfGone(p, "potion");
            NpcProfileStore.AddMemory(p, "I used a potion on my " + kind + ".");
            NpcEconomy.Doing(l, "taking medicine", "they had a potion for their " + kind);
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Spend one business/personal weapon as work tools; restores Life.Tool.</summary>
        public static bool UseTool(NpcProfile p)
        {
            if (!MayUse(p))
                return false;
            if (NpcInventory.Count(p, "weapon") < 1)
                return false;
            string why = NpcItemOwn.IntentOf(p, "weapon");
            if (why == NpcItemOwn.Gift || why == NpcItemOwn.Resale)
                return false;
            if (NpcInventory.Take(p, "weapon", 1) <= 0)
                return false;
            LifeState l = NpcSimStore.Life(p);
            int before = l.Tool;
            l.Tool = 100;
            ClearIntentIfGone(p, "weapon");
            NpcProfileStore.AddMemory(p, "I put a weapon to work as my tools.");
            NpcEconomy.Doing(l, "mending tools from stock", "they used an owned weapon as tools");
            NpcSimStore.MarkDirty();
            return l.Tool > before || before <= 0;
        }

        /// <summary>Gift moves one unit and its gift intent to the receiver (ownership change).</summary>
        public static bool GiveGift(NpcProfile from, NpcProfile to, string kind)
        {
            if (from == null || to == null || string.IsNullOrEmpty(kind) || from.Key == to.Key)
                return false;
            if (NpcInventory.Count(from, kind) < 1)
                return false;
            if (NpcItemOwn.IntentOf(from, kind) != NpcItemOwn.Gift)
                return false;
            if (NpcInventory.Take(from, kind, 1) <= 0)
                return false;
            if (NpcInventory.Add(to, kind, 1) <= 0)
            {
                // Reason: receiver full — put the unit back so stock is never lost.
                NpcInventory.Add(from, kind, 1);
                return false;
            }
            ClearIntentIfGone(from, kind);
            NpcItemOwn.SetIntent(to, kind, NpcItemOwn.Personal);
            NpcProfileStore.AddMemory(from, "I gave " + kind + " to " + to.Name + ".");
            NpcProfileStore.AddMemory(to, from.Name + " gave me " + kind + ".");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Sell one business/resale unit: stock leaves seller, gold moves, buyer owns it.</summary>
        public static bool SellStock(NpcProfile seller, NpcProfile buyer, string kind, int price)
        {
            if (seller == null || buyer == null || string.IsNullOrEmpty(kind) || price < 0)
                return false;
            if (NpcInventory.Count(seller, kind) < 1 || buyer.Gold < price)
                return false;
            string why = NpcItemOwn.IntentOf(seller, kind);
            if (why != NpcItemOwn.Business && why != NpcItemOwn.Resale && why != "")
                return false;
            if (NpcInventory.Take(seller, kind, 1) <= 0)
                return false;
            if (NpcInventory.Add(buyer, kind, 1) <= 0)
            {
                NpcInventory.Add(seller, kind, 1);
                return false;
            }
            buyer.Gold -= price;
            seller.Gold += price;
            ClearIntentIfGone(seller, kind);
            NpcItemOwn.SetIntent(buyer, kind, NpcItemOwn.Personal);
            NpcProfileStore.AddMemory(seller, "I sold " + kind + " to " + buyer.Name + " for " + price + " gold.");
            NpcSimStore.MarkDirty();
            return true;
        }

        static string FirstEdible(NpcProfile p)
        {
            if (NpcInventory.Count(p, "plant") > 0)
                return "plant";
            if (NpcInventory.Count(p, "creature") > 0)
                return "creature";
            return "";
        }

        static void ClearIntentIfGone(NpcProfile p, string kind)
        {
            if (NpcInventory.Count(p, kind) > 0)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.Lessons == null)
                return;
            string k = kind.Replace("|", "/");
            string tag = "|item|intent|" + k + "|";
            l.Lessons.RemoveAll(x => x != null && x.IndexOf(tag) >= 0);
        }

        static bool ParseAilment(string row, out string kind, out int sev, out int until,
            out string carer, out int treated, out int lasting)
        {
            kind = "injury"; sev = 1; until = -1; carer = ""; treated = 0; lasting = 0;
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            if (p.Length < 6)
                return false;
            carer = p[0] ?? "";
            kind = string.IsNullOrEmpty(p[1]) ? "injury" : p[1];
            int.TryParse(p[2], out sev);
            int.TryParse(p[3], out until);
            int.TryParse(p[4], out treated);
            int.TryParse(p[5], out lasting);
            return true;
        }

        /// <summary>F-sellstock-remote: business weapon sold via SellStock offscreen.</summary>
        public static int HealSellTowns(string hereR, string hereT)
        {
            int n = 0, sold = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile seller = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                NpcProfile buyer = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child" &&
                    seller != null && x.Key != seller.Key);
                if (seller == null || buyer == null)
                    continue;
                n++;
                while (seller.Goods != null && seller.Goods.Count > NpcInventory.MaxUnits - 2)
                    seller.Goods.RemoveAt(seller.Goods.Count - 1);
                while (buyer.Goods != null && buyer.Goods.Count > NpcInventory.MaxUnits - 2)
                    buyer.Goods.RemoveAt(buyer.Goods.Count - 1);
                NpcItemOwn.Buy(seller, "weapon", NpcItemOwn.Business, 0);
                buyer.Gold = Mathf.Max(buyer.Gold, 50);
                int s0 = NpcInventory.Count(seller, "weapon");
                int b0 = NpcInventory.Count(buyer, "weapon");
                int g0 = buyer.Gold;
                if (SellStock(seller, buyer, "weapon", 7) && NpcInventory.Count(seller, "weapon") == s0 - 1 &&
                    NpcInventory.Count(buyer, "weapon") == b0 + 1 && buyer.Gold == g0 - 7)
                {
                    sold++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + seller.Name + "->" + buyer.Name + " gold=" + buyer.Gold;
                }
            }
            if (sold > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "sellstock_remote_test.txt"),
                    "towns=" + n + " sold=" + sold + " sample=" + sample + " ok=" + (sold > 0));
            }
            catch { }
            return sold;
        }

        /// <summary>F-gift-remote: gift-intent clothing between two remotes via GiveGift.</summary>
        public static int HealGiftTowns(string hereR, string hereT)
        {
            int n = 0, gifted = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile a = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child" &&
                    a != null && x.Key != a.Key);
                if (a == null || b == null)
                    continue;
                n++;
                while (a.Goods != null && a.Goods.Count > NpcInventory.MaxUnits - 2)
                    a.Goods.RemoveAt(a.Goods.Count - 1);
                while (b.Goods != null && b.Goods.Count > NpcInventory.MaxUnits - 2)
                    b.Goods.RemoveAt(b.Goods.Count - 1);
                NpcItemOwn.Buy(a, "clothing", NpcItemOwn.Gift, 0);
                int a0 = NpcInventory.Count(a, "clothing");
                int b0 = NpcInventory.Count(b, "clothing");
                if (GiveGift(a, b, "clothing") && NpcInventory.Count(a, "clothing") == a0 - 1 &&
                    NpcInventory.Count(b, "clothing") == b0 + 1)
                {
                    gifted++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "->" + b.Name;
                }
            }
            if (gifted > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "gift_remote_test.txt"),
                    "towns=" + n + " gifted=" + gifted + " sample=" + sample + " ok=" + (gifted > 0));
            }
            catch { }
            return gifted;
        }

        /// <summary>F-tool-remote: Tool=0 + owned weapon; prove UseTool restores tools offscreen.</summary>
        public static int HealToolTowns(string hereR, string hereT)
        {
            int n = 0, mended = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                while (p.Goods != null && p.Goods.Count > NpcInventory.MaxUnits - 2)
                    p.Goods.RemoveAt(p.Goods.Count - 1);
                NpcItemOwn.Buy(p, "weapon", NpcItemOwn.Business, 0);
                LifeState l = NpcSimStore.Life(p);
                l.Tool = 0;
                int w0 = NpcInventory.Count(p, "weapon");
                if (UseTool(p) && NpcInventory.Count(p, "weapon") == w0 - 1 && l.Tool == 100)
                {
                    mended++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " tool=" + l.Tool;
                }
            }
            if (mended > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "tool_remote_test.txt"),
                    "towns=" + n + " mended=" + mended + " sample=" + sample + " ok=" + (mended > 0));
            }
            catch { }
            return mended;
        }

        /// <summary>F-medicate-remote: injure + potion; prove Medicate marks treated offscreen.</summary>
        public static int HealMedTowns(string hereR, string hereT)
        {
            int n = 0, med = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                while (p.Goods != null && p.Goods.Count > NpcInventory.MaxUnits - 2)
                    p.Goods.RemoveAt(p.Goods.Count - 1);
                NpcAilment.Strike(p, NpcWorldStore.Today(), "illness", 2);
                NpcItemOwn.Buy(p, "potion", NpcItemOwn.Personal, 0);
                LifeState l = NpcSimStore.Life(p);
                int pot0 = NpcInventory.Count(p, "potion");
                if (Medicate(p) && NpcInventory.Count(p, "potion") == pot0 - 1 &&
                    !string.IsNullOrEmpty(l.Ailment) && l.Ailment.IndexOf("|1|") >= 0)
                {
                    med++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " " + (l.Doing ?? "");
                }
            }
            if (med > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "medicate_remote_test.txt"),
                    "towns=" + n + " med=" + med + " sample=" + sample + " ok=" + (med > 0));
            }
            catch { }
            return med;
        }

        /// <summary>F-eatgoods-remote: seed plant + hungry adult; prove EatGoods offscreen.</summary>
        public static int HealEatTowns(string hereR, string hereT)
        {
            int n = 0, ate = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                while (p.Goods != null && p.Goods.Count > NpcInventory.MaxUnits - 2)
                    p.Goods.RemoveAt(p.Goods.Count - 1);
                NpcItemOwn.Buy(p, "plant", NpcItemOwn.Personal, 0);
                int plant0 = NpcInventory.Count(p, "plant");
                LifeState l = NpcSimStore.Life(p);
                l.Hunger = 80;
                if (EatGoods(p) && NpcInventory.Count(p, "plant") == plant0 - 1 && l.Hunger < 80)
                {
                    ate++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " hunger=" + l.Hunger + " plant=" +
                                 NpcInventory.Count(p, "plant");
                }
            }
            if (ate > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "eatgoods_remote_test.txt"),
                    "towns=" + n + " ate=" + ate + " sample=" + sample + " ok=" + (ate > 0));
            }
            catch { }
            return ate;
        }

        /// <summary>OT-G2 chord: eat/medicate/tool/gift/sell each consume or transfer owned stock.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (folk == null || folk.Count < 2)
                return "use ok=False need folk";
            NpcProfile a = folk.Find(x => x != null && SocietySim.CanAct(x));
            NpcProfile b = folk.Find(x => x != null && SocietySim.CanAct(x) && a != null && x.Key != a.Key);
            if (a == null || b == null)
                return "use ok=False";
            while (a.Goods != null && a.Goods.Count > NpcInventory.MaxUnits - 4)
                a.Goods.RemoveAt(a.Goods.Count - 1);
            while (b.Goods != null && b.Goods.Count >= NpcInventory.MaxUnits)
                b.Goods.RemoveAt(b.Goods.Count - 1);
            a.Gold = Mathf.Max(a.Gold, 30);
            b.Gold = Mathf.Max(b.Gold, 30);

            NpcItemOwn.Buy(a, "plant", NpcItemOwn.Personal, 4);
            int plant0 = NpcInventory.Count(a, "plant");
            LifeState la = NpcSimStore.Life(a);
            la.Hunger = 80;
            bool ate = EatGoods(a) && NpcInventory.Count(a, "plant") == plant0 - 1 && la.Hunger < 80;

            NpcItemOwn.Buy(a, "potion", NpcItemOwn.Personal, 6);
            NpcAilment.Strike(a, NpcWorldStore.Today(), "illness", 2);
            bool med = Medicate(a) && NpcInventory.Count(a, "potion") == 0 &&
                       !string.IsNullOrEmpty(la.Ailment) && la.Ailment.IndexOf("|1|") >= 0;

            NpcItemOwn.Buy(a, "weapon", NpcItemOwn.Business, 5);
            la.Tool = 0;
            bool tool = UseTool(a) && NpcInventory.Count(a, "weapon") == 0 && la.Tool == 100;

            // Reason: receiver needs room for gift and later resale purchase.
            while (b.Goods != null && b.Goods.Count > NpcInventory.MaxUnits - 2)
                b.Goods.RemoveAt(b.Goods.Count - 1);
            NpcItemOwn.Buy(a, "clothing", NpcItemOwn.Gift, 5);
            int clothA0 = NpcInventory.Count(a, "clothing");
            int clothB0 = NpcInventory.Count(b, "clothing");
            bool gift = GiveGift(a, b, "clothing") && NpcInventory.Count(a, "clothing") == clothA0 - 1 &&
                        NpcInventory.Count(b, "clothing") == clothB0 + 1;

            NpcItemOwn.Buy(a, "gem", NpcItemOwn.Resale, 5);
            int gem0 = NpcInventory.Count(a, "gem");
            int goldB0 = b.Gold;
            int gemB0 = NpcInventory.Count(b, "gem");
            bool sold = SellStock(a, b, "gem", 7) && NpcInventory.Count(a, "gem") == gem0 - 1 &&
                        NpcInventory.Count(b, "gem") == gemB0 + 1 && b.Gold == goldB0 - 7;

            // Reason: buy alone still must not eat — plant bought for household stays until EatGoods.
            int meals0 = la.Food;
            int plantBuy = NpcInventory.Count(a, "plant");
            NpcItemOwn.Buy(a, "plant", NpcItemOwn.Household, 3);
            bool buyNotUse = la.Food == meals0 && NpcInventory.Count(a, "plant") == plantBuy + 1;

            bool ok = ate && med && tool && gift && sold && buyNotUse;
            string result = "use ate=" + ate + " med=" + med + " tool=" + tool + " gift=" + gift +
                            " sold=" + sold + " buyNotUse=" + buyNotUse + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "use_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
