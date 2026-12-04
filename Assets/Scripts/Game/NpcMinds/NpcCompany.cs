// NPC Minds - adventuring companies (Living World: Adventuring Parties).
// The town's own adventurers, mercenaries and guild fighters band together as a named company. The company takes
// a contract from the guild job board, and its members really leave for the place: each one's trip is settled by
// the expedition rules everyone else lives by (loot, wounds, death). When they are back the contract is won if
// most came home unhurt; the guild pays those who did, the board is marked, and the town keeps the company's
// record. A company that loses people takes on new ones, or breaks up when nobody is left to join.
using System;
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class Company
    {
        public string Name = "";
        public List<string> Members = new List<string>();   // keys
        public string JobId = "", Guild = "", Objective = "", Place = "";
        public int BackDay = -1;                // the day the members are due home (-1 = no contract)
        public int RestUntil = -1;              // no new contract before this day
        public int Won, Lost, Formed = -1;
    }

    public static class NpcCompany
    {
        // Reason: Rest - each trip also brings its own loot into town; a contract every fortnight keeps that in measure.
        const int Size = 4, Least = 2, Rest = 10, Pay = 20, Meals = 2;
        const string Site = "the assigned site";

        /// <summary>One town day: the company forms, fills its ranks, takes a contract or settles one.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Companies.Count == 0)
            {
                Form(t, ts, folk, day);
                return;
            }
            Company c = ts.Companies[0];
            if (c.BackDay >= 0)
            {
                Settle(t, c, folk, day);
                return;
            }
            if (!Muster(t, ts, c, folk) || day < c.RestUntil)
                return;
            SetOut(t, c, folk, day);
        }

        /// <summary>Who would band together today: the boldest free fighters. Nothing is changed.</summary>
        public static List<NpcProfile> Recruits(List<NpcProfile> folk, List<string> already, int want)
        {
            var pool = folk.FindAll(p => p != null && SocietySim.CanAct(p) && !p.Protected && !p.HasShop && !NpcRomance.IsBonded(p) &&
                (already == null || !already.Contains(p.Key)) && Rank(p) > 0);
            pool.Sort((a, b) => Rank(b) != Rank(a) ? Rank(b).CompareTo(Rank(a)) : string.CompareOrdinal(a.Key, b.Key));
            if (pool.Count > want)
                pool.RemoveRange(want, pool.Count - want);
            return pool;
        }

        // Reason: those who live by the sword come first; a guild fighter with another trade only fills a gap.
        static int Rank(NpcProfile p)
        {
            if (p.Occupation == "adventurer" || p.Occupation == "mercenary")
                return 200 + p.Skill;
            if ((p.Guild ?? "").Contains("Fighters") && p.Occupation != "guard" && p.Skill >= 35)
                return p.Skill;
            return 0;
        }

        static void Form(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            List<NpcProfile> who = Recruits(folk, null, Size);
            if (who.Count < Least)
                return;
            var c = new Company { Name = "the Company of " + who[0].Name, Formed = day, RestUntil = day + 1 };
            foreach (NpcProfile p in who)
            {
                c.Members.Add(p.Key);
                NpcProfileStore.AddMemory(p, "I banded together with " + Names(who, p) + " as " + c.Name + ", to take guild contracts.");
            }
            ts.Companies.Add(c);
            NpcWorldStore.AddEvent(t, Names(who, null) + " banded together as " + c.Name + ".");
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
        }

        // The dead leave the company; new people fill the gaps. False when the company cannot go out.
        internal static bool Muster(TownState t, TownSim ts, Company c, List<NpcProfile> folk)
        {
            for (int i = c.Members.Count - 1; i >= 0; i--)
            {
                NpcProfile m = NpcProfileStore.FindByKey(c.Members[i]);
                if (m == null || m.Status == "dead" || m.Status == "exiled" || m.Town != t.Town)
                    c.Members.RemoveAt(i);
            }
            if (c.Members.Count < Size)
            {
                List<NpcProfile> old = People(c);
                foreach (NpcProfile p in Recruits(folk, c.Members, Size - c.Members.Count))
                {
                    c.Members.Add(p.Key);
                    NpcProfileStore.AddMemory(p, "I joined " + c.Name + (old.Count > 0 ? " beside " + Names(old, null) : "") + ".");
                    NpcWorldStore.AddEvent(t, p.Name + " joined " + c.Name + ".");
                }
            }
            if (c.Members.Count < Least)
            {
                foreach (NpcProfile p in People(c))
                    NpcProfileStore.AddMemory(p, c.Name + " broke up; there were too few of us left.");
                NpcWorldStore.AddEvent(t, Title(c.Name) + " broke up after " + c.Won + (c.Won == 1 ? " contract" : " contracts") + " kept and " + c.Lost + " lost.");
                ts.Companies.Remove(c);
                NpcSimStore.MarkDirty();
                return false;
            }
            // Reason: a wounded or jailed member is waited for - the company goes out whole.
            return People(c).TrueForAll(p => SocietySim.CanAct(p));
        }

        static void SetOut(TownState t, Company c, List<NpcProfile> folk, int day)
        {
            List<NpcProfile> who = People(c);
            var rng = new System.Random(Hash(c.Name + "|" + day));
            string place = SocietySim.RandomDungeon(rng);
            if (string.IsNullOrEmpty(place))
                return;
            string guild = who.Exists(p => (p.Guild ?? "").Contains("Fighters")) ? "Fighters Guild" : "local authorities";
            string[] job = LivingParties.Claim(guild, Title(c.Name));
            if (job == null)
                return;
            c.JobId = job[0];
            c.Guild = job[1];
            c.Objective = job[2].Replace(Site, place);
            c.Place = place;
            c.BackDay = day + 2 + rng.Next(0, 3);
            foreach (NpcProfile p in who)
            {
                LifeState l = NpcSimStore.Life(p);
                int packed = Math.Min(Meals, Math.Max(0, l.Food));
                l.Food -= packed;
                l.TripGoods = packed;
                p.Status = "away";
                p.AwayPlace = place;
                p.StatusUntilDay = c.BackDay;
                NpcEconomy.Doing(l, "on a contract at " + place + " with " + c.Name, "the " + c.Guild + " pays for it");
                NpcProfileStore.AddMemory(p, "I left for " + place + " with " + c.Name + " on a contract of the " + c.Guild + ": " + c.Objective);
                NpcLedger.Record("expedition", "started", p.Key, p.Name, t.Region, t.Town, "to " + place, "contract " + c.JobId + " with " + c.Name, 0);
            }
            NpcWorldStore.AddEvent(t, Title(c.Name) + " (" + Names(who, null) + ") took a contract of the " + c.Guild + " and left for " + place + ": " + c.Objective);
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H306", "company sets out", "{\"company\":" + NpcHandover.Q(c.Name) + ",\"job\":" + NpcHandover.Q(c.JobId) + ",\"place\":" + NpcHandover.Q(place) + ",\"members\":" + who.Count + "}");
            // #endregion
        }

        // Every member's own trip has been settled by the expedition rules; the contract follows from how they came home.
        internal static void Settle(TownState t, Company c, List<NpcProfile> folk, int day)
        {
            List<NpcProfile> who = People(c);
            if (day < c.BackDay || who.Exists(p => p.Status == "away"))
                return;
            List<NpcProfile> sound = who.FindAll(p => p.Status == "home");
            bool won = sound.Count * 2 > who.Count;
            LivingParties.Resolve(c.JobId, won);
            string text;
            if (won)
            {
                c.Won++;
                foreach (NpcProfile p in sound)
                {
                    NpcLedger.BoundaryGain(p, Pay, "the " + c.Guild, "contract kept at " + c.Place);
                    NpcSkills.Did(p, "fight", "Company work", "a contract at " + c.Place, NpcSkills.DayPoints, true);
                    NpcFeelings.Feel(p, 8, 0, 0, 0, 0, "our company kept its contract");
                    NpcProfileStore.AddMemory(p, "We of " + c.Name + " kept our contract at " + c.Place + "; the " + c.Guild + " paid me " + Pay + " gold.");
                }
                text = Title(c.Name) + " came back from " + c.Place + " with the contract of the " + c.Guild + " kept; " + Names(sound, null) + " were paid " + Pay + " gold each.";
                NpcWorldStore.AddNews(t.Region, t.Town, Title(c.Name) + " of " + t.Town + " kept a contract of the " + c.Guild + " at " + c.Place + ".");
            }
            else
            {
                c.Lost++;
                foreach (NpcProfile p in who)
                {
                    if (p.Status == "dead")
                        continue;
                    NpcFeelings.Feel(p, 0, 0, 4, 8, 0, "our company failed its contract");
                    NpcProfileStore.AddMemory(p, "We of " + c.Name + " failed our contract at " + c.Place + " and were not paid.");
                }
                text = Title(c.Name) + " came back from " + c.Place + " beaten; the contract of the " + c.Guild + " was not kept.";
                // Reason: Living World Life Quest - the survivors know first-hand what holds that place; told, it is a real lead.
                NpcWorldLeads.Beaten(c.Name, c.Guild, c.Place, who, day);
            }
            NpcWorldStore.AddEvent(t, text);
            // #region agent log
            NpcHandover.Dbg("H306", "company settles", "{\"company\":" + NpcHandover.Q(c.Name) + ",\"job\":" + NpcHandover.Q(c.JobId) + ",\"won\":" + NpcHandover.B(won) + ",\"sound\":" + sound.Count + ",\"of\":" + who.Count + "}");
            // #endregion
            c.JobId = c.Guild = c.Objective = c.Place = "";
            c.BackDay = -1;
            c.RestUntil = day + Rest;
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
        }

        /// <summary>The company this person belongs to, or null.</summary>
        public static Company Of(NpcProfile p)
        {
            TownSim ts = p != null ? NpcSimStore.Town(p.Region, p.Town) : null;
            return ts != null ? ts.Companies.Find(c => c.Members.Contains(p.Key)) : null;
        }

        /// <summary>What a member knows of their company, for the talk.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Company c = Of(p);
            if (c == null)
                return;
            List<NpcProfile> who = People(c);
            sb.Append("YOUR COMPANY: you belong to ").Append(c.Name).Append(", a band that takes guild contracts");
            string others = Names(who, p);
            if (others.Length > 0)
                sb.Append(", with ").Append(others);
            sb.Append(". Contracts kept: ").Append(c.Won).Append(", lost: ").Append(c.Lost).Append(".");
            if (c.BackDay >= 0)
                sb.Append(" The contract now: ").Append(c.Objective);
            else if (c.Won + c.Lost == 0)
                sb.Append(" It has not taken a contract yet.");
            sb.Append("\n");
        }

        static List<NpcProfile> People(Company c)
        {
            var list = new List<NpcProfile>();
            foreach (string key in c.Members)
            {
                NpcProfile p = NpcProfileStore.FindByKey(key);
                if (p != null)
                    list.Add(p);
            }
            return list;
        }

        static string Names(List<NpcProfile> list, NpcProfile but)
        {
            var names = new List<string>();
            foreach (NpcProfile p in list)
                if (p != but)
                    names.Add(p.Name);
            if (names.Count == 0)
                return "";
            if (names.Count == 1)
                return names[0];
            return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
        }

        static string Title(string name)
        {
            return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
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

        /// <summary>The picture test: the company as it stands or who would form one, and the guild board. Nothing in town is changed.</summary>
        public static string Test(string region, string town)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (ts == null || folk == null || folk.Count == 0)
                return "no town";
            string board = LivingParties.BoardNow();
            string who;
            bool ok;
            if (ts.Companies.Count > 0)
            {
                Company c = ts.Companies[0];
                List<NpcProfile> m = People(c);
                ok = m.Count >= 1;
                who = "standing: " + c.Name + " (" + Names(m, null) + ") kept " + c.Won + " lost " + c.Lost +
                      (c.BackDay >= 0 ? ", out on " + c.JobId + " at " + c.Place + " until day " + c.BackDay : ", at home, rests until day " + c.RestUntil);
            }
            else
            {
                List<NpcProfile> r = Recruits(folk, null, Size);
                ok = r.Count >= Least;
                string list = "";
                foreach (NpcProfile p in r)
                    list += (list.Length > 0 ? ", " : "") + p.Name + " (" + p.Occupation + ", skill " + p.Skill + ")";
                who = "would form: " + (r.Count > 0 ? "the Company of " + r[0].Name + ": " + list : "nobody");
            }
            return "ok=" + (ok && board.Contains("Open")) + " today=" + NpcWorldStore.Today() + " | " + who + " | board: " + (board.Length > 700 ? board.Substring(0, 700) : board);
        }
    }
}