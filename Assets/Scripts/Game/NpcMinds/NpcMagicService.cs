// NPC Minds - T6.10 magic services: temple healing, enchanting and mage-gate transport
// with real practitioners, costs paid, and ledger-visible outcomes.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMagicService
    {
        const int HealCost = 15, EnchantCost = 25, GateCost = 20;

        public static bool IsMage(NpcProfile p)
        {
            if (p == null)
                return false;
            string o = (p.Occupation ?? "").ToLowerInvariant();
            string g = (p.Guild ?? "").ToLowerInvariant();
            return o == "scholar" || o.Contains("mage") || o.Contains("wizard") ||
                   g.Contains("mage") || g.Contains("arcan") || g.Contains("magic");
        }

        public static NpcProfile FindHealer(List<NpcProfile> folk)
        {
            // Reason: F-magic-healer — priest-last rewrite ignored Skill among healers.
            return NpcMagicHealerPick.Among(folk);
        }

        public static NpcProfile FindMage(List<NpcProfile> folk)
        {
            // Reason: F-magic-mage — first IsMage Find ignored Skill among practitioners.
            return NpcMagicMagePick.Among(folk);
        }

        static Institution Temple(TownSim ts)
        {
            if (ts == null || ts.Orgs == null)
                return null;
            return ts.Orgs.Find(o => o != null && o.Kind == "temple");
        }

        static Institution MageGuild(TownSim ts)
        {
            if (ts == null || ts.Orgs == null)
                return null;
            return ts.Orgs.Find(o => o != null && o.Kind == "guild" &&
                (o.Name.IndexOf("mage", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 o.Name.IndexOf("arcan", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 o.Service.IndexOf("magic", System.StringComparison.OrdinalIgnoreCase) >= 0));
        }

        /// <summary>Pay cost: prefer institution fund share; rest to the practitioner.</summary>
        static bool Pay(NpcProfile customer, NpcProfile worker, Institution org, int cost, string why)
        {
            if (customer == null || worker == null || cost <= 0)
                return false;
            if (customer.Gold < cost)
                return false;
            int toOrg = org != null ? cost / 3 : 0;
            int toWorker = cost - toOrg;
            customer.Gold -= cost;
            if (toOrg > 0)
                org.Fund += toOrg;
            worker.Gold += toWorker;
            NpcLedger.Record("transfer", "completed", customer.Key, customer.Name, customer.Region, customer.Town,
                             why ?? "magic service", "paid " + cost + " (" + toWorker + " to " + worker.Name +
                             (toOrg > 0 ? ", " + toOrg + " to " + org.Name : "") + ")", 0);
            return true;
        }

        /// <summary>Temple/healer clears injury for a fee (no lasting scar when treated).</summary>
        public static bool Heal(TownState t, TownSim ts, NpcProfile patient, NpcProfile healer)
        {
            if (t == null || patient == null || healer == null || !NpcRemedy.IsHealer(healer))
                return false;
            LifeState l = NpcSimStore.Life(patient);
            if (string.IsNullOrEmpty(l.Ailment) && patient.Status != "injured")
                return false;
            if (!Pay(patient, healer, Temple(ts), HealCost, "temple healing"))
                return false;
            // Reason: paid temple care treats the wound - Recover without lasting hurt.
            NpcAilment.Recover(patient, t, false);
            NpcWorldStore.AddEvent(t, patient.Name + " was healed at the temple by " + healer.Name + " for " + HealCost + " gold.");
            NpcHandover.Dbg("H234", "magic heal", "{\"who\":" + NpcHandover.Q(patient.Name) +
                ",\"by\":" + NpcHandover.Q(healer.Name) + ",\"cost\":" + HealCost + "}");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>A mage enchants one of the customer's goods (or makes a charm).</summary>
        public static bool Enchant(TownState t, TownSim ts, NpcProfile customer, NpcProfile mage)
        {
            if (t == null || customer == null || mage == null || !(IsMage(mage) || mage.Occupation == "scholar"))
                return false;
            if (!Pay(customer, mage, MageGuild(ts) ?? Temple(ts), EnchantCost, "enchanting"))
                return false;
            string baseKind = customer.Goods != null && customer.Goods.Count > 0 ? customer.Goods[0] : "charm";
            if (customer.Goods != null && customer.Goods.Count > 0)
                customer.Goods.RemoveAt(0);
            if (customer.Goods == null)
                customer.Goods = new List<string>();
            customer.Goods.Insert(0, "enchanted:" + KindOf(baseKind));
            NpcWorldStore.AddEvent(t, mage.Name + " enchanted a " + KindOf(baseKind) + " for " + customer.Name +
                                      " (" + EnchantCost + " gold).");
            NpcHandover.Dbg("H234", "magic enchant", "{\"who\":" + NpcHandover.Q(customer.Name) +
                ",\"by\":" + NpcHandover.Q(mage.Name) + ",\"item\":" + NpcHandover.Q(KindOf(baseKind)) +
                ",\"cost\":" + EnchantCost + "}");
            NpcSimStore.MarkDirty();
            return true;
        }

        static string KindOf(string row)
        {
            if (string.IsNullOrEmpty(row))
                return "charm";
            int c = row.IndexOf(':');
            return c > 0 ? row.Substring(0, c) : row;
        }

        /// <summary>Paid mage-gate: one-day trip to a neighbour (TripKind magic).</summary>
        public static bool Transport(TownState t, NpcProfile traveler, NpcProfile mage, int day)
        {
            if (t == null || traveler == null || mage == null || traveler == mage)
                return false;
            if (traveler.Status != "home")
                return false;
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 4);
            if (near.Count == 0)
                return false;
            NpcWorldMap.Town to = near[0];
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (!Pay(traveler, mage, MageGuild(ts), GateCost, "mage gate"))
                return false;
            if (!NpcTrips.StartMagic(traveler, t, to, day))
            {
                // Refund if the road could not open.
                traveler.Gold += GateCost;
                mage.Gold -= GateCost;
                return false;
            }
            NpcHandover.Dbg("H234", "magic gate", "{\"who\":" + NpcHandover.Q(traveler.Name) +
                ",\"by\":" + NpcHandover.Q(mage.Name) + ",\"to\":" + NpcHandover.Q(to.Name) +
                ",\"cost\":" + GateCost + "}");
            return true;
        }

        /// <summary>Daily: hurt folk may buy temple care; golded folk may enchant; idle may gate abroad.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null || folk == null || rng == null)
                return;
            NpcProfile healer = FindHealer(folk);
            NpcProfile mage = FindMage(folk);
            if (healer != null && rng.Next(100) < 18)
            {
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile p = folk[i];
                    if (p == null || p == healer || p.Gold < HealCost)
                        continue;
                    LifeState l = NpcSimStore.Life(p);
                    if (p.Status == "injured" || !string.IsNullOrEmpty(l.Ailment))
                    {
                        Heal(t, ts, p, healer);
                        break;
                    }
                }
            }
            if (mage != null && rng.Next(100) < 8)
            {
                NpcProfile rich = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile p = folk[i];
                    if (p != null && p != mage && p.Status == "home" && p.Gold >= EnchantCost + 10 &&
                        (rich == null || p.Gold > rich.Gold))
                        rich = p;
                }
                if (rich != null)
                    Enchant(t, ts, rich, mage);
            }
            if (mage != null && rng.Next(100) < 5)
            {
                NpcProfile go = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile p = folk[i];
                    if (p != null && p != mage && p.Status == "home" && p.Gold >= GateCost + 5 &&
                        NpcSimStore.Life(p).IdleDays >= 3)
                    {
                        go = p;
                        break;
                    }
                }
                if (go != null)
                    Transport(t, go, mage, day);
            }
        }

        /// <summary>T6.10: heal, enchant and gate each succeed with real costs.</summary>
        public static string TestMagic(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcInstitution.Day(t, ts, folk, day);
            NpcProfile healer = FindHealer(folk);
            if (healer == null)
            {
                healer = folk.Find(p => p != null && p.Status == "home" && p.Occupation != "child");
                if (healer != null)
                    healer.Occupation = "priest";
            }
            NpcProfile mage = FindMage(folk);
            if (mage == null || mage == healer)
            {
                mage = folk.Find(p => p != null && p != healer && p.Status == "home");
                if (mage != null)
                    mage.Occupation = "scholar";
            }
            NpcProfile patient = folk.Find(p => p != null && p != healer && p != mage && p.Status == "home");
            if (healer == null || mage == null || patient == null)
                return "no practitioners";
            patient.Gold = Mathf.Max(patient.Gold, HealCost + EnchantCost + GateCost + 20);
            mage.Gold = Mathf.Max(mage.Gold, 5);
            healer.Gold = Mathf.Max(healer.Gold, 5);
            NpcAilment.Strike(patient, day, "injury", 2);
            // Reason: Strike on a non-guard should not leave watch debt; clear if any.
            bool healed = Heal(t, ts, patient, healer);
            bool clear = string.IsNullOrEmpty(NpcSimStore.Life(patient).Ailment) && patient.Status == "home";
            if (patient.Goods == null)
                patient.Goods = new List<string>();
            if (patient.Goods.Count == 0)
                patient.Goods.Add("blade");
            bool enchanted = Enchant(t, ts, patient, mage);
            bool hasEnchant = patient.Goods.Exists(g => g != null && g.StartsWith("enchanted:"));
            bool gated = Transport(t, patient, mage, day);
            bool away = patient.Status == NpcTrips.Visiting && NpcSimStore.Life(patient).TripKind == "magic";
            bool ok = healed && clear && enchanted && hasEnchant && gated && away;
            NpcHandover.Dbg("H234", "magic test", "{\"healed\":" + NpcHandover.B(healed) +
                ",\"clear\":" + NpcHandover.B(clear) + ",\"enchanted\":" + NpcHandover.B(enchanted) +
                ",\"gated\":" + NpcHandover.B(gated) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "healed=" + healed + " clear=" + clear + " enchanted=" + enchanted +
                   " gated=" + gated + " ok=" + ok;
        }
    }
}
