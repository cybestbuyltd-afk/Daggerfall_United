// NPC Minds - CONNECT §23 chord: form a rent deal, Day settles it, reliability moves.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContractTest
    {
        /// <summary>Chord: open rent → Day tick → done + Reliable up for both parties.</summary>
        public static string Test(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return "need folk";
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null)
                return Write("contract ok=False needTown");
            if (ts.Contracts == null)
                ts.Contracts = new List<Deal>();
            NpcProfile landlord = folk.Find(p => p != null && SocietySim.CanAct(p) && p.HomeKey != 0);
            NpcProfile tenant = folk.Find(p => p != null && p != landlord && SocietySim.CanAct(p));
            if (landlord == null || tenant == null)
                return Write("contract ok=False needPair");
            int landGold = landlord.Gold, tenGold = tenant.Gold;
            tenant.Gold = Mathf.Max(tenant.Gold, 20);
            LifeState ll = NpcSimStore.Life(landlord), lt = NpcSimStore.Life(tenant);
            int reliL = ll.Reliable > 0 ? ll.Reliable : 50;
            int reliT = lt.Reliable > 0 ? lt.Reliable : 50;
            ll.Reliable = reliL;
            lt.Reliable = reliT;
            Deal d = new Deal
            {
                Id = NpcSimStore.NextId(),
                Kind = "rent",
                FromKey = landlord.Key, FromName = landlord.Name,
                ToKey = tenant.Key, ToName = tenant.Name,
                Goods = "", Amount = 8, DueDay = day + 7,
                PayFrom = "person", Status = "open",
                Terms = "chord-rent " + tenant.Name + " pays " + landlord.Name + " 8 gold"
            };
            ts.Contracts.Add(d);
            bool formed = d.Status == "open";
            NpcContract.Day(t, ts, folk, day, new System.Random(1));
            bool done = d.Status == "done";
            bool paid = d.Paid >= d.Amount;
            bool reliUp = ll.Reliable > reliL && lt.Reliable > reliT;
            bool ok = formed && done && paid && reliUp;
            // Reason: drop chord deal and restore gold so Test invents no lasting contract.
            ts.Contracts.Remove(d);
            landlord.Gold = landGold;
            tenant.Gold = tenGold;
            ll.Reliable = reliL;
            lt.Reliable = reliT;
            NpcSimStore.MarkDirty();
            return Write("contract formed=" + formed + " done=" + done + " paid=" + paid +
                         " reli=" + reliUp + " who=" + tenant.Name + "->" + landlord.Name + " ok=" + ok);
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "contract_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}
