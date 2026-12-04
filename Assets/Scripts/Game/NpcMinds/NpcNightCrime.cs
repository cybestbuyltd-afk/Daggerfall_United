// NPC Minds - night crimes (Living World: Night Crimes, with the thieves, fences and assassins of Professions).
// The pack's measures say when the night is and how often a crime is tried. The crimes are done by the town's
// own people: someone tempted breaks into a real neighbour's house while they sleep and takes coin and goods;
// the guards on the night watch may catch them at the door, and then the court has a case. What was taken is
// sold the next day to a dishonest trader who asks no questions. Rarely someone with a bitter enemy and the coin
// pays a hard person to kill them in the night: the target dies, is wounded, or the killer is caught.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class Haul
    {
        public string ThiefKey = "", Kind = "";
        public List<string> Items = new List<string>();     // the very goods taken, as they lie in the thief's pack
        public int Day = -1;
    }

    public static class NpcNightCrime
    {
        const int Fee = 60, PiecePrice = 4, KillRarity = 4;

        /// <summary>One town day: yesterday's haul is fenced, then this night's crime is tried.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || ts.NightCrimeDay >= day)
                return;
            ts.NightCrimeDay = day;
            NpcSimStore.MarkDirty();
            Fence(ts, folk, day);
            // Reason: seeds that only step by the day give nearly the same first roll night after night; the day is
            // hashed in with the town's name so each night is its own.
            var rng = new System.Random(Hash(t.Town + "|night|" + day));
            int roll = rng.Next(100);
            if (roll >= Chance(folk.Count))
                return;
            UnityEngine.Debug.Log("NPC Minds night: a crime is tried in " + t.Town + " (day " + day + ", roll " + roll + ").");
            if (rng.Next(100) < LivingNightCrimes.Number("assassinShare", 25) && rng.Next(KillRarity) == 0 && Killing(t, ts, folk, day, rng))
                return;
            BreakIn(t, ts, folk, day, rng);
        }

        /// <summary>Chance in a hundred that a crime is tried this night, from the pack's hourly chance and night hours.</summary>
        public static int Chance(int people)
        {
            int start = LivingNightCrimes.Number("startHour", 21), end = LivingNightCrimes.Number("endHour", 5);
            int hours = ((end - start) % 24 + 24) % 24;
            // Reason: the pack rolls each night hour for a town full of strangers; ours has only its own few
            // tempted people, so one roll a night stands for the whole night, and a small town sees less.
            int chance = LivingNightCrimes.Number("hourlyChance", 15) * Math.Max(1, hours) / 6;
            return Math.Max(5, Math.Min(40, chance * Math.Min(people, 60) / 60));
        }

        /// <summary>The guards who walk at night.</summary>
        public static List<NpcProfile> Watch(List<NpcProfile> folk)
        {
            return folk.FindAll(p => p != null && p.Occupation == "guard" && SocietySim.CanAct(p) && NpcRoutine.NightWatch(p));
        }

        /// <summary>Those who would break in tonight.</summary>
        public static List<NpcProfile> Burglars(List<NpcProfile> folk)
        {
            return folk.FindAll(p => p != null && SocietySim.CanAct(p) && !p.Protected && p.Occupation != "guard" && NpcEconomy.Tempted(p));
        }

        static double CatchOdds(TownState t, List<NpcProfile> watch)
        {
            return Math.Min(0.8, NpcCouncil.CatchChance(t.Region, t.Town) * 0.5 + 0.1 * watch.Count);
        }

        static void BreakIn(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            List<NpcProfile> able = Burglars(folk);
            if (able.Count == 0)
            {
                UnityEngine.Debug.Log("NPC Minds night: nobody in " + t.Town + " is tempted.");
                return;
            }
            NpcProfile thief = able[rng.Next(able.Count)];
            // Reason: only someone who is at home asleep can be broken in on - not one away, jailed or dead.
            NpcProfile victim = NpcTheftPick.Victim(thief, folk.FindAll(p => p != null && p.Status == "home" && p.Occupation != "child"), rng);
            if (victim == null)
            {
                UnityEngine.Debug.Log("NPC Minds night: " + thief.Name + " found nobody worth robbing.");
                return;
            }
            List<NpcProfile> watch = Watch(folk);
            Rob(t, ts, folk, day, rng, thief, victim, watch, watch.Count > 0 && rng.NextDouble() < CatchOdds(t, watch));
        }

        // The break-in itself, once it is settled who, whose house, and whether the watch is at the door.
        internal static void Rob(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng, NpcProfile thief, NpcProfile victim, List<NpcProfile> watch, bool caught)
        {
            string house = victim.Name + "'s " + (victim.HasShop ? "shop" : "house");
            string text;
            if (caught)
            {
                NpcProfile guard = watch[rng.Next(watch.Count)];
                text = guard.Name + " of the night watch caught " + thief.Name + " breaking into " + house + ".";
                CourtCase court = NpcJustice.Report(t, ts, guard, thief, "housebreaking", new List<NpcProfile> { guard }, day);
                if (court != null)
                    court.Evidence = Math.Max(court.Evidence, 70);
                NpcSkills.Did(guard, "fight", "Night watch", "catching a housebreaker", NpcSkills.DayPoints, true);
                NpcFeelings.Feel(guard, 6, 0, 0, 0, 0, "I caught a housebreaker");
                NpcProfileStore.AddMemory(guard, "On the night watch I caught " + thief.Name + " breaking into " + house + ".");
                NpcProfileStore.AddMemory(thief, guard.Name + " of the watch caught me breaking into " + house + ". I got nothing.");
                NpcProfileStore.AddMemory(victim, text);
                NpcProfileStore.SetRelation(victim, "enemy", thief.Name);
                NpcWorldStore.AddNews(t.Region, t.Town, "The night watch of " + t.Town + " caught a thief at the door of " + house + ".");
            }
            else
            {
                int gold = Math.Min(victim.Gold, 20 + rng.Next(0, 60));
                victim.Gold -= gold;
                thief.Gold += gold;
                // Reason: the very goods change hands, and only as many as the thief can carry - nothing is lost
                // on the way (a full pack used to swallow what was taken).
                var haul = new Haul { ThiefKey = thief.Key, Kind = NpcGoods.NameOf(NpcInventory.FirstKind(victim)), Day = day };
                int want = 1 + rng.Next(0, 2);
                while (haul.Items.Count < want && victim.Goods.Count > 0 && thief.Goods.Count < NpcInventory.MaxUnits)
                {
                    string item = victim.Goods[victim.Goods.Count - 1];
                    victim.Goods.RemoveAt(victim.Goods.Count - 1);
                    thief.Goods.Add(item);
                    haul.Items.Add(item);
                }
                int pieces = haul.Items.Count;
                if (pieces > 0)
                    ts.Hauls.Add(haul);
                string took = gold + " gold" + (pieces > 0 ? " and " + pieces + " of their goods" + (haul.Kind.Length > 0 ? " (" + haul.Kind + ")" : "") : "");
                text = house + " was broken into in the night and " + took + (pieces > 0 ? " were" : " was") + " taken. Nobody knows who.";
                text = char.ToUpperInvariant(text[0]) + text.Substring(1);
                NpcProfileStore.AddMemory(thief, "In the night I broke into " + house + " and took " + took + ". Nobody saw me.");
                NpcProfileStore.AddMemory(victim, "My " + (victim.HasShop ? "shop" : "house") + " was broken into while I slept and " + took + (pieces > 0 ? " were" : " was") + " taken.");
                NpcFeelings.Feel(victim, 0, 8, 6, 4, 0, "I was robbed in the night");
                NpcNeeds.Robbed(victim, gold);
                NpcMystery.FromTheft(t, thief, victim, folk, rng);
            }
            NpcSkills.Did(thief, "explore", "Housebreaking", "a break-in by night", NpcSkills.DayPoints, !caught);
            NpcWorldStore.AddEvent(t, text);
            NpcReputation.AfterTheft(t, thief, victim, caught, text);
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H307", "night break-in", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"thief\":" + NpcHandover.Q(thief.Name) + ",\"victim\":" + NpcHandover.Q(victim.Name) + ",\"caught\":" + NpcHandover.B(caught) + "}");
            // #endregion
        }

        /// <summary>The trader who would buy from this thief with no questions asked, or null.</summary>
        public static NpcProfile FenceFor(NpcProfile thief, List<NpcProfile> folk, int cost)
        {
            NpcProfile best = null;
            int low = 45;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p == thief || !SocietySim.CanAct(p) || p.Gold < cost || p.Goods.Count >= NpcInventory.MaxUnits || !(p.HasShop || p.Occupation == "merchant" || p.Occupation == "pawnbroker"))
                    continue;
                int honesty = NpcSimStore.Life(p).Honesty;
                if (honesty < low)
                {
                    low = honesty;
                    best = p;
                }
            }
            return best;
        }

        // Reason: stolen goods are worth nothing until someone buys them; an honest town gives a thief no buyer.
        internal static void Fence(TownSim ts, List<NpcProfile> folk, int day)
        {
            for (int i = ts.Hauls.Count - 1; i >= 0; i--)
            {
                Haul h = ts.Hauls[i];
                NpcProfile thief = NpcProfileStore.FindByKey(h.ThiefKey);
                // Reason: what the thief no longer holds (sold to the player, given away) cannot be fenced.
                h.Items.RemoveAll(x => thief == null || !thief.Goods.Contains(x));
                if (thief == null || thief.Status == "dead" || day - h.Day > 10 || h.Items.Count == 0)
                {
                    ts.Hauls.RemoveAt(i);
                    continue;
                }
                if (h.Day >= day || !SocietySim.CanAct(thief))
                    continue;
                NpcProfile fence = FenceFor(thief, folk, h.Items.Count * PiecePrice);
                if (fence == null)
                    continue;
                int moved = 0;
                foreach (string item in h.Items)
                {
                    if (fence.Goods.Count >= NpcInventory.MaxUnits || !thief.Goods.Remove(item))
                        continue;
                    fence.Goods.Add(item);
                    moved++;
                }
                if (moved == 0)
                    continue;
                string what = moved + " stolen goods" + (h.Kind.Length > 0 ? " (" + h.Kind + ")" : "");
                NpcLedger.Transfer(fence, thief, moved * PiecePrice, "goods bought with no questions asked");
                NpcProfileStore.AddMemory(fence, "I bought " + what + " from " + thief.Name + " cheaply and asked no questions.");
                NpcProfileStore.AddMemory(thief, "I sold the " + what + " I took to " + fence.Name + " for " + moved * PiecePrice + " gold. " + fence.Name + " asked nothing.");
                NpcSkills.Did(fence, "trade", "Quiet dealing", "buying what was stolen", NpcSkills.DayPoints, true);
                ts.Hauls.RemoveAt(i);
                NpcProfileStore.MarkDirty();
            }
        }

        static bool Hard(NpcProfile p)
        {
            return p.Occupation == "thief" || p.Occupation == "mercenary" || p.Occupation == "adventurer" || (p.Guild ?? "").Contains("Brotherhood");
        }

        /// <summary>Who would pay whom to kill whom tonight: client, killer, target - or null. Nothing is changed.</summary>
        public static NpcProfile[] Contract(List<NpcProfile> folk, System.Random rng)
        {
            foreach (NpcProfile client in folk)
            {
                if (client == null || !SocietySim.CanAct(client) || client.Protected || client.Gold < Fee)
                    continue;
                LifeState l = NpcSimStore.Life(client);
                if (l.Honesty >= 40 || l.Empathy >= 45)
                    continue;
                NpcProfile target = NpcFoePick.Among(client, folk, rng);
                if (target == null || target.Protected || target.Status != "home" || target.Occupation == "child")
                    continue;
                NpcProfile killer = null;
                foreach (NpcProfile k in folk)
                    if (k != null && k != client && k != target && SocietySim.CanAct(k) && !k.Protected && Hard(k) &&
                        NpcSimStore.Life(k).Honesty < 40 && !NpcClose.SoftBondName(k, target.Name) && (killer == null || k.Skill > killer.Skill))
                        killer = k;
                if (killer != null)
                    return new NpcProfile[] { client, killer, target };
            }
            return null;
        }

        internal static bool Killing(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            NpcProfile[] c = Contract(folk, rng);
            if (c == null)
                return false;
            NpcProfile client = c[0], killer = c[1], target = c[2];
            // Reason: a death must become a case that can be solved; when it cannot, nobody is killed.
            bool mayDie = NpcMindsConfig.Settings.AllowDeaths && NpcMystery.CanOpen(killer, target, folk);
            NpcLedger.Transfer(client, killer, Fee, "blood money");
            NpcProfileStore.AddMemory(client, "I paid " + killer.Name + " " + Fee + " gold to kill " + target.Name + ". Nobody must know.");
            List<NpcProfile> watch = Watch(folk);
            int roll = killer.Skill + rng.Next(0, 60) - target.Skill / 2 - watch.Count * 5;
            UnityEngine.Debug.Log("NPC Minds night: a hired killing in " + t.Town + " (roll " + roll + ", a death can become a case: " + mayDie + ").");
            string text;
            if (roll >= 60 && mayDie)
            {
                target.Status = "dead";
                target.StatusUntilDay = -1;
                NpcFeelings.Mourn(target, folk);
                NpcProfileStore.AddMemory(killer, client.Name + " paid me " + Fee + " gold and I killed " + target.Name + " in the night.");
                NpcMystery.FromMurder(t, killer, target, folk, rng);
                text = target.Name + " was killed in the night.";
            }
            else if (roll >= 35)
            {
                target.Status = "injured";
                target.StatusUntilDay = day + 3;
                text = target.Name + " was attacked in the night by someone with a blade and badly wounded. Nobody saw who.";
                NpcProfileStore.AddMemory(target, "Someone came at me with a blade in the night and wounded me. I did not see the face.");
                NpcFeelings.Feel(target, 0, 6, 15, 0, 0, "someone tried to kill me");
                NpcProfileStore.AddMemory(killer, client.Name + " paid me " + Fee + " gold to kill " + target.Name + ". I wounded them and got away unseen.");
                NpcWorldStore.AddEvent(t, text);
            }
            else
            {
                NpcProfile by = watch.Count > 0 ? watch[rng.Next(watch.Count)] : target;
                text = killer.Name + " was caught in the night trying to kill " + target.Name + (by != target ? " by " + by.Name + " of the night watch." : ", who fought them off.");
                CourtCase court = NpcJustice.Report(t, ts, target, killer, "attempted murder", new List<NpcProfile> { by }, day);
                if (court != null)
                    court.Evidence = Math.Max(court.Evidence, 75);
                NpcProfileStore.SetRelation(target, "enemy", killer.Name);
                NpcProfileStore.AddMemory(target, killer.Name + " tried to kill me in the night.");
                NpcProfileStore.AddMemory(killer, client.Name + " paid me " + Fee + " gold to kill " + target.Name + ". I was caught.");
                NpcProfileStore.AddMemory(client, killer.Name + " was caught trying to kill " + target.Name + ". I fear they will name me.");
                NpcFeelings.Feel(client, 0, 0, 12, 0, 0, "the one I paid was caught");
                NpcFeelings.Feel(target, 0, 10, 10, 0, 0, "someone tried to kill me");
                if (by != target)
                    NpcSkills.Did(by, "fight", "Night watch", "stopping a killer", NpcSkills.DayPoints, true);
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(t.Region, t.Town, text);
            }
            NpcSkills.Did(killer, "fight", "Knife work", "a killing for pay", NpcSkills.DayPoints, roll >= 35);
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H307", "night killing", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"client\":" + NpcHandover.Q(client.Name) + ",\"killer\":" + NpcHandover.Q(killer.Name) + ",\"target\":" + NpcHandover.Q(target.Name) + ",\"roll\":" + roll + "}");
            // #endregion
            return true;
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char ch in s ?? "")
                h = h * 31 + ch;
            // Reason: names that differ in one letter (the day) must not give neighbouring seeds - those roll alike.
            uint m = unchecked((uint)h);
            m ^= m >> 16;
            m = unchecked(m * 0x7feb352dU);
            m ^= m >> 15;
            m = unchecked(m * 0x846ca68bU);
            m ^= m >> 16;
            return (int)(m & 0x7fffffff);
        }

        /// <summary>The picture test: the night as it would go. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            TownSim ts = NpcSimStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (t == null || ts == null || folk == null || folk.Count == 0)
                return "no town";
            List<NpcProfile> able = Burglars(folk), watch = Watch(folk);
            var rng = new System.Random(NpcWorldStore.Today());
            string who = "";
            foreach (NpcProfile p in able)
                if (who.Length < 200)
                    who += (who.Length > 0 ? ", " : "") + p.Name + " (" + p.Occupation + ")";
            NpcProfile victim = able.Count > 0 ? NpcTheftPick.Victim(able[0], folk, rng) : null;
            NpcProfile fence = FenceFor(able.Count > 0 ? able[0] : null, folk, PiecePrice);
            NpcProfile[] c = Contract(folk, rng);
            int start = LivingNightCrimes.Number("startHour", -1), end = LivingNightCrimes.Number("endHour", -1);
            return "ok=" + (start >= 0 && end >= 0 && Chance(folk.Count) > 0) + " night " + start + "-" + end + " chance " + Chance(folk.Count) + "% killings " +
                   LivingNightCrimes.Number("assassinShare", -1) + "% of those, 1 in " + KillRarity + " | would break in: " + able.Count + (who.Length > 0 ? " " + who : "") +
                   " | first target: " + (victim != null ? victim.Name + " (" + victim.Gold + " gold)" : "none") +
                   " | night watch: " + watch.Count + ", catch " + (int)(CatchOdds(t, watch) * 100) + "% | fence: " + (fence != null ? fence.Name + " (" + fence.Occupation + ")" : "none - the town's traders are honest") +
                   " | hired killing: " + (c != null ? c[0].Name + " would pay " + c[1].Name + " to kill " + c[2].Name : "nobody both wants one and can pay") +
                   " | hauls waiting: " + ts.Hauls.Count + " | last night run: day " + ts.NightCrimeDay;
        }
    }
}