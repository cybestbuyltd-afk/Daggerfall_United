// NPC Minds - daily life of the townsfolk the player has met: jobs, income, goods, shops,
// adventures to real dungeons of the region (loot / wounds / death), courtship and marriage
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class SocietySim
    {
        const int MaxCatchUpDays = 7;

        static readonly string[] HouseJobs = { "farmer", "hunter", "cook", "fisher", "labourer", "weaver", "herbalist", "miner", "adventurer", "thief", "farmer", "cook" };

        // Reason: plain lookup tables (no nested enums) keep the DFU mod compiler happy.
        static readonly Dictionary<string, string> JobByBuilding = new Dictionary<string, string>
        {
            { "Alchemist", "alchemist" }, { "Armorer", "smith" }, { "WeaponSmith", "smith" }, { "Bank", "banker" },
            { "Bookseller", "scholar" }, { "Library", "scholar" }, { "ClothingStore", "tailor" }, { "FurnitureStore", "carpenter" },
            { "GemStore", "jeweller" }, { "GeneralStore", "merchant" }, { "PawnShop", "merchant" }, { "GuildHall", "guild member" },
            { "Temple", "priest" }, { "Tavern", "innkeeper" }, { "Palace", "courtier" },
        };

        static readonly Dictionary<string, string> WorkEvent = new Dictionary<string, string>
        {
            { "farmer", "{0} brought in a good harvest." }, { "hunter", "{0} came back from the woods with a fresh kill." },
            { "cook", "{0} cooked a feast that half the street could smell." }, { "fisher", "{0} landed a huge catch." },
            { "smith", "{0} forged a fine blade." }, { "herbalist", "{0} gathered rare herbs by the river." },
            { "miner", "{0} found a glittering vein in the hills." }, { "innkeeper", "{0} threw a lively night at the tavern." },
            { "tailor", "{0} sewed a gown for a noble lady." }, { "priest", "{0} led a crowded service." },
        };

        /// <summary>Someone who makes and sells things has some on hand: an empty stock is refilled once a day.</summary>
        public static void Restock(NpcProfile p) { NpcInventory.Restock(p); }

        public static string PickOccupation(NpcTarget t, System.Random rng)
        {
            if (t.IsGuard) return "guard";
            if (t.Role == "Child") return "child";
            string job;
            if (t.IsStaff && JobByBuilding.TryGetValue(t.BuildingType, out job))
                return job;
            if (t.Role != null && t.Role.StartsWith("Member of"))
                return "guild member";
            return HouseJobs[rng.Next(HouseJobs.Length)];
        }

        /// <summary>The job the staff of this kind of building do ("innkeeper" for a tavern), or null.</summary>
        public static string BuildingJob(string buildingType)
        {
            string job;
            return !string.IsNullOrEmpty(buildingType) && JobByBuilding.TryGetValue(buildingType, out job) ? job : null;
        }

        public static int StartingSkill(string job, System.Random rng)
        {
            if (job == "guard" || job == "adventurer") return 40 + rng.Next(0, 31);
            if (job == "hunter" || job == "smith" || job == "guild member") return 25 + rng.Next(0, 21);
            if (job == "child") return 0;
            return 5 + rng.Next(0, 26);
        }

        static int Wage(string job)
        {
            switch (job)
            {
                case "banker": case "courtier": case "jeweller": return 15;
                case "merchant": case "smith": case "alchemist": case "innkeeper": return 10;
                case "guard": case "priest": case "scholar": case "guild member": return 8;
                case "child": return 0;
                case "adventurer": case "thief": return 2;
                default: return 5;
            }
        }

        public static bool IsAbsent(NpcProfile p)
        {
            // Reason: "hiding" (fled from a threat) runs out by itself, even when the town simulation is off.
            if (p.Status == "hiding")
                return NpcProfileStore.CurrentDay() < p.StatusUntilDay;
            return p.Status == "away" || p.Status == "jailed" || p.Status == "exiled" || p.Status == "dead" ||
                   p.Status == "kidnapped" || p.Status == "with_player" || p.Status == NpcMigration.Travelling || p.Status == NpcTrips.Visiting;
        }

        public static bool CanAct(NpcProfile p)
        {
            return p.Status == "home" && p.Occupation != "child";
        }

        /// <summary>Catches the town up to today (the last 7 days in full, older ones in brief). Safe to call often.</summary>
        public static void Simulate(string region, string town)
        {
            if (string.IsNullOrEmpty(town))
                return;
            // Reason: with the town life off, a jail term or wound from a jealous scene must still end.
            if (!NpcMindsConfig.Settings.SocietySim)
            {
                ReleaseExpired(region, town);
                return;
            }
            TownState t = NpcWorldStore.Town(region, town);
            int today = NpcProfileStore.CurrentDay();
            if (t.LastLifeDay < 0)
            {
                t.LastLifeDay = today;
                NpcTownJournal.Arrive(region, town);
                NpcWorldStore.Save();
                return;
            }
            int days = Mathf.Min(MaxCatchUpDays, today - t.LastLifeDay);
            if (days <= 0)
                return;
            // Reason: only the last week is lived in full (it is costly), but the weeks before still pass - terms end,
            // wounds heal and the town's memory of the stranger fades for every day away.
            int skipped = today - t.LastLifeDay - days;
            if (skipped > 0)
            {
                ReleaseExpired(region, town);
                t.Standing -= Math.Sign(t.Standing) * Math.Min(Math.Abs(t.Standing), skipped);
            }

            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            // Reason: T8.06 - stable resident order before hourly/society steps.
            NpcDeterminism.SortFolk(folk);
            // Reason: the player's sweetheart or partner never vanishes through town drama, adventures or other romances.
            List<NpcProfile> free = folk.FindAll(x => !NpcRomance.IsBonded(x));
            var rng = NpcDeterminism.Seed(today, town);
            for (int d = days - 1; d >= 0; d--)
            {
                int day = today - d;
                NpcWorldStore.SimDay = day;
                // Reason: houses have a bed count; overcrowding and homelessness are settled before the day's life.
                int housed, homeless, freed;
                NpcHomes.Settle(t, folk, out housed, out homeless, out freed);
                // Reason: every worker needs a building or outdoor workplace before hourly life and Bio read it.
                int workBuild, workOut, workMiss;
                NpcWorkplace.Settle(t, folk, out workBuild, out workOut, out workMiss);
                // Reason: T2.03 - daily path stamps the same Activity+Place the hourly path would at this hour.
                NpcSchedule.StampNow(folk);
                var budget = new EventBudget(5);
                // Reason: F-day-ambition — Ambition*2+Skill claims EventBudget before list-first folk.
                List<NpcProfile> dayRank = NpcDayAmbitionPick.Rank(folk);
                for (int di = 0; di < dayRank.Count; di++)
                    StepResident(dayRank[di], t, folk, day, rng, budget);
                for (int di = 0; di < folk.Count; di++)
                {
                    NpcProfile p = folk[di];
                    if (p == null || dayRank.Contains(p))
                        continue;
                    StepResident(p, t, folk, day, rng, budget);
                }
                WorldEvents.Neighbours(t, free, rng, budget);
                Courtship(t, free, rng, budget);
                SocietyDrama.Day(t, free, day, rng, budget);
                NpcCrisis.Day(t, free, day, rng);
                NpcRomance.Day(t, folk, day, rng);
                NpcCaptives.Day(t, folk, day, rng);
                NpcLife.Day(t, folk, day, rng, budget);
                NpcFeelings.Day(t, folk, day, rng, budget);
                NpcWitness.Day(t, folk, day, rng);
                NpcGuildLife.Day(t, free, day, rng);
                // Reason: CONNECT §21 - free guild members get bounded craft drills (not quests alone).
                NpcGuildTrain.Day(t, free, day, rng);
                NpcCraftBook.Day(t, free, day, rng); NpcSkillUrge.Day(t, free, day, rng);
                NpcNeeds.Day(t, free, day, rng);
                NpcFamily.Day(t, folk, day, rng, budget);
                // Reason: T5.04/T5.05 - wounds progress; illness spreads by shared place; then economy sees WorkFactor.
                NpcAilment.Day(t, folk, day, rng);
                NpcContagion.Day(t, folk, day, rng);
                NpcApprentice.Day(t, folk, day, rng);
                NpcEconomy.Day(t, folk, day, rng);
                NpcBonds.Day(t, free, day, rng, budget);
                // Reason: OT-A3 - household meals/care/greetings after general bonds (offscreen + player town).
                NpcFamilyLife.Day(t, folk, day, rng);
                // Reason: CONNECT education - household kin + temple/guild teach children bounded lessons.
                NpcChildLearn.Day(t, folk, day, rng);
                NpcChildInst.Day(t, folk, day, rng);
                NpcTownEvents.Day(t, free, day, rng);
                // Reason: T3.05 - routine memories fade weekly; lasting facts stay.
                NpcMemoryFade.Day(folk, day);
                // Reason: T3.07 - high ambition turns a lasting aim into a real plan over weeks.
                NpcAmbition.Day(t, folk, day, rng);
                // Reason: people slowly forget; the player's town standing drifts back toward neutral.
                t.Standing -= Math.Sign(t.Standing);
            }
            NpcWorldStore.SimDay = -1;
            t.LastLifeDay = today;
            NpcTownJournal.Announce(t, days);
            NpcProfileStore.MarkDirty(); // Reason: Day ends often; Save dumped Profiles mid catch-up/chord.
            NpcWorldStore.MarkDirty();
        }

        static void ReleaseExpired(string region, string town)
        {
            int today = NpcProfileStore.CurrentDay();
            bool changed = false;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
                if (p.StatusUntilDay >= 0 && today >= p.StatusUntilDay && (p.Status == "jailed" || p.Status == "injured" || p.Status == "hiding" || p.Status == "away"))
                {
                    if (p.Status == "injured")
                        NpcAilment.Recover(p, NpcWorldStore.Town(region, town));
                    else
                    {
                        p.Status = "home";
                        p.StatusUntilDay = -1;
                        p.AwayPlace = "";
                    }
                    changed = true;
                }
            if (changed)
                NpcProfileStore.MarkDirty();
        }

        /// <summary>F-step-remote: craft, work-event pay, stall open, expedition — SocietyDay calls this too.</summary>
        public static void StepResident(NpcProfile p, TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            if (!EndTerm(p, t, folk, day, rng, budget) || !CanAct(p))
                return;

            // Work, income, living costs - with the economy on, NpcEconomy pays wages from the town purse instead.
            if (!NpcEconomy.On)
            {
                // Reason: legacy wage/living with no purse - both are D10 boundaries so books stay auditable.
                int wage = Wage(p.Occupation);
                if (wage > 0)
                    NpcLedger.BoundaryGain(p, wage, "work", "daily wage");
                NpcLedger.BoundarySpend(p, 3, "living costs", "daily keep");
            }
            NpcInventory.CraftDay(p, rng);
            string workText;
            if (WorkEvent.TryGetValue(p.Occupation, out workText) && rng.NextDouble() < 0.06 && budget.Take())
            {
                string text = string.Format(workText, p.Name);
                NpcWorldStore.AddEvent(t, text);
                // Reason: a good day's work the town talks of really pays - it is not only words.
                int want = 10 + rng.Next(21);
                int earned = NpcEconomy.On
                    ? NpcEconomy.Pay(p.Region, p.Town, want)
                    : want;
                if (NpcEconomy.On && earned > 0)
                {
                    // Reason: Pay() already deducted from the purse; credit the person and log the closed transfer.
                    p.Gold += earned;
                    int tid = NpcLedger.Record("transfer", "completed", "", "town purse", p.Region, p.Town,
                                              "work event pay", "paid " + earned + " gold to " + p.Name, 0);
                    NpcLedger.SetTarget(tid, p);
                }
                else if (earned > 0)
                    NpcLedger.BoundaryGain(p, earned, "work", "work event pay");
                NpcProfileStore.AddMemory(p, "My work: " + text + " It earned me " + earned + " gold.");
            }

            // Open a shop / stall once they can afford it
            if (!p.HasShop && p.Gold >= 400 && p.Goods.Count >= 3 && budget.Take())
            {
                p.HasShop = true;
                // Reason: F-sim-stall — SocietySim used abstract shop-setup sink; pay living builders.
                NpcCareer.PayStallSetup(p, folk);
                p.ShopName = p.Name + "'s stall";
                NpcBusiness.Opened(p);
                string text = p.Name + " opened " + p.ShopName + " and sells " + GoodsWord(p) + ".";
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(p.Region, p.Town, text);
                NpcProfileStore.AddMemory(p, "I opened my own stall at last.");
            }
            // Reason: T4.06 - shop day (takings/hire/wages) runs once inside NpcEconomy.Day, not here.

            // Reason: T6.05 - expeditions pack supplies, take companions, and resolve with verified loot.
            TownSim tsGo = NpcSimStore.Town(t.Region, t.Town);
            NpcExpedition.TryStart(p, t, tsGo, folk, NpcWorldStore.Today(), rng, budget);
        }

        /// <summary>An adventure, jail term, wound or hiding whose day has come ends; false for the dead, exiled or companion.</summary>
        // Reason: shared with NpcWorldSim - towns the player was away from kept their adventurers "away" for good.
        public static bool EndTerm(NpcProfile p, TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            if (p.Status == "dead" || p.Status == "exiled" || p.Key == NpcWorldStore.World.CompanionKey)
                return false;
            if (p.StatusUntilDay < 0 || day < p.StatusUntilDay)
                return NpcExpedition.Strayed(p, t);
            if (p.Status == "away") { if (!NpcAgentTick.OnErrand(p, day)) NpcExpedition.Resolve(p, t, folk, rng, budget); }
            else if (p.Status == "jailed") SetHome(p, t, p.Name + " was released from the town jail.", budget);
            else if (p.Status == "injured") NpcAilment.Recover(p, t);
            else if (p.Status == "hiding") SetHome(p, t, p.Name + " came out of hiding.", null);
            return true;
        }

        public static void SetHome(NpcProfile p, TownState t, string text, EventBudget budget)
        {
            p.Status = "home";
            p.StatusUntilDay = -1;
            p.AwayPlace = "";
            if (string.IsNullOrEmpty(text))
                return;
            NpcProfileStore.AddMemory(p, text);
            if (budget == null || budget.Take())
                NpcWorldStore.AddEvent(t, text);
            else
                NpcWorldStore.Record(t, text);
        }

        /// <summary>Sweethearts may marry and move in together; singles may start courting.</summary>
        static void Courtship(TownState t, List<NpcProfile> folk, System.Random rng, EventBudget budget)
        {
            foreach (NpcProfile a in folk)
            {
                if (!CanAct(a))
                    continue;
                // Reason: a widow(er) stays "married" to the dead forever otherwise; after mourning they may love again.
                if (!string.IsNullOrEmpty(a.Spouse))
                {
                    NpcProfile late = NpcProfileStore.FindByName(a.Region, a.Town, a.Spouse);
                    if (late == null || late.Status != "dead" || rng.NextDouble() >= 0.01)
                        continue;
                    a.Relations.RemoveAll(r => r.StartsWith("spouse: ", StringComparison.OrdinalIgnoreCase));
                    NpcProfileStore.SetRelation(a, "late spouse", a.Spouse);
                    NpcProfileStore.AddMemory(a, "I have mourned " + a.Spouse + " long enough; my heart is open again.");
                    a.Spouse = "";
                    continue;
                }
                string sweet = RelationTo(a, "sweetheart");
                if (sweet != null)
                {
                    NpcProfile gone = NpcProfileStore.FindByName(a.Region, a.Town, sweet);
                    if (gone != null && gone.Status == "dead")
                    {
                        a.Relations.RemoveAll(r => r.StartsWith("sweetheart: ", StringComparison.OrdinalIgnoreCase));
                        continue;
                    }
                }
                if (sweet != null)
                {
                    NpcProfile b = folk.Find(o => o.Name == sweet);
                    // Reason: F-marry-ties — wed odds follow TiesRich, not a flat 5%.
                    if (b != null && CanAct(b) && string.IsNullOrEmpty(b.Spouse) && RelationTo(b, "sweetheart") == a.Name &&
                        rng.NextDouble() < MarryChance(a, b) && budget.Take())
                        Wed(a, b, t);
                    continue;
                }
                if (rng.NextDouble() < 0.02 && budget.Take())
                {
                    // Reason: F-court-ties — court who they already respect/trust, not a random stranger.
                    NpcProfile b = PickSweetheart(a, folk);
                    if (b == null)
                        continue;
                    BeginCourt(a, b, t);
                }
            }
        }

        /// <summary>F-marry-ties: sweethearts wed more often when mutual BallotLean is high.</summary>
        public static double MarryChance(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null) return 0;
            int lean = NpcTiesRich.BallotLean(a, b) + NpcTiesRich.BallotLean(b, a);
            double c = 0.02 + lean / 400.0;
            if (c > 0.35) c = 0.35;
            return c < 0.01 ? 0.01 : c;
        }

        /// <summary>F-sweet-ties: sweethearts deepen TiesRich (heal + Courtship).</summary>
        public static void BeginCourt(NpcProfile a, NpcProfile b, TownState t)
        {
            if (a == null || b == null || t == null)
                return;
            NpcProfileStore.SetRelation(a, "sweetheart", b.Name);
            NpcProfileStore.SetRelation(b, "sweetheart", a.Name);
            // Reason: F-sweet-ties — courting is a real bond, not Relations labels alone.
            NpcTiesRich.Shift(a, b, 12, 10, 5, 0, 10, 5, "courting");
            NpcTiesRich.Shift(b, a, 12, 10, 5, 0, 10, 5, "courting");
            string text = a.Name + " has been courting " + b.Name + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcProfileStore.AddMemory(a, text);
            NpcProfileStore.AddMemory(b, text);
        }

        /// <summary>F-court-ties: best mutual BallotLean among free singles (heal + Courtship).</summary>
        public static NpcProfile PickSweetheart(NpcProfile a, List<NpcProfile> folk)
        {
            if (a == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = 7; // Reason: floor so zero-tie strangers do not pair.
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile b = folk[i];
                if (b == null || b == a || !CanAct(b) || !string.IsNullOrEmpty(b.Spouse) ||
                    RelationTo(b, "sweetheart") != null)
                    continue;
                int s = NpcTiesRich.BallotLean(a, b) + NpcTiesRich.BallotLean(b, a);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>F-spouse-remote: remotes run the same courtship day as the player town.</summary>
        public static void CourtDay(TownState t, List<NpcProfile> folk, System.Random rng, EventBudget budget)
        {
            Courtship(t, folk, rng, budget);
        }

        /// <summary>Marry two CanAct singles and share a home (Courtship + HealMarry).</summary>
        public static void Wed(NpcProfile a, NpcProfile b, TownState t)
        {
            if (a == null || b == null || t == null)
                return;
            a.Spouse = b.Name;
            b.Spouse = a.Name;
            NpcProfileStore.SetRelation(a, "spouse", b.Name);
            NpcProfileStore.SetRelation(b, "spouse", a.Name);
            b.Home = a.Home;
            if (a.HomeKey != 0)
            {
                b.HomeKey = a.HomeKey;
                b.HomeName = a.HomeName;
            }
            int pooled = a.Gold + b.Gold;
            a.Gold = pooled / 2;
            b.Gold = pooled - a.Gold;
            string text = a.Name + " and " + b.Name + " were married and now share a home.";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(a.Region, a.Town, text);
            NpcProfileStore.AddMemory(a, "I married " + b.Name + ".");
            NpcProfileStore.AddMemory(b, "I married " + a.Name + ".");
            // Reason: F-wed-ties — marriage deepens rich ties, not only Relations spouse labels.
            NpcTiesRich.Shift(a, b, 20, 15, 10, 0, 25, 20, "we married");
            NpcTiesRich.Shift(b, a, 20, 15, 10, 0, 25, 20, "we married");
            // Reason: T5.10 - a wedding gathering with kin/friends follows the marriage.
            List<NpcProfile> folk = NpcProfileStore.AllInTown(a.Region, a.Town);
            NpcGathering.OnWedding(t, NpcSimStore.Town(t.Region, t.Town), a, b, folk, NpcWorldStore.Today());
        }

        /// <summary>Name this person has the given relation with ("sweetheart", "rival"...), or null.</summary>
        public static string RelationTo(NpcProfile p, string kind)
        {
            string prefix = kind + ": ";
            foreach (string r in p.Relations)
            {
                if (r.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return r.Substring(prefix.Length);
            }
            return null;
        }

        public static void TellFamily(NpcProfile p, List<NpcProfile> folk, string memory)
        {
            foreach (NpcProfile o in folk)
            {
                if (o == p || o.Status == "dead")
                    continue;
                // Reason: F-tell-close — all friend/sweet rows, not RelationTo first only.
                if (NpcClose.Is(o, p))
                    NpcProfileStore.AddMemory(o, memory);
            }
        }

        public static string GoodsWord(NpcProfile p)
        {
            string kinds = NpcInventory.JobKinds(p.Occupation);
            if (string.IsNullOrEmpty(kinds))
                kinds = "loot";
            // Reason: the words must name what the goods really are - "creature" stock is venom, blood and scales, never pelts or meat.
            return kinds.Replace("|", ", ").Replace("plant", "herbs").Replace("creature", "creature parts (venom, blood, scales)")
                        .Replace("religious", "holy items").Replace("loot", "adventure loot");
        }

        public static string RandomDungeon(System.Random rng)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null)
                return null;
            DFRegion region = gps.CurrentRegion;
            if (region.MapTable == null || region.MapNames == null)
                return null;
            var names = new List<string>();
            int count = Mathf.Min(region.MapTable.Length, region.MapNames.Length);
            for (int i = 0; i < count; i++)
            {
                DFRegion.LocationTypes type = region.MapTable[i].LocationType;
                if (type == DFRegion.LocationTypes.DungeonLabyrinth || type == DFRegion.LocationTypes.DungeonKeep ||
                    type == DFRegion.LocationTypes.DungeonRuin)
                    names.Add(region.MapNames[i]);
            }
            return names.Count == 0 ? null : names[rng.Next(names.Count)];
        }

        /// <summary>A few dungeon names of the current region, for NPC talk - the real nearest ones when known.</summary>
        public static List<string> NearbyDungeons(int count)
        {
            List<string> nearest = NpcWorldPlaces.NearestDungeonNames(count);
            if (nearest.Count > 0)
                return nearest;
            var rng = new System.Random(NpcProfileStore.CurrentDay());
            var result = new List<string>();
            for (int i = 0; i < count * 3 && result.Count < count; i++)
            {
                string d = RandomDungeon(rng);
                if (d != null && !result.Contains(d))
                    result.Add(d);
            }
            return result;
        }
    }
}
