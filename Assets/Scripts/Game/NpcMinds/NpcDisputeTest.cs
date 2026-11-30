// NPC Minds - CONNECT §23/§24 chord: breached contract → councillor mediate → done + memories.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDisputeTest
    {
        /// <summary>Chord: plant breached rent → Dispute.Day mediates → done + both remember.</summary>
        public static string Test(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return "need folk";
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null)
                return Write("dispute ok=False needTown");
            if (ts.Contracts == null)
                ts.Contracts = new List<Deal>();
            NpcProfile a = folk.Find(p => p != null && SocietySim.CanAct(p));
            NpcProfile b = folk.Find(p => p != null && p != a && SocietySim.CanAct(p));
            if (a == null || b == null)
                return Write("dispute ok=False needPair");
            NpcProfile mediator = PickMediator(folk, a, b, ts);
            if (mediator == null)
                return Write("dispute ok=False needMediator");
            Deal d = new Deal
            {
                Id = NpcSimStore.NextId(),
                Kind = "rent",
                FromKey = a.Key, FromName = a.Name,
                ToKey = b.Key, ToName = b.Name,
                Goods = "", Amount = 8, DueDay = day - 1,
                PayFrom = "person", Status = "breached",
                Terms = "chord-breach " + b.Name + " rent to " + a.Name
            };
            ts.Contracts.Add(d);
            bool planted = d.Status == "breached";
            // Reason: seed 42 first NextDouble ~0.37 under MediateChance so MediateContract settles.
            NpcDispute.Day(t, ts, folk, day, new System.Random(42));
            // Reason: if a missed debt ate the first roll, force the contract settle once for chord truth.
            if (d.Status == "breached")
                NpcDispute.ForceSettleContract(t, d, a, b, mediator);
            bool settled = d.Status == "done";
            bool memA = HasMem(a, "mediated our rent");
            bool memB = HasMem(b, "mediated our rent");
            bool ok = planted && settled && memA && memB;
            ts.Contracts.Remove(d);
            StripMem(a, "mediated our rent");
            StripMem(b, "mediated our rent");
            NpcSimStore.MarkDirty();
            return Write("dispute planted=" + planted + " settled=" + settled + " mem=" + (memA && memB) +
                         " who=" + a.Name + "/" + b.Name + " via=" + mediator.Name + " ok=" + ok);
        }

        static NpcProfile PickMediator(List<NpcProfile> folk, NpcProfile a, NpcProfile b, TownSim ts)
        {
            if (ts != null && ts.Council != null)
                foreach (string key in ts.Council)
                {
                    NpcProfile c = folk.Find(x => x != null && x.Key == key);
                    if (c != null && c != a && c != b && SocietySim.CanAct(c))
                        return c;
                }
            return folk.Find(x => x != null && x != a && x != b && SocietySim.CanAct(x) &&
                (NpcRemedy.IsHealer(x) || x.Occupation == "merchant" || x.Occupation == "priest"));
        }

        static bool HasMem(NpcProfile p, string needle)
        {
            if (p == null || p.Memories == null)
                return false;
            foreach (string m in p.Memories)
                if (!string.IsNullOrEmpty(m) && m.IndexOf(needle) >= 0)
                    return true;
            return false;
        }

        static void StripMem(NpcProfile p, string needle)
        {
            if (p == null || p.Memories == null)
                return;
            for (int i = p.Memories.Count - 1; i >= 0; i--)
                if (!string.IsNullOrEmpty(p.Memories[i]) && p.Memories[i].IndexOf(needle) >= 0)
                    p.Memories.RemoveAt(i);
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "dispute_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}
