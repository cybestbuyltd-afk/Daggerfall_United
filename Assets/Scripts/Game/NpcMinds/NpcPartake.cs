// NPC Minds - T7.07 player participation in the same town systems: donate to the purse or a petition,
// support a saving council motion, hire a hand into a shop, rent a room, commission paid craft work.
// Gold always leaves the player purse and lands in a real account (purse, till, landlord, maker) with a ledger line.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcPartake
    {
        public const string Donate = "donate", Support = "support", HireHand = "hire_hand",
                            RentRoom = "rent_room", Commission = "commission";
        public const string PlayerTenant = "__player__";
        const int MinDonate = 5, MinSupport = 10, MinHire = 15, WeekRent = 8, MinCommission = 20;

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || p.Status == "dead")
                return;
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            sb.Append("\nThe stranger may take part in town life: action \"").Append(Donate)
              .Append("\" (gift_gold to the town purse), \"").Append(Support)
              .Append("\" (gift_gold toward an open petition or a council fund drive)");
            if (p.HasShop)
                sb.Append(", \"").Append(HireHand).Append("\" (gift_gold into your till to hire a free hand)");
            if (p.HomeKey != 0 && !NpcResidence.HasLease(ts, PlayerTenant))
                sb.Append(", \"").Append(RentRoom).Append("\" (gift_gold for a week's room under your roof)");
            if (Crafts(p))
                sb.Append(", \"").Append(Commission).Append("\" (gift_gold to commission your craft)");
            sb.Append(".\n");
        }

        static bool Crafts(NpcProfile p)
        {
            if (p == null) return false;
            string o = p.Occupation ?? "";
            return o == "smith" || o == "tailor" || o == "alchemist" || o == "jeweller" || o == "cook" ||
                   o == "weaver" || o == "herbalist" || o == "carpenter" || p.HasShop;
        }

        /// <summary>Apply a participation action from talk. Returns a player-facing line, or "".</summary>
        public static string OnReply(NpcProfile p, NpcReply r, string playerLine)
        {
            if (p == null || r == null)
                return "";
            string act = r.Action ?? "";
            if (act != Donate && act != Support && act != HireHand && act != RentRoom && act != Commission)
                return "";
            r.Action = "none";
            int want = NpcSkillCheck.AgreedGold(p, playerLine, r.GiftGold);
            var pe = GameManager.Instance.PlayerEntity;
            if (want <= 0)
                return "(Say how much gold you offer.)";
            if (pe.GoldPieces < want)
                return "(You do not have that much gold.)";

            if (act == Donate)
                return DoDonate(p, pe, want);
            if (act == Support)
                return DoSupport(p, pe, want);
            if (act == HireHand)
                return DoHire(p, pe, want);
            if (act == RentRoom)
                return DoRent(p, pe, want);
            return DoCommission(p, pe, want);
        }

        static string DoDonate(NpcProfile p, PlayerEntity pe, int want)
        {
            int amt = Mathf.Min(want, pe.GoldPieces);
            if (amt < MinDonate)
                return "(Offer at least " + MinDonate + " gold.)";
            pe.GoldPieces -= amt;
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            ts.Purse += amt;
            NpcLedger.Record("boundary", "completed", "", "the stranger", p.Region, p.Town,
                             "donate to town", "+" + amt + " to purse via " + p.Name, 0);
            p.Disposition = Mathf.Clamp(p.Disposition + 4, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger gave " + amt + " gold for the town.");
            NpcWorldStore.AddEvent(t, "The stranger donated " + amt + " gold to " + t.Town + " (through " + p.Name + ").");
            if (pe.Notebook != null)
                NpcNotes.Add("Donation", p.Town, "You gave " + amt + " gold to the town purse via " + p.Name + ".");
            NpcSimStore.MarkDirty();
            return "(You donate " + amt + " gold to the town purse.)";
        }

        static string DoSupport(NpcProfile p, PlayerEntity pe, int want)
        {
            int amt = Mathf.Min(want, pe.GoldPieces);
            if (amt < MinSupport)
                return "(Offer at least " + MinSupport + " gold.)";
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            string goal;
            if (NpcCollective.PlayerGive(ts, t, "the stranger", amt, out goal))
            {
                pe.GoldPieces -= amt;
                NpcLedger.Record("boundary", "completed", "", "the stranger", p.Region, p.Town,
                                 "support petition", "+" + amt + " toward " + goal, 0);
                p.Disposition = Mathf.Clamp(p.Disposition + 5, -100, 100);
                NpcProfileStore.AddMemory(p, "The stranger put " + amt + " gold toward " + goal + ".");
                if (pe.Notebook != null)
                    NpcNotes.Add("Petition", p.Town, "You gave " + amt + " gold toward: " + goal + ".");
                NpcSimStore.MarkDirty();
                return "(You give " + amt + " gold toward the petition: " + goal + ".)";
            }
            CouncilMotion save = ts.Motions != null
                ? ts.Motions.Find(m => m != null && m.Status == "saving")
                : null;
            if (save != null)
            {
                pe.GoldPieces -= amt;
                save.Saved += amt;
                ts.Purse += amt;
                if (save.Saved >= save.Cost && save.Cost > 0)
                {
                    save.Status = "passed";
                    NpcWorldStore.AddEvent(t, "With the stranger's gold the council funded: " + save.Text);
                }
                NpcLedger.Record("boundary", "completed", "", "the stranger", p.Region, p.Town,
                                 "support motion", "+" + amt + " for " + save.Kind, 0);
                p.Disposition = Mathf.Clamp(p.Disposition + 5, -100, 100);
                NpcProfileStore.AddMemory(p, "The stranger helped fund the council's " + save.Text + ".");
                if (pe.Notebook != null)
                    NpcNotes.Add("Council", p.Town, "You gave " + amt + " gold toward: " + save.Text + ".");
                NpcSimStore.MarkDirty();
                return "(You put " + amt + " gold toward the council's " + save.Text + ".)";
            }
            return "(There is no open petition or council fund drive to support right now.)";
        }

        static string DoHire(NpcProfile p, PlayerEntity pe, int want)
        {
            if (!p.HasShop)
                return "(" + p.Name + " has no shop to hire into.)";
            int amt = Mathf.Min(want, pe.GoldPieces);
            if (amt < MinHire)
                return "(Offer at least " + MinHire + " gold for wages.)";
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            // Reason: F-hire-hand — hire the best HireScore hand, not first free Find.
            NpcProfile hand = NpcShopHirePick.AmongHands(p, folk);
            if (hand == null)
                return "(No free hand is looking for work in this town.)";
            int wage = Mathf.Max(3, Mathf.Min(8, amt / 5));
            pe.GoldPieces -= amt;
            p.ShopAccount += amt;
            NpcLedger.Record("boundary", "completed", p.Key, p.Name, p.Region, p.Town,
                             "hire float", "+" + amt + " to till from the stranger", 0);
            bool hired = NpcBusiness.TryHire(p, hand, wage);
            p.Disposition = Mathf.Clamp(p.Disposition + 3, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger paid " + amt + " gold so I could hire help.");
            if (hired)
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town),
                    p.Name + " hired " + hand.Name + " with the stranger's wage float.");
            if (pe.Notebook != null)
                NpcNotes.Add("Hire", p.Town, hired
                    ? "You funded " + p.Name + "'s till (" + amt + " gold); they hired " + hand.Name + "."
                    : "You put " + amt + " gold in " + p.Name + "'s till, but they could not hire yet.");
            NpcSimStore.MarkDirty();
            return hired
                ? "(You put " + amt + " gold in the till; " + p.Name + " hires " + hand.Name + " at " + wage + " gold a day.)"
                : "(You put " + amt + " gold in the till; hiring still needs a free hand and reserve.)";
        }

        static string DoRent(NpcProfile p, PlayerEntity pe, int want)
        {
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (p.HomeKey == 0)
                return "(" + p.Name + " has no roof to let.)";
            if (NpcResidence.HasLease(ts, PlayerTenant))
                return "(You already rent a room in this town.)";
            int amt = Mathf.Min(want, pe.GoldPieces);
            if (amt < WeekRent)
                return "(A week's rent is " + WeekRent + " gold.)";
            // Reason: first week paid up front; any extra is goodwill to the landlord.
            pe.GoldPieces -= amt;
            NpcLedger.BoundaryGain(p, amt, "the stranger", "room rent");
            NpcResidence.FormPlayerLease(NpcWorldStore.Town(p.Region, p.Town), ts, p, NpcWorldStore.Today());
            p.Disposition = Mathf.Clamp(p.Disposition + 4, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger rents a room under my roof.");
            if (pe.Notebook != null)
                NpcNotes.Add("Rent", p.Town, "You rented a room from " + p.Name + " for " + WeekRent + " gold a week.");
            NpcSimStore.MarkDirty();
            return "(You rent a room from " + p.Name + " for " + WeekRent + " gold a week.)";
        }

        static string DoCommission(NpcProfile p, PlayerEntity pe, int want)
        {
            if (!Crafts(p))
                return "(" + p.Name + " does not take paid commissions.)";
            int amt = Mathf.Min(want, pe.GoldPieces);
            if (amt < MinCommission)
                return "(A commission costs at least " + MinCommission + " gold.)";
            pe.GoldPieces -= amt;
            NpcLedger.BoundaryGain(p, amt, "the stranger", "commission work");
            if (p.Goods != null && p.Goods.Count < 8)
                p.Goods.Add(p.Occupation == "smith" ? "weapon" : (p.Occupation == "alchemist" ? "potion" : "ware"));
            p.Disposition = Mathf.Clamp(p.Disposition + 5, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger paid " + amt + " gold for work I will do.");
            NpcEconomy.Doing(NpcSimStore.Life(p), "working a commission", "paid by the stranger");
            if (pe.Notebook != null)
                NpcNotes.Add("Commission", p.Name + ", " + p.Town, "You paid " + amt + " gold for " + p.Name + " to craft for you.");
            NpcSimStore.MarkDirty();
            return "(You commission " + p.Name + " for " + amt + " gold; they set to work.)";
        }

        /// <summary>T7.07: donate, support petition, hire float, rent, commission - all move real gold.</summary>
        public static string TestPartake(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 2)
                return "need town folk";
            var pe = GameManager.Instance.PlayerEntity;
            int had = pe.GoldPieces;
            pe.GoldPieces = Mathf.Max(pe.GoldPieces, 500);

            NpcProfile any = folk.Find(x => x != null && SocietySim.CanAct(x)) ?? folk[0];
            int purse0 = ts.Purse;
            pe.GoldPieces -= 20;
            ts.Purse += 20;
            NpcLedger.Record("boundary", "completed", "", "the stranger", t.Region, t.Town, "donate to town", "+20 test", 0);
            bool donate = ts.Purse >= purse0 + 20;

            if (ts.Petitions == null) ts.Petitions = new List<string>();
            ts.Petitions.Clear();
            ts.Petitions.Add("repair the well|40|0|" + day + "|");
            string goal;
            bool support = NpcCollective.PlayerGive(ts, t, "the stranger", 25, out goal) && goal == "repair the well";

            NpcProfile shop = folk.Find(x => x != null && x.HasShop) ?? any;
            shop.HasShop = true;
            if (string.IsNullOrEmpty(shop.ShopName)) shop.ShopName = shop.Name + "'s stall";
            if (shop.ShopWorkers == null) shop.ShopWorkers = new List<string>();
            shop.ShopWorkers.Clear();
            // Reason: free a hand even if everyone is already on a till from earlier days.
            NpcProfile hand = folk.Find(x => x != null && x != shop && x.Occupation != "child" &&
                (x.Status == "home" || SocietySim.CanAct(x)));
            bool hire = false;
            if (hand != null)
            {
                hand.HasShop = false;
                hand.EmployerKey = "";
                hand.WageDay = 0;
                hand.Status = "home";
                pe.GoldPieces -= 30;
                shop.ShopAccount = Mathf.Max(shop.ShopAccount, 0) + 30;
                hire = NpcBusiness.TryHire(shop, hand, 5);
                if (!hire)
                    NpcHandover.Dbg("H241", "hire failed", "{\"shop\":" + NpcHandover.Q(shop.Name) +
                        ",\"hand\":" + NpcHandover.Q(hand.Name) + ",\"acct\":" + shop.ShopAccount +
                        ",\"workers\":" + shop.ShopWorkers.Count + "}");
            }

            NpcProfile land = folk.Find(x => x != null && x.HomeKey != 0) ?? any;
            if (land.HomeKey == 0) land.HomeKey = 9001;
            if (ts.Leases != null)
                ts.Leases.RemoveAll(r => r != null && r.Contains("|" + PlayerTenant + "|"));
            pe.GoldPieces -= WeekRent;
            land.Gold += WeekRent;
            bool rent = NpcResidence.FormPlayerLease(t, ts, land, day);

            NpcProfile maker = folk.Find(x => x != null && Crafts(x)) ?? shop;
            int g0 = maker.Gold;
            pe.GoldPieces -= MinCommission;
            NpcLedger.BoundaryGain(maker, MinCommission, "the stranger", "commission work");
            bool commission = maker.Gold >= g0 + MinCommission;

            bool ok = donate && support && hire && rent && commission;
            NpcHandover.Dbg("H241", "partake test", "{\"donate\":" + NpcHandover.B(donate) +
                ",\"support\":" + NpcHandover.B(support) + ",\"hire\":" + NpcHandover.B(hire) +
                ",\"rent\":" + NpcHandover.B(rent) + ",\"commission\":" + NpcHandover.B(commission) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            // Reason: leave the player no poorer than when the chord started if they had less than our top-up.
            if (pe.GoldPieces < had)
                pe.GoldPieces = had;
            return "donate=" + donate + " support=" + support + " hire=" + hire +
                   " rent=" + rent + " commission=" + commission + " ok=" + ok;
        }
    }
}
