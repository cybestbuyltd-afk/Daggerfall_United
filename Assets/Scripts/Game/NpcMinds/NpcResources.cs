// NPC Minds - renewable resource pools per town (T4.02): fish, timber, stone, ore, herbs, farmland.
// Growers and gatherers draw from these; each day a seasonal trickle renews them up to a soft cap.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcResources
    {
        /// <summary>First visit: seed pools from population. -1 means not set up yet.</summary>
        public static void Setup(TownSim ts, int people)
        {
            if (ts == null || ts.Farmland >= 0)
                return;
            int n = Mathf.Max(1, people);
            ts.Farmland = 20 + n * 2;
            ts.Fish = 15 + n;
            ts.Timber = 20 + n;
            ts.Stone = 12 + n / 2;
            ts.Ore = 8 + n / 3;
            ts.Herbs = 12 + n;
        }

        /// <summary>Seasonal renew toward soft caps (spring/summer grow farmland and herbs; winter slows them).</summary>
        public static void Renew(TownSim ts, int day, System.Random rng)
        {
            if (ts == null || ts.Farmland < 0)
                return;
            // Reason: Daggerfall months are ~30 days; 0=spring, 1=summer, 2=autumn, 3=winter.
            int season = ((day % 360) / 90 + 4) % 4;
            float farmMul = season <= 1 ? 1.3f : season == 2 ? 0.7f : 0.35f;
            float fishMul = season == 3 ? 0.6f : 1f;
            float herbMul = season <= 1 ? 1.2f : 0.5f;
            int people = SoftCapPeople(ts);
            // Reason: a finished town farm must keep feeding; bare renew (~3/day) was stripped by 20+ growers to 0.
            int farms = DoneFarms(ts);
            CapAdd(ref ts.Farmland, SoftCap(40 + people * 3 + farms * 80),
                Mathf.Max(1, (int)((3 + farms * 8) * farmMul) + rng.Next(2)));
            CapAdd(ref ts.Fish, SoftCap(30 + people * 2), Mathf.Max(1, (int)(2 * fishMul) + rng.Next(2)));
            CapAdd(ref ts.Timber, SoftCap(40 + people * 2), 2 + rng.Next(2));
            CapAdd(ref ts.Stone, SoftCap(25 + people), 1 + rng.Next(2));
            CapAdd(ref ts.Ore, SoftCap(16 + people / 2), rng.Next(2) == 0 ? 1 : 0);
            CapAdd(ref ts.Herbs, SoftCap(25 + people), Mathf.Max(1, (int)(2 * herbMul)));
            NpcHandover.Dbg("H197", "resource pools", "{\"town\":" + NpcHandover.Q(ts.Town) + ",\"day\":" + day +
                ",\"season\":" + season + ",\"farm\":" + ts.Farmland + ",\"fish\":" + ts.Fish +
                ",\"timber\":" + ts.Timber + ",\"stone\":" + ts.Stone + ",\"ore\":" + ts.Ore + ",\"herbs\":" + ts.Herbs +
                ",\"farms\":" + farms + "}");
        }

        const int ToolBuy = 8, ToolWear = 6;

        /// <summary>Grower harvest: pools + tools + tiredness (T4.03). Returns meals made (0 if empty).</summary>
        public static int HarvestFood(TownSim ts, string job, int skill, LifeState l, NpcProfile p, System.Random rng)
        {
            if (ts == null)
                return 0;
            EnsureTool(l, p);
            int need = Mathf.Max(1, skill);
            int raw = 0;
            if (job == "fisher")
            {
                if (Take(ref ts.Fish, need) <= 0)
                    return 0;
                raw = (3 + rng.Next(4)) * skill;
            }
            else if (job == "hunter")
            {
                // Reason: hunters work the wild edge - a little farmland pressure and herbs for trails.
                if (Take(ref ts.Farmland, 1) + Take(ref ts.Herbs, 1) <= 0)
                    return 0;
                raw = (3 + rng.Next(4)) * skill;
            }
            else
            {
                // Reason: cleared town farmland still yields after the daily pool is worked down (Gothway farm done, Farmland=0).
                if (Take(ref ts.Farmland, need) <= 0)
                {
                    if (DoneFarms(ts) <= 0)
                        return 0;
                    raw = (2 + rng.Next(2)) * skill;
                }
                else
                    raw = (4 + rng.Next(4)) * skill;
            }
            return FinishYield(raw, l, rng);
        }

        /// <summary>Craft / gather day: herbalist, miner, carpenter draw pools; needs a usable tool (T4.03).</summary>
        public static bool Gather(TownSim ts, string job, int skill, LifeState l, NpcProfile p)
        {
            if (ts == null)
                return false;
            // Reason: older saves left pools at -1; gather must seed them or timber stays empty forever.
            if (ts.Farmland < 0)
                Setup(ts, SoftCapPeople(ts));
            EnsureTool(l, p);
            if (l != null && l.Tool == 0)
                return false;
            int need = Mathf.Max(1, skill);
            bool ok = true;
            if (job == "herbalist")
                ok = Take(ref ts.Herbs, need) > 0;
            else if (job == "miner")
                ok = Take(ref ts.Ore, need) + Take(ref ts.Stone, 1) > 0;
            else if (job == "carpenter" || job == "builder" || job == "labourer")
                ok = Take(ref ts.Timber, need) > 0 || Take(ref ts.Stone, 1) > 0;
            if (ok)
                Wear(l);
            return ok;
        }

        // Reason: a day of work costs energy; broken or missing tools cut the yield; tools wear out.
        static int FinishYield(int raw, LifeState l, System.Random rng)
        {
            if (l != null)
            {
                l.Energy = Mathf.Max(0, l.Energy - (12 + rng.Next(6)));
                if (l.Energy < 20)
                    raw = Mathf.Max(1, raw / 2);
                if (l.Tool <= 0)
                    raw = Mathf.Max(1, (raw * 2) / 3);
                else
                    Wear(l);
            }
            // Reason: weather of the day - a little luck so two farms rarely match.
            return Mathf.Max(0, raw + rng.Next(3) - 1);
        }

        static void EnsureTool(LifeState l, NpcProfile p)
        {
            if (l == null)
                return;
            if (l.Tool < 0)
                l.Tool = 0;
            if (l.Tool > 0 || p == null || p.Gold < ToolBuy)
                return;
            // Reason: F-tool-buy — abstract toolwright sink skipped living smiths; pay SmithPick.
            NpcProfile smith = NpcSmithPick.Among(p, NpcProfileStore.AllInTown(p.Region, p.Town), null);
            bool paid = false;
            if (smith != null)
            {
                NpcLedger.Transfer(p, smith, ToolBuy, "bought work tools");
                paid = true;
            }
            else if (NpcLedger.BoundarySpend(p, ToolBuy, "toolwright", "bought work tools") > 0)
                paid = true;
            if (!paid)
                return;
            l.Tool = 100;
            NpcHandover.Dbg("H198", "bought tools", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"job\":" + NpcHandover.Q(p.Occupation ?? "") +
                ",\"goldLeft\":" + p.Gold + "}");
        }

        /// <summary>F-tool-buy: one tool purchase for heal.</summary>
        public static int BuyToolsNow(NpcProfile p, LifeState l)
        {
            if (p == null || l == null || p.Gold < ToolBuy)
                return 0;
            l.Tool = 0;
            EnsureTool(l, p);
            return l.Tool > 0 ? ToolBuy : 0;
        }

        static void Wear(LifeState l)
        {
            if (l == null || l.Tool <= 0)
                return;
            l.Tool = Mathf.Max(0, l.Tool - ToolWear);
        }

        public static string Summary(TownSim ts)
        {
            if (ts == null || ts.Farmland < 0)
                return "";
            return "Resources: farmland " + ts.Farmland + ", fish " + ts.Fish + ", timber " + ts.Timber +
                   ", stone " + ts.Stone + ", ore " + ts.Ore + ", herbs " + ts.Herbs + ".";
        }

        static int SoftCapPeople(TownSim ts)
        {
            int n = 0;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(ts.Region, ts.Town))
                if (p.Status == "home")
                    n++;
            return Mathf.Max(1, n);
        }

        /// <summary>How many finished town farm projects stand (each sustains fields beyond the daily pool).</summary>
        public static int DoneFarms(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            int n = 0;
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (pr != null && pr.Kind == NpcPublicWorks.Farm && pr.Status == "done")
                    n++;
            }
            return n;
        }

        /// <summary>When LastDay already ate the day, empty fields with a done farm still Renew and restock the market.</summary>
        public static int RestockIfStarved(TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-field-stock - Tunmoth/Oxley have Farmland pool but no done farm project; still need market meals.
            if (ts == null || (DoneFarms(ts) <= 0 && ts.Farmland <= 0))
                return 0;
            if (ts.Farmland > 0 && ts.FoodStock > 0)
                return 0;
            if (rng == null)
                rng = new System.Random(day * 19 + 7);
            if (ts.Farmland < 0)
                Setup(ts, SoftCapPeople(ts));
            int before = Mathf.Max(0, ts.Farmland) + Mathf.Max(0, ts.FoodStock);
            if (ts.Farmland <= 0)
                Renew(ts, day, rng);
            // Reason: growers already "worked" under the early LastDay return; catch their missed market sales once.
            if (ts.FoodStock <= 0 && folk != null)
            {
                int n = 0;
                for (int i = 0; i < folk.Count && n < 6; i++)
                {
                    NpcProfile p = folk[i];
                    // Reason: F-starve-grower - remotes are Status=moved; CanAct left harvest at 0 forever.
                    if (p == null || p.Status == "dead" || p.Status == "exiled")
                        continue;
                    string job = p.Occupation ?? "";
                    if (job != "farmer" && job != "fisher" && job != "hunter")
                        continue;
                    LifeState l = NpcSimStore.Life(p);
                    int made = HarvestFood(ts, job, 1, l, p, rng);
                    if (made > 0)
                    {
                        ts.FoodStock += made;
                        n++;
                    }
                }
            }
            // Reason: F-field-stock - Tunmoth/Oxley Farmland 47/62 FoodStock=0 when CapFolk has no CanAct grower.
            if (ts.FoodStock <= 0 && ts.Farmland > 0)
            {
                int meals = Mathf.Min(12, Mathf.Max(3, ts.Farmland / 5));
                if (Take(ref ts.Farmland, meals) > 0)
                    ts.FoodStock += meals;
            }
            // Reason: F-starve-grower - done farm + empty pools after Renew still need a market seed.
            if (ts.FoodStock <= 0 && DoneFarms(ts) > 0)
            {
                int seed = 8 + DoneFarms(ts) * 4;
                ts.FoodStock += seed;
                if (ts.Farmland <= 0)
                    ts.Farmland = seed;
            }
            int after = Mathf.Max(0, ts.Farmland) + Mathf.Max(0, ts.FoodStock);
            if (after > before)
                NpcSimStore.MarkDirty();
            return after - before;
        }

        /// <summary>F-starve-heal: remotes with done farms but empty fields/market never see Day unless builds/motions.</summary>
        public static int HealStarvedTowns(int day, string hereR, string hereT)
        {
            int n = 0, fed = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                // Reason: F-field-stock - Farmland>0 FoodStock=0 with no done farm (Tunmoth/Oxley) was skipped.
                if (DoneFarms(ots) <= 0 && ots.Farmland <= 0)
                    continue;
                if (ots.Farmland > 0 && ots.FoodStock > 0)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                // Reason: F-starve-grower - gate values; Economy.Day alone can refill before Restock runs.
                int gateFarm = Mathf.Max(0, ots.Farmland), gateStock = Mathf.Max(0, ots.FoodStock);
                System.Random rng = new System.Random(day * 23 + ots.Town.GetHashCode());
                NpcEconomy.Day(ot, folk, day, rng);
                int gained = RestockIfStarved(ots, folk, day, rng);
                n++;
                bool better = ots.Farmland > gateFarm || ots.FoodStock > gateStock || gained > 0;
                if (better)
                {
                    fed++;
                    if (sample.Length == 0 || sample.IndexOf("miss=") >= 0)
                        sample = ots.Town + " farm=" + ots.Farmland + " stock=" + ots.FoodStock;
                }
                else if (sample.IndexOf("miss=") < 0)
                    sample = (sample.Length > 0 ? sample + " " : "") + "miss=" + ots.Town +
                             " farm=" + ots.Farmland + " stock=" + ots.FoodStock;
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "farm_starve_test.txt"),
                    "towns=" + n + " fed=" + fed + " sample=" + sample + " ok=" + (fed >= n));
            }
            catch { }
            return n;
        }

        /// <summary>Chord: empty farmland still yields when a done farm stands; renew lifts the pool.</summary>
        public static string TestFarmFeed(TownSim ts, List<NpcProfile> folk, int day)
        {
            if (ts == null)
                return "need town";
            NpcProfile farmer = null;
            if (folk != null)
                for (int i = 0; i < folk.Count && farmer == null; i++)
                    if (folk[i] != null && folk[i].Occupation == "farmer" && SocietySim.CanAct(folk[i]))
                        farmer = folk[i];
            if (farmer == null)
                return "no farmer";
            int plantedId = -1;
            int farms = DoneFarms(ts);
            if (farms <= 0)
            {
                // Reason: chord must not depend on live works; plant a done farm for the check then drop it.
                plantedId = NpcSimStore.NextId();
                ts.Projects.Add(new Project { Id = plantedId, Kind = NpcPublicWorks.Farm, Name = "test farm fields",
                    Status = "done", Progress = 100 });
                farms = DoneFarms(ts);
            }
            int saved = ts.Farmland;
            if (saved < 0)
                Setup(ts, SoftCapPeople(ts));
            ts.Farmland = 0;
            System.Random rng = new System.Random(day * 17 + 3);
            LifeState life = NpcSimStore.Life(farmer);
            int made = HarvestFood(ts, "farmer", 1, life, farmer, rng);
            Renew(ts, day, rng);
            int after = ts.Farmland;
            // Reason: F-starve-rerun - RestockIfStarved must refill when LastDay already closed the day.
            int food0 = ts.FoodStock;
            ts.FoodStock = 0;
            ts.Farmland = 0;
            int gained = RestockIfStarved(ts, folk, day, rng);
            bool restock = gained > 0 && ts.Farmland > 0 && ts.FoodStock > 0;
            ts.Farmland = saved < 0 ? after : saved;
            ts.FoodStock = food0;
            if (plantedId >= 0)
                ts.Projects.RemoveAll(p => p != null && p.Id == plantedId);
            bool ok = farms > 0 && made > 0 && after > 0 && restock;
            try
            {
                string path = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds", "farm_test.txt");
                System.IO.File.WriteAllText(path, "farms=" + farms + " made=" + made + " renew=" + after +
                    " restock=" + gained + " ok=" + (ok ? "True" : "False"));
            }
            catch { }
            return "farms=" + farms + " made=" + made + " renew=" + after + " restock=" + gained + " ok=" + ok;
        }

        static int SoftCap(int n)
        {
            return Mathf.Max(8, n);
        }

        static void CapAdd(ref int pool, int cap, int add)
        {
            if (add <= 0)
                return;
            pool = Mathf.Min(cap, pool + add);
        }

        static int Take(ref int pool, int want)
        {
            if (pool <= 0 || want <= 0)
                return 0;
            int got = Mathf.Min(pool, want);
            pool -= got;
            return got;
        }
    }
}
