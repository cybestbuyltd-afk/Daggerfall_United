// NPC Minds - institutions (T5.07): guilds, temples, council and shops as bodies with members, a leader,
// a fund, a service and a short rule; succession when the leader is gone. Preserves DFU faction names on Guild.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcInstitution
    {
        const int SeedFund = 40, Dues = 2, MaxMembers = 12;

        /// <summary>Sync membership from living folk, fill leaders, take dues, succeed the dead.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Orgs == null)
                ts.Orgs = new List<Institution>();
            EnsureCouncil(ts);
            SyncGuilds(ts, folk);
            SyncShops(ts, folk);
            foreach (Institution org in ts.Orgs)
            {
                ScrubMembers(org, folk);
                if (string.IsNullOrEmpty(org.LeaderKey) || !Alive(org.LeaderKey, folk))
                    Succeed(t, org, folk, day);
                CollectDues(org, folk);
            }
            NpcSimStore.MarkDirty();
        }

        static void EnsureCouncil(TownSim ts)
        {
            Institution c = ts.Orgs.Find(o => o.Kind == "council");
            if (c == null)
            {
                c = new Institution
                {
                    Kind = "council", Name = "Town council", Service = "laws and public works",
                    Rules = "elected seats; motions need a majority", Fund = SeedFund
                };
                ts.Orgs.Add(c);
            }
            c.Members = new List<string>(ts.Council ?? new List<string>());
            if (c.Members.Count > 0)
            {
                c.LeaderKey = c.Members[0];
                NpcProfile lead = NpcProfileStore.FindByKey(c.LeaderKey);
                c.LeaderName = lead != null ? lead.Name : "";
            }
        }

        static void SyncGuilds(TownSim ts, List<NpcProfile> folk)
        {
            var byName = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || !NpcGuildLife.IsMember(p) || p.Status == "dead")
                    continue;
                string g = p.Guild;
                if (!byName.ContainsKey(g))
                    byName[g] = new List<NpcProfile>();
                byName[g].Add(p);
            }
            foreach (var kv in byName)
            {
                string name = kv.Key;
                bool temple = name.IndexOf("temple", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                              name.IndexOf("divines", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                              name.IndexOf("order", System.StringComparison.OrdinalIgnoreCase) >= 0;
                Institution org = ts.Orgs.Find(o => o.Name == name);
                if (org == null)
                {
                    org = new Institution
                    {
                        Kind = temple ? "temple" : "guild", Name = name, Fund = SeedFund,
                        Service = temple ? "healing and rites" : "training and contracts",
                        Rules = "members serve; rank follows deeds"
                    };
                    ts.Orgs.Add(org);
                }
                org.Members.Clear();
                foreach (NpcProfile p in kv.Value)
                {
                    if (org.Members.Count >= MaxMembers)
                        break;
                    org.Members.Add(p.Key);
                }
            }
        }

        static void SyncShops(TownSim ts, List<NpcProfile> folk)
        {
            foreach (NpcProfile p in folk)
            {
                if (p == null || !p.HasShop || p.Status == "dead")
                    continue;
                string name = string.IsNullOrEmpty(p.ShopName) ? p.Name + "'s shop" : p.ShopName;
                Institution org = ts.Orgs.Find(o => o.Kind == "shop" && o.Name == name);
                if (org == null)
                {
                    org = new Institution
                    {
                        Kind = "shop", Name = name, Fund = Mathf.Max(0, p.ShopAccount),
                        Service = "goods and hire", Rules = "owner sets wages", LeaderKey = p.Key, LeaderName = p.Name
                    };
                    ts.Orgs.Add(org);
                }
                org.Members.Clear();
                org.Members.Add(p.Key);
                if (p.ShopWorkers != null)
                    foreach (string w in p.ShopWorkers)
                        if (!string.IsNullOrEmpty(w) && !org.Members.Contains(w))
                            org.Members.Add(w);
                org.LeaderKey = p.Key;
                org.LeaderName = p.Name;
                org.Fund = Mathf.Max(org.Fund, p.ShopAccount);
            }
        }

        static void ScrubMembers(Institution org, List<NpcProfile> folk)
        {
            if (org.Members == null)
                org.Members = new List<string>();
            org.Members.RemoveAll(k => !Alive(k, folk));
        }

        static bool Alive(string key, List<NpcProfile> folk)
        {
            if (string.IsNullOrEmpty(key))
                return false;
            NpcProfile p = folk.Find(x => x != null && x.Key == key) ?? NpcProfileStore.FindByKey(key);
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        static void Succeed(TownState t, Institution org, List<NpcProfile> folk, int day)
        {
            if (org.Members == null || org.Members.Count == 0)
            {
                org.LeaderKey = "";
                org.LeaderName = "";
                return;
            }
            NpcProfile best = null;
            int bestScore = int.MinValue;
            foreach (string key in org.Members)
            {
                NpcProfile p = folk.Find(x => x != null && x.Key == key) ?? NpcProfileStore.FindByKey(key);
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                int s = p.GoalProgress + NpcSimStore.Life(p).Xp + p.Skill;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            if (best == null)
                return;
            string was = org.LeaderName;
            org.LeaderKey = best.Key;
            org.LeaderName = best.Name;
            NpcProfileStore.AddMemory(best, "I lead " + org.Name + " now" + (!string.IsNullOrEmpty(was) ? " after " + was : "") + ".");
            if (t != null && !string.IsNullOrEmpty(was) && was != best.Name)
                NpcWorldStore.Record(t, best.Name + " succeeded as head of " + org.Name + ".");
            NpcHandover.Dbg("H215", "institution succeed", "{\"org\":" + NpcHandover.Q(org.Name) +
                ",\"leader\":" + NpcHandover.Q(best.Name) + ",\"kind\":" + NpcHandover.Q(org.Kind) + "}");
        }

        static void CollectDues(Institution org, List<NpcProfile> folk)
        {
            if (org.Kind == "shop" || org.Members == null)
                return;
            foreach (string key in org.Members)
            {
                NpcProfile p = folk.Find(x => x != null && x.Key == key);
                if (p == null || p.Gold < Dues || !SocietySim.CanAct(p))
                    continue;
                p.Gold -= Dues;
                org.Fund += Dues;
            }
        }

        public static Institution Find(TownSim ts, string name)
        {
            if (ts == null || ts.Orgs == null || string.IsNullOrEmpty(name))
                return null;
            return ts.Orgs.Find(o => o.Name == name);
        }

        /// <summary>Force sync + succession for verification (T5.07).</summary>
        public static string TestSync(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "need town";
            // Reason: seed a guild member so sync creates an org with a leader.
            NpcProfile m = folk.Find(p => p != null && SocietySim.CanAct(p) && string.IsNullOrEmpty(p.Guild));
            if (m != null)
                m.Guild = "Fighters Guild";
            Day(t, ts, folk, day);
            int n = ts.Orgs != null ? ts.Orgs.Count : 0;
            Institution g = ts.Orgs != null ? ts.Orgs.Find(o => o.Kind == "guild" || o.Kind == "temple") : null;
            Institution c = ts.Orgs != null ? ts.Orgs.Find(o => o.Kind == "council") : null;
            return "orgs=" + n +
                   (g != null ? " guild=" + g.Name + " lead=" + g.LeaderName + " mem=" + g.Members.Count + " fund=" + g.Fund : "") +
                   (c != null ? " councilLead=" + c.LeaderName + " seats=" + c.Members.Count : "");
        }
    }
}
