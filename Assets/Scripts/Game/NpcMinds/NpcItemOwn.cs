// NPC Minds - OT-G1: purchases leave owned stock with an intended purpose (personal/household/business/gift/resale).
// Buying is not using — Use lives in NpcItemUse (OT-G2).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcItemOwn
    {
        public const string Personal = "personal", Household = "household", Business = "business",
            Gift = "gift", Resale = "resale";
        const string Tag = "|item|intent|";

        /// <summary>Pay coin, gain owned units, record why they bought it. Returns units added.</summary>
        public static int Buy(NpcProfile p, string kind, string purpose, int cost)
        {
            if (p == null || string.IsNullOrEmpty(kind) || cost < 0)
                return 0;
            if (p.Gold < cost)
                return 0;
            string why = Normalize(purpose);
            int n = NpcInventory.Add(p, kind, 1);
            if (n <= 0)
                return 0;
            p.Gold -= cost;
            SetIntent(p, kind, why);
            NpcProfileStore.AddMemory(p, "I bought " + kind + " for " + why + " (" + cost + " gold).");
            NpcSimStore.MarkDirty();
            return n;
        }

        public static void SetIntent(NpcProfile p, string kind, string purpose)
        {
            LifeState l = NpcSimStore.Life(p);
            if (l.Lessons == null)
                l.Lessons = new List<string>();
            string k = kind.Replace("|", "/");
            l.Lessons.RemoveAll(x => x != null && x.IndexOf(Tag + k + "|") >= 0);
            l.Lessons.Add(NpcWorldStore.Today() + Tag + k + "|" + Normalize(purpose));
        }

        public static string IntentOf(NpcProfile p, string kind)
        {
            LifeState l = NpcSimStore.Life(p);
            if (l.Lessons == null || string.IsNullOrEmpty(kind))
                return "";
            string k = kind.Replace("|", "/");
            string prefix = Tag + k + "|";
            foreach (string row in l.Lessons)
            {
                if (row == null || row.IndexOf(prefix) < 0)
                    continue;
                int i = row.IndexOf(prefix);
                return row.Substring(i + prefix.Length);
            }
            return "";
        }

        static string Normalize(string purpose)
        {
            if (string.IsNullOrEmpty(purpose))
                return Personal;
            string p = purpose.ToLowerInvariant();
            if (p == Household || p == Business || p == Gift || p == Resale || p == Personal)
                return p;
            return Personal;
        }

        /// <summary>OT-G1 chord: buy leaves stock + intent; gold spent; not consumed yet.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (folk == null || folk.Count < 1)
                return "own ok=False need folk";
            NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x));
            if (p == null)
                return "own ok=False";
            p.Gold = Mathf.Max(p.Gold, 40);
            // Reason: need two free slots (food buy + gift) under MaxUnits.
            while (p.Goods != null && p.Goods.Count > NpcInventory.MaxUnits - 2)
                p.Goods.RemoveAt(p.Goods.Count - 1);
            int gold0 = p.Gold;
            int food0 = NpcInventory.Count(p, "plant");
            int meals0 = NpcSimStore.Life(p).Food;
            int n = Buy(p, "plant", Household, 5);
            bool owned = n == 1 && NpcInventory.Count(p, "plant") == food0 + 1;
            bool intent = IntentOf(p, "plant") == Household;
            bool paid = p.Gold == gold0 - 5;
            // Reason: G1 — buying must not eat the food; meals stay until Use.
            bool notUsed = NpcSimStore.Life(p).Food == meals0 && NpcInventory.Count(p, "plant") == food0 + 1;
            int gift = Buy(p, "clothing", Gift, 8);
            bool giftOk = gift == 1 && IntentOf(p, "clothing") == Gift;
            bool ok = owned && intent && paid && notUsed && giftOk;
            string result = "own owned=" + owned + " intent=" + intent + " paid=" + paid +
                            " notUsed=" + notUsed + " gift=" + giftOk + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "own_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
