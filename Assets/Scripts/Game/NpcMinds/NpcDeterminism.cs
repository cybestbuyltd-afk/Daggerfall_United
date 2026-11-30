// NPC Minds - T8.06 determinism: stable folk order, reproducible day seeds, transactional coin/food moves.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDeterminism
    {
        /// <summary>Sort residents by key so day loops are order-stable across Dictionary/list churn.</summary>
        public static void SortFolk(List<NpcProfile> folk)
        {
            if (folk == null || folk.Count < 2)
                return;
            folk.Sort(CompareKey);
        }

        static int CompareKey(NpcProfile a, NpcProfile b)
        {
            string ka = a != null ? a.Key ?? "" : "";
            string kb = b != null ? b.Key ?? "" : "";
            return string.CompareOrdinal(ka, kb);
        }

        /// <summary>One reproducible RNG for a town-day (same day + town → same stream).</summary>
        public static System.Random Seed(int day, string town)
        {
            int h = town != null ? town.GetHashCode() : 0;
            return new System.Random(day * 7919 + h);
        }

        /// <summary>Move gold only when the payer has it; never go negative.</summary>
        public static bool PayGold(NpcProfile from, NpcProfile to, int amount, string why)
        {
            if (from == null || to == null || amount <= 0)
                return false;
            if (from.Gold < amount)
                return false;
            from.Gold -= amount;
            to.Gold += amount;
            NpcLedger.Record("transfer", "completed", from.Key, from.Name, from.Region, from.Town,
                             why ?? "pay", "paid " + amount + " gold to " + to.Name, 0);
            return true;
        }

        /// <summary>Take food from the market stock only when enough meals sit there.</summary>
        public static bool TakeFood(TownSim ts, int meals)
        {
            if (ts == null || meals <= 0)
                return false;
            if (ts.FoodStock < meals)
                return false;
            ts.FoodStock -= meals;
            return true;
        }

        /// <summary>Fingerprint of town + ordered folk gold for same-seed checks.</summary>
        public static string Finger(TownSim ts, List<NpcProfile> folk)
        {
            var sb = new StringBuilder();
            sb.Append(ts != null ? ts.Purse : -1).Append('|').Append(ts != null ? ts.FoodStock : -1).Append('|');
            if (folk == null)
                return sb.ToString();
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null)
                    continue;
                sb.Append(p.Key).Append('=').Append(p.Gold).Append(';');
            }
            return sb.ToString();
        }

        /// <summary>T8.06: same seed → same random stream; sort stable; pay is transactional.</summary>
        public static string TestDeterminism(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 2)
                return "need town";
            SortFolk(folk);
            bool sorted = true;
            for (int i = 1; i < folk.Count; i++)
            {
                if (folk[i - 1] == null || folk[i] == null)
                    continue;
                if (string.CompareOrdinal(folk[i - 1].Key ?? "", folk[i].Key ?? "") > 0)
                {
                    sorted = false;
                    break;
                }
            }

            var a = Seed(day, t.Town);
            var b = Seed(day, t.Town);
            bool seedOk = true;
            for (int i = 0; i < 8; i++)
            {
                if (a.Next(1000) != b.Next(1000))
                {
                    seedOk = false;
                    break;
                }
            }

            NpcProfile rich = folk[0], poor = folk[folk.Count - 1];
            for (int i = 0; i < folk.Count; i++)
            {
                if (folk[i] == null || folk[i].Status != "home")
                    continue;
                if (rich == null || folk[i].Gold > rich.Gold)
                    rich = folk[i];
                if (poor == null || folk[i].Gold < poor.Gold)
                    poor = folk[i];
            }
            int beforeR = rich.Gold, beforeP = poor.Gold;
            bool refuse = !PayGold(poor, rich, beforeP + 50, "determinism overdraw");
            bool noNeg = poor.Gold == beforeP && rich.Gold == beforeR;
            poor.Gold = Mathf.Max(poor.Gold, 5);
            beforeP = poor.Gold;
            beforeR = rich.Gold;
            bool paid = PayGold(poor, rich, 3, "determinism pay");
            bool moved = paid && poor.Gold == beforeP - 3 && rich.Gold == beforeR + 3;

            ts.FoodStock = Mathf.Max(ts.FoodStock, 2);
            int foodBefore = ts.FoodStock;
            bool took = TakeFood(ts, 1);
            bool foodOk = took && ts.FoodStock == foodBefore - 1;
            bool refuseFood = !TakeFood(ts, ts.FoodStock + 10);

            string f1 = Finger(ts, folk);
            SortFolk(folk);
            string f2 = Finger(ts, folk);
            bool fingerOk = f1 == f2;

            bool ok = sorted && seedOk && refuse && noNeg && paid && moved && foodOk && refuseFood && fingerOk;
            NpcHandover.Dbg("H250", "determinism", "{\"sorted\":" + NpcHandover.B(sorted) +
                ",\"seedOk\":" + NpcHandover.B(seedOk) + ",\"refuse\":" + NpcHandover.B(refuse) +
                ",\"noNeg\":" + NpcHandover.B(noNeg) + ",\"paid\":" + NpcHandover.B(paid) +
                ",\"moved\":" + NpcHandover.B(moved) + ",\"foodOk\":" + NpcHandover.B(foodOk) +
                ",\"refuseFood\":" + NpcHandover.B(refuseFood) + ",\"fingerOk\":" + NpcHandover.B(fingerOk) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            NpcSimStore.MarkDirty();
            return "sorted=" + sorted + " seed=" + seedOk + " refuse=" + refuse + " noNeg=" + noNeg +
                   " paid=" + paid + " moved=" + moved + " food=" + foodOk + " refuseFood=" + refuseFood +
                   " finger=" + fingerOk + " ok=" + ok;
        }
    }
}
