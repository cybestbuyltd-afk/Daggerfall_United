// NPC Minds - proof runs for the Living World packs' rarer turns: a fenced haul, a hired killing, a lost
// contract, a company that loses people and breaks up, alms, a war's end, the agent's leaving.
// Each sets up what the turn needs among the town's real people and then runs the same code the day runs.
// It changes the town: only "-livingdayshot" calls it, through tools\run_dry_test.ps1, which puts the stores back.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcLivingProof
    {
        public static List<string> Run(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            var log = new List<string>();
            int from = t.Journal.Count;
            // Reason: the killing goes first - a death needs a free case, and the break-in below opens one.
            Killing(t, ts, folk, day, log);
            Flush(t, ref from, log);
            Fence(t, ts, folk, day, log);
            Flush(t, ref from, log);
            Company(t, ts, folk, day, log);
            Flush(t, ref from, log);
            Alms(t, folk, log);
            Flush(t, ref from, log);
            Occult(t, ts, folk, day, log);
            Court(t, ts, folk, day, log);
            Built(t, ts, folk, day, log);
            Flush(t, ref from, log);
            log.Add("CARRIERS after the days: " + NpcCarry.Test(t.Region, t.Town));
            Errand(t, folk, log);
            Ends(t, folk, day, log);
            Flush(t, ref from, log);
            return log;
        }

        static void Flush(TownState t, ref int from, List<string> log)
        {
            for (int i = from; i < t.Journal.Count; i++)
                log.Add("  town record: " + t.Journal[i]);
            from = t.Journal.Count;
        }

        static string Last(NpcProfile p)
        {
            return p.Memories != null && p.Memories.Count > 0 ? p.Memories[p.Memories.Count - 1] : "(none)";
        }

        static void Fence(TownState t, TownSim ts, List<NpcProfile> folk, int day, List<string> log)
        {
            List<NpcProfile> able = NpcNightCrime.Burglars(folk);
            NpcProfile victim = folk.Find(p => p != null && p.Status == "home" && p.Goods != null && p.Goods.Count >= 2 && !able.Contains(p));
            if (able.Count == 0 || victim == null)
            {
                log.Add("FENCE: cannot be set up (burglars " + able.Count + ", someone with goods: " + (victim != null) + ")");
                return;
            }
            NpcProfile thief = able[0];
            // Reason: a thief whose pack is full can carry nothing off; this one is given room for the proof.
            while (thief.Goods.Count > 4)
                thief.Goods.RemoveAt(0);
            int thiefGold = thief.Gold, victimGoods = victim.Goods.Count, thiefGoods = thief.Goods.Count;
            NpcNightCrime.Rob(t, ts, folk, day, new System.Random(7), thief, victim, NpcNightCrime.Watch(folk), false);
            log.Add("FENCE 1 break-in: " + thief.Name + " gold " + thiefGold + " -> " + thief.Gold + ", " + victim.Name + " goods " + victimGoods + " -> " + victim.Goods.Count + ", thief goods " + thiefGoods + " -> " + thief.Goods.Count + ", hauls " + ts.Hauls.Count + " | thief: " + Last(thief));
            if (ts.Hauls.Count == 0)
                return;
            Haul h = ts.Hauls[ts.Hauls.Count - 1];
            NpcProfile fence = NpcNightCrime.FenceFor(thief, folk, h.Items.Count * 4);
            int fenceGold = fence != null ? fence.Gold : 0, had = fence != null ? fence.Goods.Count : 0, thiefHad = thief.Goods.Count;
            thiefGold = thief.Gold;
            NpcNightCrime.Fence(ts, folk, day + 1);
            log.Add("FENCE 2 sale: ok=" + (fence != null && ts.Hauls.Count == 0 && thief.Gold > thiefGold && fence.Gold < fenceGold && fence.Goods.Count > had && thief.Goods.Count < thiefHad) +
                    " " + (fence != null ? fence.Name + " gold " + fenceGold + " -> " + fence.Gold + ", goods " + had + " -> " + fence.Goods.Count : "no fence") + ", thief goods " + thiefHad + " -> " + thief.Goods.Count +
                    ", thief gold " + thiefGold + " -> " + thief.Gold + " | fence: " + (fence != null ? Last(fence) : "") + " | thief: " + Last(thief));
        }

        static void Killing(TownState t, TownSim ts, List<NpcProfile> folk, int day, List<string> log)
        {
            // Reason: this town has nobody both bitter and rich enough, so three people who have a foe are made so.
            int made = 0;
            for (int seed = 1; seed <= 60 && made < 6; seed++)
            {
                var rng = new System.Random(seed);
                NpcProfile client = folk.Find(p => p != null && SocietySim.CanAct(p) && !p.Protected && NpcSimStore.Life(p).Honesty < 100 &&
                                                   NpcFoePick.Among(p, folk, new System.Random(seed)) != null && NpcFoePick.Among(p, folk, new System.Random(seed)).Status == "home");
                if (client == null)
                    break;
                LifeState l = NpcSimStore.Life(client);
                l.Honesty = 20;
                l.Empathy = 20;
                client.Gold += 60;
                NpcProfile[] c = NpcNightCrime.Contract(folk, new System.Random(seed));
                if (c == null)
                {
                    l.Honesty = 100;
                    continue;
                }
                // Reason: a death waits while the town still has an open mystery; for the proof the desk is cleared.
                if (NpcMystery.Case != null)
                {
                    log.Add("KILLING: an open case (" + NpcMystery.Title(NpcMystery.Case) + ") would hold a death back; it is set aside for the proof.");
                    NpcWorldStore.World.Case = null;
                }
                int clientGold = c[0].Gold, killerGold = c[1].Gold;
                string before = c[2].Status;
                NpcNightCrime.Killing(t, ts, folk, day, rng);
                made++;
                log.Add("KILLING " + made + ": ok=" + (c[0].Gold == clientGold - 60 && c[1].Gold == killerGold + 60) + " " + c[0].Name + " paid " + c[1].Name + " to kill " + c[2].Name +
                        " | target " + before + " -> " + c[2].Status + " | killer " + c[1].Status + ": " + Last(c[1]) + " | target: " + Last(c[2]));
                // Reason: the same client must not be picked again; they have had their turn.
                l.Honesty = 100;
            }
            if (made == 0)
                log.Add("KILLING: nobody in town has a foe at home, or no hard person to hire.");
        }

        static void Company(TownState t, TownSim ts, List<NpcProfile> folk, int day, List<string> log)
        {
            if (ts.Companies.Count == 0)
                NpcCompany.Day(t, ts, folk, day);
            if (ts.Companies.Count == 0)
            {
                log.Add("COMPANY: none could form.");
                return;
            }
            Company c = ts.Companies[0];
            // Reason: the company waits for a wounded member; those hurt in the proofs above are well again.
            foreach (string key in c.Members)
                if (NpcProfileStore.FindByKey(key).Status == "injured")
                    NpcProfileStore.FindByKey(key).Status = "home";
            for (int d = day; d < day + 30 && c.BackDay < 0; d++)
                NpcCompany.Day(t, ts, folk, d);
            if (c.BackDay < 0)
            {
                log.Add("COMPANY: took no contract.");
                return;
            }
            // Reason: a lost contract is one most members come home hurt from; one of them does not come home at all.
            var members = new List<NpcProfile>();
            foreach (string key in c.Members)
                members.Add(NpcProfileStore.FindByKey(key));
            string job = c.JobId;
            int gold = 0;
            for (int i = 0; i < members.Count; i++)
            {
                members[i].Status = i == 0 ? "dead" : "injured";
                members[i].AwayPlace = "";
                gold += members[i].Gold;
            }
            NpcCompany.Settle(t, c, folk, c.BackDay);
            int after = 0;
            foreach (NpcProfile m in members)
                after += m.Gold;
            log.Add("COMPANY 1 lost: ok=" + (c.Lost == 1 && c.BackDay < 0 && after == gold) + " lost=" + c.Lost + " pay " + (after - gold) + " | board: " + Line(LivingParties.BoardNow(), job) + " | member: " + Last(members[members.Count - 1]));
            NpcProfile lead = members.Find(x => NpcWorldLeads.Carries(x));
            log.Add("LEAD from the lost contract: ok=" + (lead != null) + " | " + (lead != null ? lead.Name + ": " + lead.OwnNews : "nobody carries one") + " | " + NpcWorldLeads.Test(t.Region, t.Town));
            foreach (NpcProfile m in members)
                if (m.Status == "injured")
                    m.Status = "home";
            int size = c.Members.Count;
            bool can = NpcCompany.Muster(t, ts, c, folk);
            log.Add("COMPANY 2 the dead one is replaced: ok=" + (!c.Members.Contains(members[0].Key) && (c.Members.Count >= size || NpcCompany.Recruits(folk, c.Members, 1).Count == 0)) + " can go out " + can + ", members " + size + " -> " + c.Members.Count + ", free fighters left in town " + NpcCompany.Recruits(folk, c.Members, 4).Count);
            foreach (string key in c.Members)
                NpcProfileStore.FindByKey(key).Status = "dead";
            bool still = NpcCompany.Muster(t, ts, c, new List<NpcProfile>());
            log.Add("COMPANY 3 all dead, nobody to join: ok=" + (!still && ts.Companies.Count == 0) + " companies " + ts.Companies.Count);
        }

        static string Line(string board, string job)
        {
            foreach (string row in board.Split(';'))
                if (row.Contains(job))
                    return row.Trim();
            return "(not on the board)";
        }

        static void Alms(TownState t, List<NpcProfile> folk, List<string> log)
        {
            NpcProfile giver = folk.Find(p => p != null && NpcGuildLife.IsMember(p) && SocietySim.CanAct(p) && p.Gold >= 6);
            NpcProfile poor = folk.Find(p => p != null && p != giver && SocietySim.CanAct(p) && !NpcGuildLife.IsMember(p));
            if (giver == null || poor == null)
            {
                log.Add("ALMS: cannot be set up.");
                return;
            }
            // Reason: alms go to someone with next to nothing who is hungry; one person is made so.
            poor.Gold = 0;
            NpcSimStore.Life(poor).Hunger = 100;
            foreach (NpcProfile o in folk)
                if (o != poor && NpcSimStore.Life(o).Hunger >= 100)
                    NpcSimStore.Life(o).Hunger = 99;
            var d = new NpcFactionDay.Doing { Guild = giver.Guild, Kind = NpcFactionDay.Kind(giver.Guild), What = "collecting alms", Effect = "alms" };
            d.Members.Add(giver);
            int had = giver.Gold;
            int given = NpcFactionDay.Give(giver, folk, d);
            log.Add("ALMS: ok=" + (given > 0 && giver.Gold == had - given && poor.Gold == given) + " " + giver.Name + " gold " + had + " -> " + giver.Gold + ", " + poor.Name + " gold 0 -> " + poor.Gold + " | poor: " + Last(poor));
        }

        static void Built(TownState t, TownSim ts, List<NpcProfile> folk, int day, List<string> log)
        {
            DaggerfallWorkshop.Game.GameManager game = DaggerfallWorkshop.Game.GameManager.Instance;
            int before = LivingWorldBuilder.Placed().Count;
            NpcBuilt.Day(t, ts, folk, day);   // what already stands is taken in first
            UnityEngine.Vector3 at = game.PlayerObject.transform.position + game.PlayerObject.transform.forward * 4f;
            string answer = LivingWorldBuilder.TestPlace(at, "test block");
            int after = LivingWorldBuilder.Placed().Count;
            int noted = NpcBuilt.Day(t, ts, folk, day);
            log.Add("BUILT: ok=" + (after == before + 1 && noted == 1) + " the builder answered: " + answer + " | pieces here " + before + " -> " + after + " | the town noted " + noted + " | " + NpcBuilt.Test(t.Region, t.Town));
        }

        static void Court(TownState t, TownSim ts, List<NpcProfile> folk, int day, List<string> log)
        {
            log.Add("EVIDENCE: " + NpcEvidence.Test(t.Region, t.Town));
            List<NpcProfile> watch = NpcNightCrime.Watch(folk);
            NpcProfile thief = folk.Find(p => p != null && SocietySim.CanAct(p) && p.Occupation == "thief" &&
                                              (ts.Cases == null || !ts.Cases.Exists(x => x != null && x.AccusedKey == p.Key && x.Status != "fined" && x.Status != "jailed" && x.Status != "cleared" && x.Status != "appealed")));
            if (watch.Count == 0 || thief == null)
            {
                log.Add("EVIDENCE: no guard or no free thief to try");
                return;
            }
            // Two cases, one after the other, each run to its hearing: the second starts with the file from the first.
            for (int round = 0; round < 2; round++)
            {
                int d = day + 20 + round * 5, before = LivingInvestigations.Confidence(thief.Name), gold = thief.Gold;
                thief.Status = "home";
                CourtCase c = NpcJustice.Report(t, ts, watch[0], thief, "housebreaking", new List<NpcProfile> { watch[0] }, d);
                if (c == null)
                {
                    log.Add("EVIDENCE round " + round + ": the court would not open a case");
                    return;
                }
                int opened = c.Evidence;
                string booked = LivingInvestigations.Knowledge(thief.Name) + " " + LivingInvestigations.Confidence(thief.Name);
                NpcJustice.Day(t, ts, folk, d + 1);
                NpcJustice.Day(t, ts, folk, d + 2);
                log.Add("EVIDENCE round " + round + ": ok=" + (LivingInvestigations.Confidence(thief.Name) > before || before >= 100) + " " + thief.Name + " book before " + before + ", after the report " + booked +
                        ", case evidence " + opened + " -> " + c.Status + " (fine " + c.Fine + ", gold " + gold + " -> " + thief.Gold + ") | book now " + LivingInvestigations.Knowledge(thief.Name) + " | " + Last(thief));
            }
        }

        static void Occult(TownState t, TownSim ts, List<NpcProfile> folk, int day, List<string> log)
        {
            log.Add("BLOOD: " + NpcBloodline.Test(t.Region, t.Town));
            LivingVampireSociety.FamilyNow f = LivingVampireSociety.Family(t.Region);
            NpcProfile v = ts.VampireKey.Length > 0 ? NpcProfileStore.FindByKey(ts.VampireKey) : NpcBloodline.Candidate(folk);
            if (f != null && v != null)
            {
                if (ts.VampireKey.Length == 0)
                    NpcBloodline.Turn(ts, v, f, day);
                // Reason: three feedings, each seen by the watch, are what it takes for the watch to name them.
                for (int i = 1; i <= 3 && v.Status == "home"; i++)
                    NpcBloodline.Feed(t, ts, folk, v, f, day + i * 5, true);
                log.Add("BLOOD after three nights seen: ok=" + (v.Status == "exiled" && ts.VampireKey.Length == 0) + " " + v.Name + " is " + v.Status + " | " + Last(v));
            }
            string coven = "";
            for (int i = 0; i < 12 && coven.Length == 0; i++)
                coven = NpcCoven.Gathers(t.Region, t.Town, day + i);
            log.Add("COVEN: " + NpcCoven.Test(t.Region, t.Town));
            if (coven.Length > 0)
            {
                List<NpcProfile> go = NpcCoven.Goers(folk, day);
                NpcCoven.Night(t, folk, coven, day, new System.Random(3));
                log.Add("COVEN night: went " + go.Count + (go.Count > 0 ? " | " + go[0].Name + ": " + Last(go[0]) : ""));
            }
        }

        static void Errand(TownState t, List<NpcProfile> folk, List<string> log)
        {
            // Reason: the town has no priest with a full larder and someone unwell on the same day; a well-off
            // person stands in as the sender and a wounded one is taken from those hurt in the proofs above.
            List<NpcProfile> free = NpcCarry.Carriers(folk);
            NpcProfile sender = folk.Find(p => p != null && SocietySim.CanAct(p) && p.Gold >= 5 && !free.Contains(p));
            NpcProfile hurt = folk.Find(p => p != null && p.Status == "injured" && p != sender);
            if (free.Count == 0 || sender == null || hurt == null)
            {
                log.Add("ERRAND: cannot be set up (carriers " + free.Count + ", hurt " + (hurt != null) + ")");
                return;
            }
            NpcSimStore.Life(sender).Food = 3;
            int food = NpcSimStore.Life(hurt).Food, gold = free[0].Gold;
            NpcCarry.Do(t, new NpcCarry.Job { Kind = "errand", Payer = sender, Carrier = free[0], To = hurt });
            log.Add("ERRAND: ok=" + (NpcSimStore.Life(sender).Food == 2 && NpcSimStore.Life(hurt).Food == food + 1 && free[0].Gold == gold + 1) + " sender food 3 -> " + NpcSimStore.Life(sender).Food +
                    ", " + hurt.Name + " food " + food + " -> " + NpcSimStore.Life(hurt).Food + ", carrier gold " + gold + " -> " + free[0].Gold + " | hurt: " + Last(hurt));
        }

        static void Ends(TownState t, List<NpcProfile> folk, int day, List<string> log)
        {
            int ended = LivingPolitics.TestEnd(t.Region);
            NpcWarTime.Day(t, folk, day);
            log.Add("WAR ENDS: wars ended " + ended + " | " + NpcWarTime.Test(t.Region, t.Town));
            LivingHeroes.TestMove(5);
            NpcHeroVisit.Day(t, folk, day);
            log.Add("AGENT LEAVES: " + NpcHeroVisit.Test(t.Region, t.Town));
        }
    }
}