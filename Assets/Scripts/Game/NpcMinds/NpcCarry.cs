// NPC Minds - carriers (Living World: Professions - market porters, street couriers, temple errands).
// The pack's runners are not placed. The town's own poor and idle carry for pay instead, and each job is real:
// a shopkeeper pays a porter a day's wage to carry the stock; someone pays a courier to take word to a friend,
// who is glad of it; a priest sends a runner with a meal from the priest's own larder to someone hurt or ill.
// Each carrier takes one job a day, the poorest first.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcCarry
    {
        const int PorterPay = 2, CourierPay = 1, Porters = 2, Letters = 1;
        const int LetterGap = 7;        // days before the same person sends word to the same friend again

        /// <summary>One job of the day, before it is done.</summary>
        public class Job
        {
            public string Kind = "";            // porter | letter | errand
            public NpcProfile Payer, Carrier, To;
        }

        /// <summary>Those who would carry for pay today: labourers, and anyone out of work and short of coin.</summary>
        public static List<NpcProfile> Carriers(List<NpcProfile> folk)
        {
            var list = folk.FindAll(p => p != null && SocietySim.CanAct(p) && !p.Protected && !p.HasShop && p.Occupation != "guard" && p.Occupation != "priest" &&
                (p.Occupation == "labourer" || (NpcSimStore.Life(p).IdleDays >= 1 && p.Gold < 30)));
            list.Sort((a, b) => a.Gold != b.Gold ? a.Gold.CompareTo(b.Gold) : string.CompareOrdinal(a.Key, b.Key));
            return list;
        }

        /// <summary>The day's jobs and who takes each. Nothing is changed.</summary>
        public static List<Job> Plan(TownState t, List<NpcProfile> folk, int day)
        {
            var jobs = new List<Job>();
            List<NpcProfile> free = Carriers(folk);
            // Reason: the turn moves through the town with the day, so the same shop or friend is not served daily.
            var order = new List<NpcProfile>(folk);
            int shift = order.Count > 0 ? day % order.Count : 0;
            order.AddRange(order.GetRange(0, shift));
            order.RemoveRange(0, shift);

            // A priest sends a meal to someone hurt or ill.
            NpcProfile priest = order.Find(p => p != null && p.Occupation == "priest" && SocietySim.CanAct(p) && p.Gold >= CourierPay && NpcSimStore.Life(p).Food >= 2);
            NpcProfile hurt = order.Find(p => p != null && p != priest && p.Occupation != "child" && (p.Status == "injured" || (p.Status == "home" && NpcSimStore.Life(p).Ailment.Length > 0)));
            if (priest != null && hurt != null)
                Take(jobs, free, "errand", priest, hurt);

            int porters = 0, letters = 0;
            foreach (NpcProfile p in order)
            {
                if (p == null || !SocietySim.CanAct(p) || free.Count == 0)
                    continue;
                if (porters < Porters && p.HasShop && p.Gold >= 20 && p.Goods != null && p.Goods.Count > 0)
                {
                    if (Take(jobs, free, "porter", p, null))
                        porters++;
                    continue;
                }
                if (letters < Letters && p.Gold >= 10)
                {
                    NpcProfile friend = Friend(p, folk);
                    if (friend != null && !Lately(t, p, friend, day) && Take(jobs, free, "letter", p, friend))
                        letters++;
                }
            }
            return jobs;
        }

        static bool Take(List<Job> jobs, List<NpcProfile> free, string kind, NpcProfile payer, NpcProfile to)
        {
            NpcProfile c = free.Find(x => x != payer && x != to);
            if (c == null)
                return false;
            free.Remove(c);
            jobs.Add(new Job { Kind = kind, Payer = payer, Carrier = c, To = to });
            return true;
        }

        // Word went from this one to that one within the last few days (the town's record says so).
        static bool Lately(TownState t, NpcProfile from, NpcProfile to, int day)
        {
            string tail = " carried word from " + from.Name + " to " + to.Name + ".";
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                string e = t.Journal[i];
                int bar = e.IndexOf('|'), on;
                if (bar <= 0 || !int.TryParse(e.Substring(0, bar), out on))
                    continue;
                if (day - on > LetterGap)
                    return false;
                if (e.EndsWith(tail))
                    return true;
            }
            return false;
        }

        // A friend of theirs who lives in this town and can be reached today.
        static NpcProfile Friend(NpcProfile p, List<NpcProfile> folk)
        {
            if (p.Relations == null)
                return null;
            foreach (string r in p.Relations)
            {
                if (!r.StartsWith("friend: "))
                    continue;
                string name = r.Substring(8);
                NpcProfile f = folk.Find(x => x != null && x.Name == name && SocietySim.CanAct(x));
                if (f != null)
                    return f;
            }
            return null;
        }

        /// <summary>One town day: the jobs are carried out and paid.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || ts.CarryDay >= day)
                return;
            ts.CarryDay = day;
            NpcSimStore.MarkDirty();
            foreach (Job j in Plan(t, folk, day))
                Do(t, j);
        }

        internal static void Do(TownState t, Job j)
        {
            NpcProfile c = j.Carrier, by = j.Payer;
            LifeState l = NpcSimStore.Life(c);
            if (j.Kind == "porter")
            {
                if (NpcLedger.Transfer(by, c, PorterPay, "porter's wage") == 0)
                    return;
                NpcEconomy.Doing(l, "carrying stock for " + by.Name + "'s shop", by.Name + " pays " + PorterPay + " gold for the day");
                NpcProfileStore.AddMemory(c, "I carried stock for " + by.Name + "'s shop today for " + PorterPay + " gold.");
                NpcProfileStore.AddMemory(by, "I paid " + c.Name + " " + PorterPay + " gold to carry my stock today.");
                NpcTiesRich.Shift(c, by, 1, 2, 0, 0, 1, 0, "they gave me a day's work");
                // Reason: a day's porterage is routine work - it is in the ledger and both memories, not in the town's record.
            }
            else if (j.Kind == "letter")
            {
                if (NpcLedger.Transfer(by, c, CourierPay, "courier's fee") == 0)
                    return;
                NpcEconomy.Doing(l, "carrying word from " + by.Name + " to " + j.To.Name, by.Name + " pays " + CourierPay + " gold for it");
                NpcProfileStore.AddMemory(c, "I carried word from " + by.Name + " to " + j.To.Name + " for " + CourierPay + " gold.");
                NpcProfileStore.AddMemory(by, "I sent word to my friend " + j.To.Name + " by " + c.Name + ".");
                NpcProfileStore.AddMemory(j.To, c.Name + " brought me word from my friend " + by.Name + ".");
                NpcFeelings.Feel(j.To, 4, 0, 0, 0, 0, "word came from my friend " + by.Name);
                NpcTiesRich.Shift(j.To, by, 3, 1, 0, 0, 1, 0, "they sent me word");
                NpcWorldStore.AddEvent(t, c.Name + " carried word from " + by.Name + " to " + j.To.Name + ".");
            }
            else
            {
                LifeState mine = NpcSimStore.Life(by);
                if (mine.Food < 1 || NpcLedger.Transfer(by, c, CourierPay, "temple errand") == 0)
                    return;
                // Reason: the meal is real - it leaves the priest's larder and reaches the one in need.
                mine.Food--;
                NpcSimStore.Life(j.To).Food++;
                NpcEconomy.Doing(l, "on a temple errand to " + j.To.Name, by.Name + " sent a meal");
                NpcProfileStore.AddMemory(c, by.Name + " sent me with a meal to " + j.To.Name + " and paid me " + CourierPay + " gold.");
                NpcProfileStore.AddMemory(by, "I sent " + c.Name + " with a meal to " + j.To.Name + ", who is unwell.");
                NpcProfileStore.AddMemory(j.To, c.Name + " brought me a meal from " + by.Name + " while I was unwell.");
                NpcFeelings.Feel(j.To, 5, 0, 0, 0, 0, by.Name + " sent me a meal");
                NpcTiesRich.Shift(j.To, by, 3, 3, 2, 0, 0, 2, "they sent me a meal when I was unwell");
                NpcWorldStore.AddEvent(t, c.Name + " took a meal from " + by.Name + " to " + j.To.Name + ", who is unwell.");
            }
            l.IdleDays = 0;
            l.WorkDays++;
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>The picture test: today's carriers and jobs. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownSim ts = NpcSimStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (ts == null || folk == null || folk.Count == 0)
                return "no town";
            List<NpcProfile> free = Carriers(folk);
            List<Job> jobs = Plan(NpcWorldStore.Town(region, town), folk, NpcWorldStore.Today());
            string list = "";
            bool sound = true;
            foreach (Job j in jobs)
            {
                if (j.Carrier == null || j.Payer == null || j.Carrier == j.Payer || (j.Kind != "porter" && j.To == null))
                    sound = false;
                list += j.Kind + ": " + j.Carrier.Name + " (" + j.Carrier.Occupation + ", " + j.Carrier.Gold + " gold) for " + j.Payer.Name + (j.To != null ? " to " + j.To.Name : "") + "; ";
            }
            return "ok=" + (sound && (jobs.Count > 0 || free.Count == 0)) + " carriers=" + free.Count + " jobs=" + jobs.Count + " | " + list + "| last run: day " + ts.CarryDay;
        }
    }
}