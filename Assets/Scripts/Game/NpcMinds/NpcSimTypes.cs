// NPC Minds - the saved shape of the living town: each person's body and character (hunger, rest, what they are
// doing and why, traits that slowly change, how practised they are at their trade, debts) and each town's purse,
// food, council, laws in force, building works, history and the festivals it chose to keep.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    [Serializable]
    public class LifeState
    {
        public string Key = "";
        public int Hunger = 20;                 // 0 fed .. 100 starving
        public int Thirst = 20;                 // 0 quenched .. 100 desperate (T2.09)
        public int Energy = 80;                 // 0 exhausted .. 100 rested
        public int Food = 2;                    // meals they keep at home
        public string Doing = "";               // what they are doing right now ("fishing", "eating at home")
        public string Why = "";                 // why ("it is their working hours", "they were hungry")
        public string Activity = "";            // schedule slot: work | tavern | temple | home | asleep | festival
        public string Place = "";               // where that slot puts them (workplace label, home name, tavern, ...)
        public int Xp;                          // practice at their trade (days worked); makes them better at it
        public int WorkDays, IdleDays;          // days in a row they found / did not find paid work
        public int Tool;                        // T4.03 - condition of their work tools 0..100 (-1 = never bought)
        // Traits 0..100, set once from who they are and changed slowly by what happens to them
        public int Courage = -1, Caution, Ambition, Generosity, Honesty, Empathy, Patience, Curiosity, Sociability, Loyalty;
        public List<string> Lessons = new List<string>();   // "day|what experience taught them"
        public int LastHourMinute = -1;
        public string TravelRegion = "";        // region of the town they are on the road to
        public int Thefts, Deeds;               // crimes they committed / brave deeds that ended well (what the town may come to call them)
        // A trip with a planned return (NpcTrips): "family" visit, "trade" trip, or "selling" (a visiting merchant here)
        public string TripKind = "", TripTown = "", TripRegion = "";
        public int TripBackDay = -1;
        public string AvoidTown = "";           // where they were robbed on the road last time
        public int TripGoods;                   // goods or wagon loads carried
        public string AdventureWith = "";       // key of the friend who set out with them (NpcBonds party)
        public int LastBondDay = -1;            // last day they shared, traded, argued or told a tale (one a day)
        public List<string> Know = new List<string>();      // know-how "kind|place|good|bad|heardGood|heardBad|day" (NpcKnowHow)
        public string Escort = "";              // key of the guard they paid to walk this trip with them ("" = none)
        public int Caravan;                     // fellow traders on the road with them this trip (NpcKnowHow.Caravan)
        public string Home = "";                // lodging when they have no house: "" | "homeless" | "inn" | "rough"
        // Reason: T4.07 - remembered reliability for future contracts (50 = unknown/average).
        public int Reliable = 50;
        // Reason: T4.09 - coin they try to keep aside (rent/food/tools come first).
        public int SaveTarget;
        // Reason: T5.01 - directional ties "otherKey|affinity|trust" (A→B independent of B→A).
        public List<string> Ties = new List<string>();
        // Reason: T5.03 - peer loans "lenderKey|owed|dueDay|missed" on the borrower.
        public List<string> Debts = new List<string>();
        // Reason: T5.04 - injury/illness "carerKey|kind|severity|until|treated|lasting" (key may contain '|').
        public string Ailment = "";
        // Reason: T5.06 - apprenticeship "mentorKey|days|trade" (key may contain '|').
        public string Mentor = "";
        // Reason: OT-B2 - project ids this person has really learned about (registry-filtered talk).
        public List<int> Places = new List<int>();
        // Reason: T3.07 - lasting value / fear / aim text; AimDay = last week a plan was born from the aim.
        public string DriveValue = "", DriveFear = "", DriveAim = "";
        public int AimDay = -1;
        // Reason: F-person-self / D18 - inspectable self-image "claim|strength|day" (slow layer).
        public List<string> SelfImage = new List<string>();
        // Reason: F-cycle-vow / CONNECT §23 - "text|dueDay|done|aboutKey" open vows that deeds keep.
        public List<string> Vows = new List<string>();
        // Reason: D21 - the skill book: named skills they really learned, the urge to learn and what they are after.
        public List<LearnedSkill> Skills = new List<LearnedSkill>();
        public int LearnUrge;                   // 0..100; when full they do one thing about it (NpcSkillUrge)
        public int LastThinkDay = -1;           // last day they thought their skills over (NpcSkillThink)
        public string WantSkill = "";           // a skill they have set their mind on learning
        public string BulliedBy = "";           // who last shook them down while they could not defend themself
        // Reason: fixes.md item 4 - how readily they trust people (0..100, -1 = not set yet); what happens to them moves it.
        public int Trust = -1;
        // Reason: item 4 - what the player really did to or for them, "day|kind|weight|what" (NpcTreatment).
        public List<string> Treated = new List<string>();
        // Reason: self-knowledge - "day|courage,caution,...,trust,reliable" as they were when first followed (NpcSelfKnow).
        public string Was = "";
        public int Slips, SlipDay = -1;         // times they said they handed over what they had not, and the last day (NpcSelfCorrect)
    }

    /// <summary>T4.07 - a lasting agreement between two parties (delivery, purchase, rent, escort).</summary>
    [Serializable]
    public class Deal
    {
        public int Id;
        public string Kind = "";                // delivery | purchase | rent | escort
        public string FromKey = "", FromName = "", ToKey = "", ToName = "";
        public string Goods = "";               // goods kind for delivery/purchase
        public int Amount;                      // units to deliver, or gold per rent/escort term
        public int Paid, Delivered;             // progress
        public int DueDay = -1;                 // deadline day
        public string PayFrom = "person";       // person | shop | purse
        public string Status = "open";          // open | partial | done | breached | refunded
        public string Terms = "";
    }

    [Serializable]
    public class CouncilMotion
    {
        public int Id;
        public string Kind = "";                // festival | guards | tax | permit | citizen
        public string Text = "";                // "Keep the day the bandits were driven off as a feast"
        public string ByKey = "", ByName = "";
        public string Target = "";              // festival name / project id / new tax
        public int Cost;
        public int Day;                         // day it was put to the council
        public int Yes, No;
        // Reason: OT-C3 - citizen petitions use submitted→…→heard; open kept for older council motions.
        public string Status = "open";          // open | submitted | reviewed | scheduled | heard | saving | passed | failed | done | deferred
        public string Why = "";                 // the event or need it answers
        public int Saved;                       // coin the council has set aside for it while "saving"
        // Reason: OT-C3 - never erase a rejection; keep stage lines + supporters for duplicates.
        public List<string> History = new List<string>();
        public List<string> Supporters = new List<string>();
    }

    [Serializable]
    public class Festival
    {
        public string Name = "";
        public string Why = "";                 // the event it remembers
        public int DayOfYear;                   // 0..359
        public int FoundedYear;
        public int LastHeldYear = -1;
        public int Cost = 30;                   // from the town purse each year
        public string Founders = "";            // "Name, Name" - those who lived it
    }

    [Serializable]
    public class Project
    {
        public int Id;
        public string Kind = "house";           // house | shop - or the town's own: monument | road | granary | townhouse
        public string OwnerKey = "", OwnerName = "";
        public string Name = "";                // "Rodyrick's smithy"
        public string Status = "permit";        // permit | building | done | stalled | refused | seized
        public int Progress;                    // 0..100
        public int Funds;                       // gold set aside for wages and materials
        public int Cost;                        // total it needs
        public List<string> Workers = new List<string>();   // keys of those working on it
        public int StartDay = -1, DoneDay = -1, LastWorkDay = -1;
        public bool Invited;                    // word went out for a builder from another town
        public int SiteX, SiteY;                // world position of the plot (Daggerfall units), 0 = not chosen yet
        public uint ModelId;                    // the building model standing there
        public int TemplateKey;                 // the town building of that model whose rooms and doors it shares (0 = not chosen)
    }

    [Serializable]
    public class Loan
    {
        public string BorrowerKey = "", BorrowerName = "";
        public string For = "";                 // what it paid for
        public int Principal, Owed, PerWeek;
        public int NextDueDay;
        public int Missed;
        public bool Closed;
    }

    /// <summary>T5.08 - a town justice case: report → charge → hearing → fine/jail/clear.</summary>
    [Serializable]
    public class CourtCase
    {
        public int Id;
        public string AccusedKey = "", AccusedName = "";
        public string AccuserKey = "", AccuserName = "";
        public string Charge = "";              // theft | assault | fraud | other
        public string Status = "reported";      // reported | charged | hearing | fined | jailed | cleared | appealed
        public int Evidence;                    // 0..100 - suspicion alone is not guilt
        public List<string> Witnesses = new List<string>();
        public int Day = -1, DueDay = -1;
        public int Fine;
        public bool Guilt;                      // set at hearing; separate from town standing
    }

    /// <summary>T5.07 - a town institution (guild, temple, council body, or shop) with members and a leader.</summary>
    [Serializable]
    public class Institution
    {
        public string Kind = "";                // guild | temple | council | shop
        public string Name = "";
        public string LeaderKey = "", LeaderName = "";
        public int Fund;
        public List<string> Members = new List<string>();
        public string Service = "";             // what they offer the town
        public string Rules = "";               // short standing rule
    }

    [Serializable]
    public class TownSim
    {
        public string Key = "", Region = "", Town = "";
        public int Purse = -1;                  // the town's coin: the market, wages it pays, taxes it takes (-1 = not set up)
        public int FoodStock = -1;              // meals in the market
        // Reason: T4.02 - renewable local pools (-1 = not seeded). Growers and gatherers draw from these.
        public int Farmland = -1, Fish = -1, Timber = -1, Stone = -1, Ore = -1, Herbs = -1;
        public int FoodPrice = 3;
        public int TaxPercent = 5;
        public int GuardFund;                   // extra watch the council pays for (days left)
        public List<string> Council = new List<string>();    // keys of the elected
        public int ElectedDay = -1, NextElectionDay = -1;
        public List<CouncilMotion> Motions = new List<CouncilMotion>();
        public List<Festival> Festivals = new List<Festival>();
        public List<Project> Projects = new List<Project>();
        public List<Loan> Loans = new List<Loan>();
        public List<Deal> Contracts = new List<Deal>();     // T4.07 open and recent agreements
        public List<string> Prices = new List<string>();    // T4.08 "kind|price" rows (bounded local prices)
        public List<string> History = new List<string>();   // "day|kind|text|names" - what the town will remember
        public int LastDay = -1;
        public int ShortDays;                   // days in a row the market ran out of food
        public string Blocked = "";             // what stops the wagons ("bandits on the road") - "" when the road is open
        public string BlockedBy = "";           // key of the one whose need (a quest) is to clear it
        public int BlockedDay = -1;             // the day the road was cut off (-1 = not known yet, older saves)
        public bool BlockedWon;                 // the bounty quest behind the blocked road was really won
        public string Wanted = "";              // "job|why" - word sent out for a newcomer of this trade
        public int Homes;                       // homes the town had before it built any (0 = not counted yet)
        public int Granary;                     // meals stored in the town granary (once it is built)
        public int LastEventDay = -1;           // last day a town event was thought up (NpcTownEvents)
        // Reason: T5.07 - guilds/temples/council/shops as institutions with leaders and funds.
        public List<Institution> Orgs = new List<Institution>();
        // Reason: T5.08 - open and recent court cases.
        public List<CourtCase> Cases = new List<CourtCase>();
        public int NextCaseId = 1;
        // Reason: T5.10 - pending gatherings "kind|day|place|guestNames;...|hostKey".
        public List<string> Gatherings = new List<string>();
        // Reason: bodies still in the streets, "day|who", and the two people sent to clear them.
        public List<string> Bodies = new List<string>();
        public string Cleaners = "";
        // Reason: fairs the council voted for, "day|name|open" until held, then "day|name|held|sellers".
        public List<string> Fairs = new List<string>();
        // Reason: T5.11 - petitions "goal|need|raised|day|giver:amt;..."
        public List<string> Petitions = new List<string>();
        // Reason: T5.12 - infrastructure "kind|condition|lastFixDay" (well|bridge|road|gate).
        public List<string> Services = new List<string>();
        // Reason: T5.15 - local custom priorities "kind|weight" and a named observance.
        public List<string> Customs = new List<string>();
        public string CustomName = "";
        // Reason: T6.03 - threat bands "id|name|members|gold|camp|born|status|defeatDay".
        public List<string> Threats = new List<string>();
        // Reason: Living World parties - the town's own adventuring company and its guild contract.
        public List<Company> Companies = new List<Company>();
        // Reason: Living World night crimes - goods taken in a break-in and not yet sold, and the last night run.
        public List<Haul> Hauls = new List<Haul>();
        public int NightCrimeDay = -1;
        public int CarryDay = -1;
        // Reason: Living World vampires and witches - the one of the blood (key), the last feeding, sightings; the last coven night.
        // Reason: Living World builder - the pieces of the player's building this town has already taken note of.
        public List<string> BuiltIds = new List<string>();
        public string VampireKey = "";
        public int VampireFedDay = -1, VampireSeen, CovenDay = -1;               // the last day the porters and couriers were hired (NpcCarry)
        // Reason: T6.08 - neighbour standing "otherTown|standing|pact|disputeDay" (-50..50).
        public List<string> Relations = new List<string>();
        // Reason: T6.09 - replacements still owed after the watch takes losses.
        public int WatchDebt;
        // Reason: T7.01 - leases "landlordKey|tenantKey|homeKey|rent|dueDay|misses|status".
        public List<string> Leases = new List<string>();
        // Reason: T7.05 - free | vassal | seat (council powers by setting).
        public string Govern = "";
        // Reason: keep-improve-66 - how far beyond the vanilla location rect new plots may stand.
        public int ExpandRings;
        // Reason: keep-improve-69 - player filed to stand; platform text for the next election.
        public int PlayerStandDay = -1;
        public string PlayerPlatform = "";
        // Reason: OT-E3 - seated player attendance; missed days leave a record, council still rules.
        public int PlayerAttendDay = -1;
        public int PlayerMissed;
        // Reason: OT-E1 - filed candidates "standDay|status|platform|>|key" (key may contain '|').
        public List<string> Candidates = new List<string>();
        // Reason: OT-B1 - authoritative settlement registry rebuilt from Projects + residents.
        public List<RegistryPlace> Registry = new List<RegistryPlace>();
        public int RegistryDay = -1;
        // Reason: OT-C1 - notices posted at the physical town hall (day|text).
        public List<string> HallNotices = new List<string>();
        // Reason: OT-F1 - autonomous conversations with participants, topic, turns, ending.
        public List<TalkChat> Chats = new List<TalkChat>();
        public int NextChatId = 1;
        public List<string> ChatShown = new List<string>();   // which chat lines the HUD already showed (not history)
        // Reason: OT-H1 - exploration leads grounded in registry places (never invented names).
        public List<string> Explores = new List<string>();
        public int NextExploreId = 1;
        // Reason: OT-H2 - investigation steps/clues for open Explore leads.
        public List<string> ExploreSteps = new List<string>();
        // Reason: CONNECT §21 - craft books "day|guild|trade|authorKey|line" preserved in town.
        public List<string> CraftBooks = new List<string>();
        // Reason: D21 - skills people wrote down for others to read; SkillDay = the last day the urge to learn ran here.
        public List<WrittenSkill> SkillBook = new List<WrittenSkill>();
        public int SkillDay = -1;
        // Reason: L14 - the last classes held at the guild hall (newest last) and how many there were in all.
        public List<HallClass> Classes = new List<HallClass>();
        public int ClassesHeld;
    }

    /// <summary>OT-F1/F2: one NPC–NPC conversation (street/home/shop/tavern/hall); public chats can be overheard.</summary>
    [Serializable]
    public class TalkChat
    {
        public int Id, Day, StartMinute, Turn, MaxTurns;
        public string Place = "", Topic = "", AKey = "", BKey = "", Status = "active";
        public bool Public = true;
        public List<string> Lines = new List<string>();
        // Reason: OT-F2 - who listened / briefly joined (keys); never through walls (place must match).
        public List<string> Listeners = new List<string>();
        public List<string> Joined = new List<string>();
    }

    /// <summary>OT-B1: one place in the town registry (house, shop, civic, road, site under construction).</summary>
    [Serializable]
    public class RegistryPlace
    {
        public int ProjectId;
        public string Kind = "", Name = "", Status = "", Purpose = "";
        public string OwnerKey = "", OwnerName = "", OperatorName = "";
        public List<string> Residents = new List<string>();
        public int SiteX, SiteY, TemplateKey;
    }

    [Serializable]
    public class SimState
    {
        public int Version = 1;
        public List<LifeState> People = new List<LifeState>();
        public List<TownSim> Towns = new List<TownSim>();
        public int NextId = 1;
        public List<LedgerEvent> Ledger = new List<LedgerEvent>();   // what really happened (NpcLedger), newest last
        public int NextEventId = 1;
        public List<string> Today = new List<string>();   // what talk already used up today (NpcDailyCap): "day|key#amount"
    }

    /// <summary>Caps how many town events one simulated day can create, so the log stays readable.</summary>
    public class EventBudget
    {
        int left;
        public EventBudget(int max) { left = max; }
        public bool Take()
        {
            if (left <= 0)
                return false;
            left--;
            return true;
        }
    }
}
