// NPC Minds - the town's own history and feasts. A deed that saved the town (driving off bandits, slaying a beast,
// rescuing someone) is written into the town's history with the names of those who did it. The council may vote to
// keep the day every year; then on that day each year the town really celebrates: the purse pays for the feast,
// people are glad, they are out in the streets instead of at work, they talk of it, and the founders are honoured.
// Feasts never come from nothing - each one points at a real recorded event.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFestivals
    {
        static readonly Regex Defends = new Regex(@"\b(bandit|rogue|raider|thie(f|ves)|wol(f|ves)|beast|monster|undead|vampire|orc|drive|driven|rid|defend|protect|rescue|save|slay|kill|clear)\w*",
                                                  RegexOptions.IgnoreCase);

        /// <summary>A plan that ended well and defended the town goes into its history - the root of any future feast.</summary>
        public static void FromPlan(ActivePlan plan, bool success, string summary)
        {
            if (!success || plan == null || string.IsNullOrEmpty(plan.Town))
                return;
            // Reason: only a fight, quest or rally that really took place saved the town - asking about a bandit camp in a
            // tavern once went into history as "stopped the bandits" and would have earned a feast and a statue.
            bool fought = plan.Steps.Exists(s => s.Done && !s.Skipped && (s.Do == "fight" || s.Do == "quest" || s.Do == "rally"));
            if (!fought || !Defends.IsMatch(plan.Goal ?? ""))
                return;
            TownSim ts = NpcSimStore.Town(plan.Region, plan.Town);
            var names = new List<string> { plan.OwnerName };
            foreach (string k in plan.Allies)
            {
                // Reason: fighting allies are stored as "Name|MobileType|Gender", a crew deed's as profile keys.
                NpcProfile a = NpcProfileStore.FindByKey(k);
                string n = a != null ? a.Name : k.Split('|')[0];
                if (n.Length > 0 && !names.Contains(n))
                    names.Add(n);
            }
            NpcSimStore.Remember(ts, "defence", plan.OwnerName + " and their helpers: " + NpcProfileStore.Clip(plan.Goal, 120), string.Join(", ", names.ToArray()));
            NpcSimStore.MarkDirty();
        }

        /// <summary>
        /// Drops "defence" history that older versions wrote for deeds with no fight in them (the habit the deed became
        /// shows its steps). Reason: such an entry would found a feast or raise a statue for a battle nobody fought.
        /// </summary>
        public static void Scrub(TownState t, TownSim ts)
        {
            // Reason: an errand rolled as a dungeon trip left lines like "came back from off to Visit the market... with treasure".
            int removed = t.Events.RemoveAll(e => e.Contains(" from off to ")) + t.Journal.RemoveAll(e => e.Contains(" from off to ")) +
                          ts.History.RemoveAll(h => h.Contains(" from off to "));
            removed += ts.History.RemoveAll(h =>
            {
                string[] f = h.Split('|');
                int cut = f.Length > 2 && f[1] == "defence" ? f[2].IndexOf(" and their helpers: ") : -1;
                if (cut <= 0)
                    return false;
                string owner = f[2].Substring(0, cut), goal = f[2].Substring(cut + 20);
                ActionTemplate habit = NpcHabits.State.Habits.Find(x => x.OwnerName == owner && x.Town == ts.Town &&
                                                                   NpcProfileStore.Clip(x.Goal, 120) == goal);
                return habit != null && !habit.Steps.Exists(s => s.Do == "fight" || s.Do == "quest" || s.Do == "rally");
            });
            if (removed > 0)
            {
                NpcSimStore.MarkDirty();
                // #region agent log
                NpcHandover.Dbg("H137", "false defence scrubbed", "{\"town\":" + NpcHandover.Q(ts.Town) + ",\"removed\":" + removed + "}");
                // #endregion
            }
        }

        public static string NameFor(string why, string town)
        {
            string w = (why ?? "").ToLowerInvariant();
            if (w.Contains("bandit") || w.Contains("rogue") || w.Contains("raider")) return "Bandits' Bane Day";
            if (w.Contains("wolf") || w.Contains("wolves") || w.Contains("beast")) return "the Feast of the Hunt";
            if (w.Contains("undead") || w.Contains("vampire")) return "the Night of Lanterns";
            if (w.Contains("rescue") || w.Contains("save")) return "Homecoming Day";
            return "the Deliverance of " + town;
        }

        /// <summary>The council voted for it: a yearly feast on the anniversary of the real event.</summary>
        public static void Found(TownState t, TownSim ts, CouncilMotion m)
        {
            int when = m.Day;
            string founders = "";
            foreach (string h in ts.History)
            {
                string[] f = h.Split('|');
                if (f.Length >= 3 && f[2] == m.Why)
                {
                    int.TryParse(f[0], out when);
                    if (f.Length >= 4)
                        founders = f[3];
                }
            }
            var fest = new Festival
            {
                Name = m.Target, Why = m.Why, DayOfYear = NpcSimStore.DayOfYear(when), FoundedYear = NpcSimStore.Year(), Cost = m.Cost,
                Founders = founders, LastHeldYear = NpcSimStore.Year(),
            };
            ts.Festivals.Add(fest);
            string text = "The council of " + t.Town + " declared " + fest.Name + " a yearly feast, to remember: " + fest.Why;
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            NpcSimStore.Remember(ts, "festival", text, founders);
            foreach (string n in founders.Split(','))
            {
                NpcProfile hero = NpcProfileStore.FindByName(t.Region, t.Town, n.Trim());
                if (hero == null)
                    continue;
                NpcProfileStore.AddMemory(hero, "The town will keep " + fest.Name + " every year for what we did. I am proud.");
                NpcFeelings.Feel(hero, 25, 0, 0, 0, 0, "the town honours what I did");
            }
        }

        /// <summary>On the anniversary: the feast is held (once a year), paid for, enjoyed and remembered.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            int doy = NpcSimStore.DayOfYear(day), year = day / 360;
            foreach (Festival f in ts.Festivals)
            {
                if (f.DayOfYear != doy || f.LastHeldYear >= year)
                    continue;
                f.LastHeldYear = year;
                bool rich = ts.Purse >= f.Cost;
                if (rich)
                    ts.Purse -= f.Cost;
                int times = year - f.FoundedYear;
                foreach (NpcProfile p in folk)
                {
                    if (!SocietySim.CanAct(p) && p.Occupation != "child")
                        continue;
                    NpcFeelings.Feel(p, rich ? 15 : 6, 0, -5, -5, 0, "we kept " + f.Name);
                    NpcProfileStore.AddMemory(p, "We kept " + f.Name + (rich ? " with a fine feast" : ", though the purse was thin") + ".");
                    NpcEconomy.Doing(NpcSimStore.Life(p), "celebrating " + f.Name, f.Why);
                }
                string text = t.Town + " kept " + f.Name + " for the " + Nth(times) + " time" + (rich ? " with music and a feast" : " quietly - the purse is empty") +
                              ", remembering: " + f.Why;
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(t.Region, t.Town, text);
                // #region agent log
                NpcHandover.Dbg("H105", "festival held", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"name\":" + NpcHandover.Q(f.Name) + ",\"times\":" + times + ",\"rich\":" + NpcHandover.B(rich) + "}");
                // #endregion
            }
        }

        static string Nth(int n)
        {
            if (n <= 1) return "first";
            if (n == 2) return "second";
            if (n == 3) return "third";
            return n + "th";
        }

        /// <summary>The feast this town keeps today, or null.</summary>
        public static Festival Today(string region, string town)
        {
            if (!NpcEconomy.On || string.IsNullOrEmpty(town))
                return null;
            int doy = NpcSimStore.DayOfYear(NpcProfileStore.CurrentDay());
            return NpcSimStore.Town(region, town).Festivals.Find(f => f.DayOfYear == doy);
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            Festival today = Today(p.Region, p.Town);
            if (today != null)
                sb.Append("TODAY the town keeps ").Append(today.Name).Append(", remembering: ").Append(today.Why)
                  .Append(". You are in a festive mood and may talk of it.\n");
            for (int i = 0; i < ts.Festivals.Count && i < 3; i++)
            {
                Festival f = ts.Festivals[i];
                if (f == today)
                    continue;
                sb.Append("Your town keeps ").Append(f.Name).Append(" every year (").Append(NpcSimStore.DaysUntil(f.DayOfYear)).Append(" days from now), for: ")
                  .Append(f.Why).Append(f.Founders.Length > 0 ? " - thanks to " + f.Founders : "").Append(".\n");
            }
            NpcTownFair.Describe(sb, p);
            string past = Past(ts, 3);
            if (past.Length > 0)
                sb.Append("What " + p.Town + " remembers (true history; never invent other great events): ").Append(past).Append("\n");
        }

        /// <summary>The most recent notable events of the town's history, newest first.</summary>
        public static string Past(TownSim ts, int max)
        {
            var parts = new List<string>();
            for (int i = ts.History.Count - 1; i >= 0 && parts.Count < max; i--)
            {
                string[] f = ts.History[i].Split('|');
                if (f.Length >= 3 && (f[1] == "defence" || f[1] == "built" || f[1] == "crisis" || f[1] == "crime" || f[1] == "festival" || f[1] == "elected"))
                    parts.Add(f[2]);
            }
            return string.Join(" / ", parts.ToArray());
        }

        /// <summary>T7.06: defence history → festival founded → held on anniversary; ledger + history lines.</summary>
        public static string TestAnniversary(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null)
                return "no town";
            string why = "Alera and their helpers: drive the bandits off the road";
            string founders = folk != null && folk.Count > 0 ? folk[0].Name : "Alera";
            NpcSimStore.Remember(ts, "defence", why, founders);
            bool history = ts.History.Exists(h => h != null && h.Contains("defence") && h.Contains("bandits"));
            string feastName = NameFor(why, t.Town);
            if (ts.Festivals != null)
                ts.Festivals.RemoveAll(f => f != null && f.Name == feastName);
            var m = new CouncilMotion
            {
                Kind = "festival", Target = feastName, Text = "Keep " + feastName, Why = why,
                Cost = FestivalCostSafe(), Day = day, Status = "passed"
            };
            Found(t, ts, m);
            bool founded = ts.Festivals.Exists(f => f.Name == feastName && f.Why == why);
            Festival fest = ts.Festivals.Find(f => f.Name == feastName);
            bool held = false;
            if (fest != null)
            {
                // Reason: force anniversary on the test day so Day() really holds the feast once.
                int year = day / 360;
                fest.DayOfYear = NpcSimStore.DayOfYear(day);
                fest.LastHeldYear = year - 1;
                fest.FoundedYear = year - 1;
                ts.Purse = Mathf.Max(ts.Purse, fest.Cost + 10);
                int before = t.Events != null ? t.Events.Count : 0;
                Day(t, ts, folk ?? new List<NpcProfile>(), day);
                held = fest.LastHeldYear >= year ||
                       (t.Events != null && t.Events.Count > before && t.Events.Exists(e => e != null && e.Contains(feastName)));
            }
            int ledgerId = NpcLedger.Record("deed", "completed", "", founders, t.Region, t.Town,
                                            "keep " + feastName, "anniversary held remembering " + why, 0);
            bool ledger = ledgerId > 0;
            bool ok = history && founded && held && ledger;
            NpcHandover.Dbg("H240", "anniversary test", "{\"history\":" + NpcHandover.B(history) +
                ",\"founded\":" + NpcHandover.B(founded) + ",\"held\":" + NpcHandover.B(held) +
                ",\"ledger\":" + NpcHandover.B(ledger) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            string result = "history=" + history + " founded=" + founded + " held=" + held +
                            " ledger=" + ledger + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "feast_test.txt"), result);
            }
            catch { }
            return result;
        }

        static int FestivalCostSafe()
        {
            return 30;
        }
    }
}
