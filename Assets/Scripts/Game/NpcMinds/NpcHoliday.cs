// NPC Minds - the people of the town keep Daggerfall's holidays themselves (Living World: Festivals).
// The festival book names the day, its kind and what is done on it. Each person takes the part that suits
// their trade and nature, and that part is real: coin is spent at the tavern and the stalls, alms are given
// to someone who is hungry, the contests are practice at fighting. They remember it and the town records it.
// The book's own celebrants are never placed.
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHoliday
    {
        const int Alms = 2;

        // part in the book | what a person doing it is doing | kind: any, tavern, market, alms, contest, home, or a list of trades
        static readonly string[] Parts =
        {
            "street crowds|out in the street with the crowd|any",
            "tavern gatherings|drinking to the day at the tavern|tavern",
            "busy taverns|drinking to the day at the tavern|tavern",
            "late tavern gatherings|sitting late at the tavern over the old tales|tavern",
            "musicians|making music in the street|social",
            "family gatherings|keeping the day at table with the family|family",
            "temple crowds|gone to the temple for the service|any",
            "priests|leading the service at the temple|priest,healer",
            "charity|giving alms to those in need|alms",
            "processions|walking in the procession|any",
            "quiet observance|keeping the day quietly at home|home",
            "veterans|standing with the old fighters of the town|guard,adventurer",
            "boastful stories|telling tales of old fights|guard,adventurer,hunter",
            "weapon merchants|selling arms at a stall|smith,armourer",
            "public contests|trying their hand at the contests|contest",
            "market crowds|buying at the market stalls|market",
            "bargaining|selling at their stall|merchant,shop owner",
            "storytelling|telling the old tales|scholar,priest,innkeeper",
            "superstitious behaviour|keeping the old charms against bad luck|careful",
            "nervous night streets|keeping close to home after dark|careful",
        };

        static readonly string[] TavernKeepers = { "innkeeper", "cook" };
        static readonly string[] StallKeepers = { "merchant", "shop owner", "smith", "armourer", "weaver", "tailor", "jeweller" };

        /// <summary>The holiday the region keeps on this day, from the festival book. False when it is no holiday.</summary>
        public static bool On(int day, string region, out int id, out string name, out string kind, out string[] parts, out string note)
        {
            name = "";
            kind = "";
            parts = new string[0];
            note = "";
            id = NpcLife.HolidayId(day, region);
            if (id <= 0)
                return false;
            if (!LivingFestivals.Profile(id, out name, out kind, out parts, out note))
            {
                // Reason: without the book the day is still a holiday; it is kept in the plain way.
                name = NpcLife.HolidayName(day, region) ?? "";
                kind = "Public Celebration";
                parts = new[] { "street crowds", "tavern gatherings", "family gatherings" };
                note = "";
            }
            // Reason: a note about the game's calendar is not something a townsperson would say.
            if (note.Contains("DFU") || note.Contains("native calendar") || note.Contains("holiday #"))
                note = "";
            return name.Length > 0;
        }

        /// <summary>What this person does on today's holiday ("" when it is no holiday or the book has nothing for them).</summary>
        public static string Doing(NpcProfile p)
        {
            int id; string name, kind, note; string[] parts;
            if (p == null || !On(NpcWorldStore.Today(), p.Region, out id, out name, out kind, out parts, out note))
                return "";
            string row = Pick(p, NpcSimStore.Life(p), parts, id, Quiet(p.Region, p.Town));
            return row.Length == 0 ? "" : Field(row, 1);
        }

        /// <summary>The name of today's holiday in this person's region, or "".</summary>
        public static string Name(NpcProfile p)
        {
            int id; string name, kind, note; string[] parts;
            return p != null && On(NpcWorldStore.Today(), p.Region, out id, out name, out kind, out parts, out note) ? name : "";
        }

        /// <summary>One person's part in the day, before anything is done.</summary>
        public class Act
        {
            public NpcProfile Who, Payee;
            public string Doing = "", How = "";
            public int Gold;
        }

        /// <summary>Who takes which part, who they would pay and how much. Nothing is changed.</summary>
        public static List<Act> Plan(List<NpcProfile> folk, string[] parts, int id, bool quiet)
        {
            var acts = new List<Act>();
            int turn = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || (!SocietySim.CanAct(p) && p.Occupation != "child"))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                string row = Pick(p, l, parts, id, quiet);
                if (row.Length == 0)
                    continue;
                var act = new Act { Who = p, Doing = Field(row, 1), How = Field(row, 2) };
                // Reason: the coin is real - it is only planned when the buyer has it and a keeper of this town is there to take it.
                if (act.How == "tavern" || act.How == "market")
                {
                    NpcProfile keeper = Keeper(folk, act.How == "tavern" ? TavernKeepers : StallKeepers, turn++);
                    if (keeper != null && keeper != p && p.Gold >= 3)
                    {
                        act.Payee = keeper;
                        act.Gold = 1;
                    }
                }
                else if (act.How == "alms")
                {
                    act.Payee = Poorest(p, folk);
                    act.Gold = act.Payee != null ? Alms : 0;
                }
                acts.Add(act);
            }
            return acts;
        }

        /// <summary>One town day: on a holiday every able person takes their part, and the town writes it down.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            int id; string name, kind, note; string[] parts;
            if (t == null || ts == null || folk == null || !On(day, t.Region, out id, out name, out kind, out parts, out note))
                return;
            string head = t.Town + " kept " + name;
            // Reason: the day is kept once, even when the town's day is run again after a load.
            if (t.Journal.Exists(e => e.StartsWith(day + "|" + head)))
                return;
            bool quiet = Quiet(t.Region, t.Town);
            List<Act> acts = Plan(folk, parts, id, quiet);
            if (acts.Count == 0)
                return;
            int coin = 0, alms = 0;
            foreach (Act a in acts)
            {
                NpcProfile p = a.Who;
                if (a.Gold > 0 && a.Payee != null && p.Gold >= a.Gold)
                {
                    bool gift = a.How == "alms";
                    p.Gold -= a.Gold;
                    a.Payee.Gold += a.Gold;
                    int lid = NpcLedger.Record("transfer", "completed", p.Key, p.Name, p.Region, p.Town, (gift ? "alms on " : "spent on ") + name,
                                               (gift ? "gave " : "paid ") + a.Gold + " gold to " + a.Payee.Name, 0);
                    NpcLedger.SetTarget(lid, a.Payee);
                    if (gift)
                    {
                        alms += a.Gold;
                        NpcProfileStore.AddMemory(a.Payee, p.Name + " gave me alms on " + name + " when I was hungry.");
                    }
                    else
                        coin += a.Gold;
                    NpcProfileStore.MarkDirty();
                }
                if (a.How == "contest")
                    NpcSkills.Did(p, "fight", "Sparring", "the contests on " + name, NpcSkills.DayPoints, NpcSimStore.Life(p).Courage >= 60);
                NpcFeelings.Feel(p, quiet ? 4 : 10, 0, quiet ? 0 : -3, quiet ? 0 : -3, 0, "we kept " + name);
                NpcProfileStore.AddMemory(p, "On " + name + " I was " + a.Doing + (quiet ? ", though the town was subdued" : "") + ".");
            }
            string text = head + (quiet ? " quietly, after the killing in its streets: " : ": ") + Summary(acts);
            if (coin > 0)
                text += "; " + coin + " gold was spent at the tavern and the stalls";
            if (alms > 0)
                text += "; " + alms + " gold was given in alms";
            NpcWorldStore.AddEvent(t, text + ".");
            NpcWorldStore.AddNews(t.Region, t.Town, head + (quiet ? " quietly." : "."));
            // #region agent log
            NpcHandover.Dbg("H300", "holiday kept", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"name\":" + NpcHandover.Q(name) + ",\"kind\":" + NpcHandover.Q(kind) +
                ",\"people\":" + acts.Count + ",\"coin\":" + coin + ",\"alms\":" + alms + ",\"quiet\":" + NpcHandover.B(quiet) + "}");
            // #endregion
        }

        static string Summary(List<Act> acts)
        {
            var counts = new Dictionary<string, int>();
            foreach (Act a in acts)
            {
                int n;
                counts[a.Doing] = counts.TryGetValue(a.Doing, out n) ? n + 1 : 1;
            }
            var sb = new StringBuilder();
            sb.Append(acts.Count).Append(" people took part");
            foreach (KeyValuePair<string, int> c in counts)
                sb.Append("; ").Append(c.Value).Append(' ').Append(c.Key);
            return sb.ToString();
        }

        /// <summary>Prompt: today's holiday by name, what it is for, and the part this person takes in it.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            int id; string name, kind, note; string[] parts;
            if (p == null || !On(NpcWorldStore.Today(), p.Region, out id, out name, out kind, out parts, out note))
                return;
            sb.Append("TODAY is ").Append(name).Append(", a holiday");
            if (note.Length > 0)
                sb.Append(" (").Append(note.TrimEnd('.')).Append(')');
            sb.Append('.');
            string doing = Doing(p);
            if (doing.Length > 0)
                sb.Append(" Your part in it today: ").Append(doing).Append('.');
            if (Quiet(p.Region, p.Town))
                sb.Append(" The town keeps it quietly, because there was killing in its streets.");
            sb.Append(" Speak of the day as it really is; do not invent a ceremony, a guest or a contest winner.\n");
        }

        static bool Quiet(string region, string town)
        {
            return NpcStreetViolence.KillingsLately(region, town) > 0;
        }

        /// <summary>The row of Parts this person takes: a part for their trade first, then one for their nature, then any.</summary>
        static string Pick(NpcProfile p, LifeState l, string[] parts, int id, bool quiet)
        {
            string best = "";
            int bestFit = 0, open = 0;
            var any = new List<string>();
            foreach (string part in parts)
            {
                string row = Row(part);
                if (row.Length == 0)
                    continue;
                int fit = Fit(p, l, Field(row, 2), quiet);
                if (fit > bestFit)
                {
                    bestFit = fit;
                    best = row;
                }
                if (fit == 1)
                    any.Add(row);
            }
            if (bestFit >= 2)
                return best;
            open = any.Count;
            return open == 0 ? "" : any[Mathf.Abs(Hash(p.Key) + id) % open];
        }

        // 0 = not for them, 1 = anybody may, 2 = it suits their nature, 3 = it is their trade
        static int Fit(NpcProfile p, LifeState l, string how, bool quiet)
        {
            string job = p.Occupation ?? "";
            bool child = job == "child";
            switch (how)
            {
                case "any": return 1;
                case "tavern": return child || quiet ? 0 : 1;
                case "market": return child ? 0 : 1;
                case "family": return child || !string.IsNullOrEmpty(p.Spouse) ? 2 : 0;
                case "social": return !child && !quiet && l.Sociability >= 70 ? 2 : 0;
                case "alms": return !child && l.Generosity >= 65 && p.Gold >= Alms * 3 ? 2 : 0;
                case "contest": return !child && !quiet && l.Courage >= 55 && l.Energy >= 30 ? 2 : 0;
                case "home": return !child && l.Sociability <= 35 ? 2 : 0;
                case "careful": return !child && l.Caution >= 65 ? 2 : 0;
            }
            return System.Array.IndexOf(how.Split(','), job) >= 0 ? 3 : 0;
        }

        static string Row(string part)
        {
            foreach (string row in Parts)
                if (row.StartsWith(part + "|"))
                    return row;
            return "";
        }

        static string Field(string row, int i)
        {
            string[] f = row.Split('|');
            return i < f.Length ? f[i] : "";
        }

        static NpcProfile Keeper(List<NpcProfile> folk, string[] trades, int turn)
        {
            var keepers = folk.FindAll(x => x != null && SocietySim.CanAct(x) && System.Array.IndexOf(trades, x.Occupation ?? "") >= 0);
            return keepers.Count == 0 ? null : keepers[turn % keepers.Count];
        }

        /// <summary>The hungriest person of the town with next to no coin, or null.</summary>
        static NpcProfile Poorest(NpcProfile giver, List<NpcProfile> folk)
        {
            NpcProfile poor = null;
            int worst = 59;
            foreach (NpcProfile o in folk)
            {
                if (o == null || o == giver || !SocietySim.CanAct(o) || o.Gold > 2)
                    continue;
                int hunger = NpcSimStore.Life(o).Hunger;
                if (hunger > worst)
                {
                    worst = hunger;
                    poor = o;
                }
            }
            return poor;
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char c in s ?? "")
                h = h * 31 + c;
            return h & 0x7fffffff;
        }

        /// <summary>
        /// The picture test: who in this town would take which part on the next holiday of the year. It only plans;
        /// no coin moves and nothing is written, so no holiday is recorded that was not kept.
        /// </summary>
        public static string Test(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null || folk.Count == 0)
                return "no town";
            int today = NpcWorldStore.Today(), day = -1;
            int id = 0; string name = "", kind = "", note = ""; string[] parts = new string[0];
            for (int i = 0; i < 360 && day < 0; i++)
                if (On(today + i, region, out id, out name, out kind, out parts, out note))
                    day = today + i;
            if (day < 0)
                return "no holiday in the year";
            List<Act> acts = Plan(folk, parts, id, Quiet(region, town));
            int coin = 0, alms = 0;
            string sample = "";
            bool sound = acts.Count > 0;
            foreach (Act a in acts)
            {
                if (a.Doing.Length == 0 || (a.Gold > 0 && (a.Payee == null || a.Payee == a.Who || a.Who.Gold < a.Gold)))
                    sound = false;
                if (a.How == "alms")
                    alms += a.Gold;
                else
                    coin += a.Gold;
                if (sample.Length < 300 && !sample.Contains(a.Doing))
                    sample += a.Who.Name + " (" + a.Who.Occupation + "): " + a.Doing + (a.Gold > 0 ? ", " + a.Gold + " gold to " + a.Payee.Name : "") + "; ";
            }
            return "ok=" + sound + " book=" + (kind.Length > 0 && note != null && LivingFestivals.Known(id)) + " quiet=" + Quiet(region, town) + " holiday=" + name + " kind=" + kind + " in " + (day - today) + " days | " + Summary(acts) +
                   " | coin planned " + coin + ", alms planned " + alms + " | " + sample + Festive(folk, parts, id);
        }

        // Reason: a town in mourning keeps away from the tavern, so the test also shows the same day kept in full.
        static string Festive(List<NpcProfile> folk, string[] parts, int id)
        {
            List<Act> acts = Plan(folk, parts, id, false);
            int coin = 0, alms = 0;
            bool sound = true;
            foreach (Act a in acts)
            {
                if (a.Gold > 0 && (a.Payee == null || a.Payee == a.Who || a.Who.Gold < a.Gold))
                    sound = false;
                if (a.How == "alms")
                    alms += a.Gold;
                else
                    coin += a.Gold;
            }
            return "| in a town at peace ok=" + sound + ": " + Summary(acts) + "; coin " + coin + ", alms " + alms;
        }
    }
}