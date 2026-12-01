// NPC Minds - people come and go between real towns. Someone with no work for days, going hungry, or restless by
// nature may pack up for one of the real towns nearby (never an invented one); they are on the road for a few days
// and then live there - the same person, with their memories, character and habits, now "from" their old town.
// Towns that prosper, or have building works nobody can do, draw newcomers from those towns: real people with a
// home, a trade and a reason for coming. Anyone tied down (a spouse, a plan, a debt, a council seat, works) stays.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcMigration
    {
        public const string Travelling = "travelling";
        const int LeaveIdleDays = 6, LeaveHunger = 80;

        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            NpcPublicWorks.CountHomes(ts, folk.Count);
            MaybeLeave(t, ts, folk, day, rng);
            MaybeArrive(t, ts, folk, day, rng);
        }

        static void MaybeLeave(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-migrate-leaver — urgent leavers roll first; list order used to burn the one-a-day leave.
            List<NpcProfile> ranked = NpcMigrateLeaverPick.Rank(folk, ts);
            for (int i = 0; i < ranked.Count; i++)
            {
                NpcProfile p = ranked[i];
                LifeState l = NpcSimStore.Life(p);
                bool refugee = NpcProperty.RoadBlocked(ts) || ts.ShortDays >= 3 ||
                               (ts.History != null && ts.History.Count > 0 && ts.History[ts.History.Count - 1].Contains("fire"));
                string why = refugee ? "they flee danger in " + t.Town
                           : l.IdleDays >= LeaveIdleDays ? "there is no work for them in " + t.Town
                           : l.Hunger >= LeaveHunger ? "they go hungry in " + t.Town
                           : p.Fear >= 70 ? "they are afraid to stay in " + t.Town
                           : Homeless(p) ? "they have no roof in " + t.Town
                           : l.Curiosity >= 75 && rng.NextDouble() < 0.1 ? "they want to see more of the world" : "";
                if (why.Length == 0)
                    continue;
                // Reason: loyal, cautious people endure hard times at home; restless, curious ones go; refugees leave sooner.
                double chance = (refugee ? 0.08 : 0.02) + (l.Curiosity + l.Ambition - l.Loyalty - l.Caution / 2) / 2000.0;
                if (rng.NextDouble() > chance)
                    continue;
                List<NpcWorldMap.Town> towns = NpcWorldMap.Near(t.Region, t.Town, 6);
                if (towns.Count == 0)
                    return;
                NpcWorldMap.Town dest = PickDest(t, p, towns, why, rng);
                if (dest == null)
                    continue;
                Go(p, t, dest, why, day, folk);
                if (refugee)
                    p.CameFor = "refugee from " + t.Town;
                return;
            }
        }

        static bool Homeless(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            return l != null && (l.Home == "homeless" || l.Home == "rough");
        }

        /// <summary>T6.06 - choose by safety, work, housing capacity, or family origin - not a blind roll.</summary>
        static NpcWorldMap.Town PickDest(TownState from, NpcProfile p, List<NpcWorldMap.Town> towns, string why, System.Random rng)
        {
            NpcWorldMap.Town best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < towns.Count; i++)
            {
                NpcWorldMap.Town cand = towns[i];
                int score = DestScore(p, cand, why, rng != null ? rng.Next(3) : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }
            return best;
        }

        /// <summary>F-migrate-ties: score a destination (heal + PickDest); TiesRich tips toward known folk.</summary>
        public static int DestScore(NpcProfile p, NpcWorldMap.Town cand, string why, int jitter)
        {
            if (p == null || cand == null)
                return int.MinValue / 4;
            TownSim ts = NpcSimStore.Town(cand.Region, cand.Name);
            List<NpcProfile> destFolk = NpcProfileStore.AllInTown(cand.Region, cand.Name);
            int folkN = destFolk != null ? destFolk.Count : 0;
            int score = 10 - cand.Distance / 4;
            if (ts != null)
            {
                if (!NpcProperty.RoadBlocked(ts) && ts.ShortDays == 0)
                    score += 8;
                if (ts.Purse > 40 * Mathf.Max(1, folkN))
                    score += 6;
                if (folkN < NpcPublicWorks.Capacity(ts))
                    score += 5;
                if (ts.FoodStock > folkN)
                    score += 3;
            }
            if (!string.IsNullOrEmpty(p.Origin) && (p.Origin == cand.Name || p.Origin.StartsWith(cand.Name + " ")))
                score += 12;
            if (why != null && why.Contains("work") && ts != null && ts.Wanted.Length > 0)
                score += 7;
            if (why != null && why.Contains("hungry") && ts != null && ts.FoodStock > folkN * 2)
                score += 6;
            if (why != null && why.Contains("flee") && ts != null && !NpcProperty.RoadBlocked(ts))
                score += 10;
            // Reason: F-migrate-ties — people follow trust/respect to towns where they already know someone.
            int tieTip = 0;
            if (destFolk != null)
            {
                for (int j = 0; j < destFolk.Count; j++)
                {
                    NpcProfile o = destFolk[j];
                    if (o == null || o.Key == p.Key) continue;
                    int lean = NpcTiesRich.BallotLean(p, o);
                    if (lean > tieTip) tieTip = lean;
                }
            }
            score += Mathf.Min(18, tieTip);
            score += jitter;
            return score;
        }

        /// <summary>They set off for a real town; they arrive and settle there when the road is behind them.</summary>
        public static void Go(NpcProfile p, TownState t, NpcWorldMap.Town to, string why, int day, List<NpcProfile> folk)
        {
            LifeState l = NpcSimStore.Life(p);
            string label = NpcWorldMap.Label(to, t.Region);
            p.Status = Travelling;
            p.AwayPlace = to.Name;
            l.TravelRegion = to.Region;
            p.StatusUntilDay = day + Mathf.Clamp(to.Distance / 3, 1, 10);
            NpcEconomy.Doing(l, "on the road to " + label, why);
            NpcProfileStore.AddMemory(p, "I left " + t.Town + " for " + label + " because " + why + ".");
            SocietySim.TellFamily(p, folk, p.Name + " left " + t.Town + " for " + label + ".");
            NpcWorldStore.AddEvent(t, p.Name + " packed up and left for " + label + " - " + why + ".");
            NpcSimStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H106", "migrant leaves", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"to\":" + NpcHandover.Q(label) + ",\"why\":" + NpcHandover.Q(why) + ",\"days\":" + (p.StatusUntilDay - day) + "}");
            // #endregion
        }

        /// <summary>Nothing keeps them here (for tests and callers outside the daily roll).</summary>
        public static bool CanLeave(NpcProfile p, TownSim ts)
        {
            return SocietySim.CanAct(p) && !p.Protected && !NpcRomance.IsBonded(p) && Free(p, ts) && !p.Key.Contains("|visitor|");
        }

        /// <summary>Nothing keeps them here: no spouse, plan, crew deed, debt, council seat or works of their own.</summary>
        static bool Free(NpcProfile p, TownSim ts)
        {
            return string.IsNullOrEmpty(p.Spouse) && NpcPlan.Of(p.Key) == null && !NpcNeeds.Has(p) &&
                   !NpcHabits.State.OwnDeeds.Exists(d => d.OwnerKey == p.Key || d.Allies.Contains(p.Key)) &&
                   !ts.Council.Contains(p.Key) && !ts.Loans.Exists(x => x.BorrowerKey == p.Key && !x.Closed) &&
                   !ts.Projects.Exists(x => x.OwnerKey == p.Key && (x.Status == "permit" || x.Status == "building")) &&
                   // Reason: Wilderwell Alabyrick house stalled at 86% after sole builder Gwynorya left for Tamway.
                   !TiedToWorks(p, ts) &&
                   p.Key != NpcWorldStore.World.CompanionKey;
        }

        /// <summary>Hands already on a build, or the last builder-trade when a half-built roof needs them, stay put.</summary>
        static bool TiedToWorks(NpcProfile p, TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return false;
            if (ts.Projects.Exists(x => x != null && x.Status == "building" && x.Workers != null && x.Workers.Contains(p.Key)))
                return true;
            if (!IsBuilderTrade(p.Occupation))
                return false;
            bool needsHands = ts.Projects.Exists(x => x != null && x.Status == "building" && x.Progress < 100 &&
                (x.Progress >= 50 || (x.Workers != null && x.Workers.Count == 0)));
            if (!needsHands)
                return false;
            foreach (NpcProfile other in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (other != null && other.Key != p.Key && SocietySim.CanAct(other) && IsBuilderTrade(other.Occupation))
                    return false;
            return true;
        }

        static bool IsBuilderTrade(string occ)
        {
            return occ == "carpenter" || occ == "labourer" || occ == "builder" || occ == "miner";
        }

        /// <summary>Every day, for all towns: those on the road arrive and settle where they went.</summary>
        public static void Travel()
        {
            int day = NpcProfileStore.CurrentDay();
            var arrived = new List<NpcProfile>();
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p.Status == Travelling && p.StatusUntilDay >= 0 && day >= p.StatusUntilDay)
                    arrived.Add(p);
            foreach (NpcProfile p in arrived)
                Settle(p, day);
        }

        static void Settle(NpcProfile p, int day)
        {
            string from = p.Town, to = p.AwayPlace;
            LifeState travel = NpcSimStore.Life(p);
            string region = string.IsNullOrEmpty(travel.TravelRegion) ? p.Region : travel.TravelRegion;
            if (region != p.Region)
                from += " in " + p.Region;
            Rekey(p, region + "|" + to + "|moved|" + p.Name);
            p.Region = region;
            travel.TravelRegion = "";
            p.Town = to;
            p.Origin = from;
            p.CameFor = "a new life";
            NpcNames.RefreshBio(p);
            p.ArrivedDay = day;
            p.Status = "home";
            p.StatusUntilDay = -1;
            p.AwayPlace = "";
            p.HomeKey = 0;
            p.HomeName = "";
            NpcWorkplace.Clear(p);
            p.HasShop = false;
            p.ShopName = "";
            NpcRomance.EnsureHome(p);
            NpcWorkplace.Ensure(p);
            LifeState l = NpcSimStore.Life(p);
            l.IdleDays = 0;
            NpcEconomy.Doing(l, "settling in to " + to, "they just arrived from " + from);
            NpcProfileStore.AddMemory(p, "I arrived in " + to + " from " + from + " to start again.");
            TownState destTown = NpcWorldStore.Town(p.Region, to);
            TownSim destSim = NpcSimStore.Town(p.Region, to);
            // Reason: T7.09 - travellers who arrive also get a roof and take up their trade, not only a change of town.
            NpcNewcomer.Place(destTown, destSim, p, NpcProfileStore.AllInTown(p.Region, to), day);
            NpcWorldStore.AddEvent(destTown, p.Name + " arrived from " + from + " to live here.");
            NpcProfileStore.MarkDirty(); // Reason: arrival during catch-up must not dump Profiles mid-tick.
            NpcSimStore.MarkDirty();
        }

        /// <summary>A moved person gets the key of their new town (so the old town's street folk are never them);
        /// their character, body state and habits move with them.</summary>
        public static void Rekey(NpcProfile p, string key)
        {
            if (NpcProfileStore.FindByKey(key) != null)
                key += "|" + NpcProfileStore.CurrentDay();
            NpcSimStore.Life(p);
            string old = p.Key;
            p.Key = key;
            NpcKeyMove.Move(p, old, key, "they moved away from " + p.Town);
        }

        /// <summary>Word goes out that the town needs someone of this trade; one may come within days.</summary>
        public static void Invite(TownState t, TownSim ts, string job, string why)
        {
            // Reason: one call slot per town - a rumour must not wipe the call for works that stand idle,
            // or that project waits forever and its builder never comes.
            if (ts.Wanted.Contains("|work on ") && !why.StartsWith("work on "))
                return;
            ts.Wanted = job + "|" + why;
            NpcWorldStore.AddEvent(t, "Word went out that " + t.Town + " needs " + NpcWords.A(job) + " (" + why + ").");
        }

        /// <summary>A newcomer from a real nearby town: invited for a job, or drawn by a prospering town.</summary>
        static void MaybeArrive(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            string job = "", why = "";
            bool fromWanted = false;
            // Reason: half-built works with emptied hands (Midtown Peristyr 90%) need the invitee soon, not 0.3/day.
            float arriveOdds = ts.Wanted.Contains("|work on ") ? 0.7f : 0.3f;
            // Reason: F-wanted-guard - Gothgate/Rippath stayed Wanted=guard at 0.3/day with empty Near pools.
            if (ts.Wanted.StartsWith("guard|"))
                arriveOdds = 0.9f;
            // Reason: Wilderwell sat Invited+Wanted for days with Progress 86% and zero workers - force the hands in.
            if (ts.Wanted.Contains("|work on ") && ts.Projects != null)
            {
                foreach (Project pr in ts.Projects)
                {
                    if (pr == null || pr.Status != "building" || pr.Progress >= 100)
                        continue;
                    if (pr.Workers != null && pr.Workers.Count > 0)
                        continue;
                    int idle = day - Mathf.Max(pr.LastWorkDay, pr.StartDay);
                    if (pr.Progress >= 50 && idle >= 2)
                    {
                        arriveOdds = 1f;
                        break;
                    }
                }
            }
            if (ts.Wanted.Length > 0 && rng.NextDouble() < arriveOdds)
            {
                string[] w = ts.Wanted.Split('|');
                job = w[0];
                why = w.Length > 1 ? w[1] : "";
                fromWanted = true;
            }
            else if (ts.Purse > 60 * Mathf.Max(1, folk.Count) && ts.FoodStock > folk.Count * 2 && rng.NextDouble() < 0.02)
            {
                string[] trades = { "labourer", "cook", "smith", "weaver", "merchant", "farmer", "herbalist", "guard" };
                job = trades[rng.Next(trades.Length)];
                why = t.Town + " is doing well";
            }
            if (job.Length == 0)
                return;
            // Reason: invited builders for idle works must arrive even at capacity - else houses never finish to make room.
            bool forWorks = why.StartsWith("work on ");
            if (!forWorks && folk.Count >= NpcPublicWorks.Capacity(ts))
            {
                // Reason: F-wanted-guard - abroad guard cannot seat at capacity; Gothway Wanted=guard stuck forever.
                if (fromWanted && job == "guard")
                    ts.Wanted = "";
                return;
            }
            List<NpcWorldMap.Town> towns = NpcWorldMap.Near(t.Region, t.Town, 6);
            if (towns.Count == 0)
                return;
            string from = NpcWorldMap.Label(towns[rng.Next(towns.Count)], t.Region);
            bool woman = rng.Next(2) == 0;
            string name = NpcNames.Fresh(woman, rng);
            var target = new NpcTarget
            {
                Key = t.Region + "|" + t.Town + "|moved|" + name, Name = name, Race = "Breton", Gender = woman ? "Female" : "Male",
                Role = "Commoner", Place = t.Town, Town = t.Town, Region = t.Region,
            };
            // Reason: clearing Wanted before a failed name slot lost builder invites forever (Newtower stall at 0%).
            if (NpcProfileStore.FindByKey(target.Key) != null)
                return;
            if (fromWanted)
                ts.Wanted = "";
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            p.Occupation = job;
            // Reason: the new profile's bio was written for a random trade - it must name the job they came for.
            NpcNames.RefreshBio(p);
            p.Skill = Mathf.Max(p.Skill, 35);
            p.Status = "home";
            p.Origin = from;
            p.CameFor = why;
            p.ArrivedDay = day;
            // Reason: they bring their savings with them - coin from outside, like the food wagons.
            p.Gold = 20 + rng.Next(40);
            NpcRomance.EnsureHome(p);
            NpcSimStore.Life(p).Xp = 20;
            NpcProfileStore.AddMemory(p, "I came to " + t.Town + " from " + from + " as " + NpcWords.A(job) + " - " + why + ".");
            folk.Add(p);
            // Reason: a builder sent for to finish one project went to whatever works were first in the list.
            Project asked = ts.Projects.Find(x => x.Status == "building" && why == "work on " + x.Name + " for " + x.OwnerName);
            if (asked != null && !asked.Workers.Contains(p.Key))
            {
                asked.Workers.Add(p.Key);
                NpcProfileStore.AddMemory(p, "I was sent for to work on " + asked.Name + " for " + asked.OwnerName + ".");
            }
            // Reason: T7.09 - recruit means a roof and the agreed role, not only a name on the roll.
            NpcNewcomer.Place(t, ts, p, folk, day);
            string text = name + ", " + NpcWords.A(job) + " from " + from + ", came to live in " + t.Town + " (" + why + ").";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            // #region agent log
            NpcHandover.Dbg("H106", "newcomer", "{\"who\":" + NpcHandover.Q(name) + ",\"from\":" + NpcHandover.Q(from) + ",\"job\":" + NpcHandover.Q(job) + ",\"project\":" + NpcHandover.Q(asked != null ? asked.Name : "") + "}");
            // #endregion
        }

        /// <summary>T6.06: a refugee flees a blocked/short town toward a safer scored destination.</summary>
        public static string TestRefugee(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "no town";
            NpcProfile p = null;
            foreach (NpcProfile x in folk)
                if (CanLeave(x, ts) && SocietySim.CanAct(x))
                { p = x; break; }
            if (p == null)
                return "no free migrant";
            ts.ShortDays = 4;
            ts.Blocked = "bandits on the test road";
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 6);
            if (near.Count == 0)
                return "no nearby town";
            var rng = new System.Random(day * 19 + p.Key.GetHashCode());
            NpcWorldMap.Town dest = PickDest(t, p, near, "they flee danger in " + t.Town, rng);
            if (dest == null)
                return "no dest";
            string fromTown = p.Town;
            Go(p, t, dest, "they flee danger in " + t.Town, day, folk);
            p.CameFor = "refugee from " + fromTown;
            bool ok = p.Status == Travelling && p.CameFor.StartsWith("refugee") && dest.Name == p.AwayPlace;
            ts.Blocked = "";
            ts.ShortDays = 0;
            NpcHandover.Dbg("H230", "refugee test", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"from\":" + NpcHandover.Q(fromTown) + ",\"to\":" + NpcHandover.Q(dest.Name) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "who=" + p.Name + " to=" + dest.Name + " status=" + p.Status + " ok=" + ok;
        }
    }
}
