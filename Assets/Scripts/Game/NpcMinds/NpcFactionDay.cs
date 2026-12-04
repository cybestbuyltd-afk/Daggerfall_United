// NPC Minds - what a guild, order or temple does in public (Living World: Factions).
// The faction book says what each kind of faction does: a weapon drill, a scholarly debate, collecting alms.
// Every few days the townspeople who really belong to one carry it out. What they do is real: the drill is
// practice at fighting, the debate is practice at lore, alms are coin given to someone hungry. Each member
// remembers it, the town records it and sends it out as news. A secret faction's doings stay with its members.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcFactionDay
    {
        const int Every = 5;            // days between one faction's public doings in a town
        const int Most = 5;             // members who take part
        const int Alms = 2;

        // words in the activity | the skill domain it practises ("alms" = coin to the hungry, "" = none)
        static readonly string[] Effects =
        {
            "alms|alms", "poor|alms", "widows|alms", "refugees|alms", "wounded|heal", "healing|heal", "sanctuary|heal",
            "drill|fight", "training|fight", "patrol|fight", "muster|fight", "guard|fight", "escort|fight", "expedition|fight", "party|fight", "hunting|fight",
            "research|lore", "debate|lore", "survey|lore", "scrying|lore", "warding|lore", "ingredient|gather", "reagent|gather",
            "negotiation|trade", "caravan|trade", "market|trade", "price|trade", "contract|trade", "warehouse|trade", "supply|trade",
            "performance|speak", "recital|speak", "songs|speak", "ballads|speak", "news|speak", "entertainment|speak", "missionary|speak",
        };

        /// <summary>One faction's doing on one day, before anything is done.</summary>
        public class Doing
        {
            public string Guild = "", Kind = "", What = "", Effect = "";
            public bool Secret;
            public List<NpcProfile> Members = new List<NpcProfile>();
        }

        /// <summary>The kind of faction a guild name stands for, in the book's words.</summary>
        public static string Kind(string guild)
        {
            string g = (guild ?? "").ToLowerInvariant();
            if (g.Contains("fighters")) return "FightersGuild";
            if (g.Contains("mages")) return "MagesGuild";
            if (g.Contains("thieves")) return "ThievesGuild";
            if (g.Contains("brotherhood")) return "DarkBrotherhood";
            if (g.Contains("bards")) return "Bards";
            if (g.Contains("merchant")) return "Merchants";
            if (g.Contains("knights") || g.Contains("order of the") || g.Contains("host of")) return "KnightlyOrder";
            if (g.Contains("temple") || g.Contains("chantry") || g.Contains("benevolence") || g.Contains("schools") ||
                g.Contains("resolution") || g.Contains("house of") || g.Contains("order of")) return "Temple";
            return "Faction";
        }

        /// <summary>Which factions of this town do something on this day, and who takes part. Nothing is changed.</summary>
        public static List<Doing> Plan(TownState t, List<NpcProfile> folk, int day)
        {
            var plan = new List<Doing>();
            var byGuild = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || !NpcGuildLife.IsMember(p) || !SocietySim.CanAct(p))
                    continue;
                List<NpcProfile> list;
                if (!byGuild.TryGetValue(p.Guild, out list))
                    byGuild[p.Guild] = list = new List<NpcProfile>();
                list.Add(p);
            }
            foreach (KeyValuePair<string, List<NpcProfile>> g in byGuild)
            {
                int seed = Hash(g.Key + "|" + t.Town);
                if ((seed + day) % Every != 0)
                    continue;
                var d = new Doing { Guild = g.Key, Kind = Kind(g.Key) };
                d.What = LivingFactions.Activity(d.Kind, seed + day);
                if (d.What.Length == 0)
                    continue;
                d.Secret = LivingFactions.Secret(d.Kind);
                d.Effect = Effect(d.What);
                // Reason: the same few must not carry every doing; the turn moves through the members.
                for (int i = 0; i < g.Value.Count && d.Members.Count < Most; i++)
                    d.Members.Add(g.Value[(day / Every + i) % g.Value.Count]);
                plan.Add(d);
            }
            return plan;
        }

        /// <summary>One town day: the factions whose turn it is do what the book gives them.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return;
            foreach (Doing d in Plan(t, folk, day))
            {
                string head = "Members of " + d.Guild + " in " + t.Town + " held " + NpcWords.A(d.What);
                // Reason: the day can be run again after a load; the doing happens once.
                if (t.Journal.Exists(e => e.StartsWith(day + "|" + head)) || d.Members.Exists(m => Did(m, Mark(d.What, d.Guild, day))))
                    continue;
                int given = 0;
                foreach (NpcProfile m in d.Members)
                {
                    if (d.Effect == "alms")
                        given += Give(m, folk, d);
                    else if (d.Effect.Length > 0)
                        NpcSkills.Did(m, d.Effect, Title(d.What), "my guild's " + d.What, NpcSkills.DayPoints, true);
                    NpcProfileStore.AddMemory(m, Mark(d.What, d.Guild, day) + ".");
                }
                if (d.Secret)
                    continue;
                string text = head + ": " + Names(d.Members) + (given > 0 ? "; " + given + " gold was given to the poor" : "") + ".";
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(t.Region, t.Town, head + ".");
                // #region agent log
                NpcHandover.Dbg("H303", "faction doing", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"guild\":" + NpcHandover.Q(d.Guild) + ",\"what\":" + NpcHandover.Q(d.What) + ",\"members\":" + d.Members.Count + "}");
                // #endregion
            }
        }

        static string Mark(string what, string guild, int day)
        {
            return "I took part in " + NpcWords.A(what) + " of " + guild + " (day " + day + ")";
        }

        static bool Did(NpcProfile m, string mark)
        {
            return m.Memories != null && m.Memories.Exists(x => x != null && x.Contains(mark));
        }

        // Reason: the coin is real - it leaves the member and reaches the hungriest poor person, or nothing is given.
        internal static int Give(NpcProfile m, List<NpcProfile> folk, Doing d)
        {
            if (m.Gold < Alms * 3)
                return 0;
            NpcProfile poor = null;
            int worst = 59;
            foreach (NpcProfile o in folk)
            {
                if (o == null || o == m || !SocietySim.CanAct(o) || o.Gold > 2 || d.Members.Contains(o))
                    continue;
                int hunger = NpcSimStore.Life(o).Hunger;
                if (hunger > worst)
                {
                    worst = hunger;
                    poor = o;
                }
            }
            if (poor == null)
                return 0;
            m.Gold -= Alms;
            poor.Gold += Alms;
            int id = NpcLedger.Record("transfer", "completed", m.Key, m.Name, m.Region, m.Town, "alms of " + d.Guild, "gave " + Alms + " gold to " + poor.Name, 0);
            NpcLedger.SetTarget(id, poor);
            NpcProfileStore.AddMemory(poor, m.Name + " of " + d.Guild + " gave me alms when I was hungry.");
            NpcProfileStore.MarkDirty();
            return Alms;
        }

        static string Effect(string what)
        {
            foreach (string row in Effects)
            {
                int bar = row.IndexOf('|');
                if (what.Contains(row.Substring(0, bar)))
                    return row.Substring(bar + 1);
            }
            return "";
        }

        static string Title(string what)
        {
            return what.Length == 0 ? what : char.ToUpperInvariant(what[0]) + what.Substring(1);
        }

        static string Names(List<NpcProfile> list)
        {
            string s = "";
            foreach (NpcProfile p in list)
                s += (s.Length > 0 ? ", " : "") + p.Name;
            return s;
        }

        static int Hash(string s)
        {
            int h = 17;
            foreach (char c in s ?? "")
                h = h * 31 + c;
            return h & 0x7fffffff;
        }

        /// <summary>The picture test: the next doing of each faction of this town in the coming days. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (t == null || folk == null || folk.Count == 0)
                return "no town";
            int members = folk.FindAll(p => p != null && NpcGuildLife.IsMember(p)).Count;
            int today = NpcWorldStore.Today();
            string list = "";
            int found = 0;
            bool sound = true;
            for (int i = 0; i < Every * 2; i++)
                foreach (Doing d in Plan(t, folk, today + i))
                {
                    found++;
                    if (d.Members.Count == 0 || d.What.Length == 0)
                        sound = false;
                    if (list.Length < 600)
                        list += "in " + i + " days " + d.Guild + " (" + d.Kind + (d.Secret ? ", secret" : "") + "): " + d.What + " -> " + (d.Effect.Length > 0 ? d.Effect : "no practice") + ", by " + Names(d.Members) + "; ";
                }
            return "ok=" + (sound && (found > 0 || members == 0)) + " members=" + members + " doings=" + found + " | " + list +
                   "| a temple would: " + LivingFactions.Activity("Temple", today) + " | thieves secret=" + LivingFactions.Secret("ThievesGuild");
        }
    }
}