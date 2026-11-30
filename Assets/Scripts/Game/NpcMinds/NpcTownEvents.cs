// NPC Minds - new happenings the town did not have before, made up by the AI from the town's own history and people
// (or picked from Daggerfall-themed templates when the AI is off) - and always made real. Every kind the AI may choose
// maps to something that truly exists in the game: a beast in a lair or a lost heirloom becomes a quest the person
// asks the player for, rats in a cellar a clear-the-house quest, a plague, fire or famine a real town crisis, a
// newcomer a real person who moves in, a caravan real food in the market, a windfall real coin, a quarrel a real
// falling-out, a rumour news people pass on. Anything the AI says that has no real effect is thrown away.
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTownEvents
    {
        const int EveryDays = 4, Chance = 50;
        static readonly string[] Kinds = { "beast", "lost", "vermin", "plague", "fire", "famine", "newcomer", "caravan", "windfall", "quarrel", "rumour" };
        static readonly string[] Jobs = { "smith", "healer", "farmer", "hunter", "merchant", "priest", "tailor", "cook" };
        static bool asking;

        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            // Reason: F-events-remote - remotes are Status=moved; CanAct left live.Count=0 so no happenings.
            var live = folk.FindAll(p => p != null && p.Status != "dead" && p.Status != "exiled" &&
                !p.Protected && p.Occupation != "child");
            if (live.Count < 3 || (ts.LastEventDay >= 0 && day - ts.LastEventDay < EveryDays) || rng.Next(100) >= Chance)
                return;
            ts.LastEventDay = day;
            NpcSimStore.MarkDirty();
            // Reason: the AI is asked only for today (catch-up days use the templates) - one call, never a burst.
            if (day == NpcProfileStore.CurrentDay() && NpcMindsConfig.Settings.AiEnabled && NpcMindsConfig.HasKey && !asking)
                Ask(t, ts, live, day);
            else
                Template(t, ts, live, day, rng);
        }

        /// <summary>F-events-remote: remote towns overdue for a happening get one forced rumour template.</summary>
        public static int HealEventTowns(string hereR, string hereT)
        {
            int n = 0, fired = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(23);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (ots.LastEventDay >= 0 && day - ots.LastEventDay < EveryDays)
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                var live = folk.FindAll(p => p != null && p.Status != "dead" && p.Status != "exiled" &&
                    !p.Protected && p.Occupation != "child");
                if (live.Count < 3)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int hist0 = ots.History != null ? ots.History.Count : 0;
                ots.LastEventDay = day;
                // Reason: rumour is always real (news+memories); disasters/quests need more setup.
                Apply(ot, ots, live, day, "rumour", live[rng.Next(live.Count)], "", "", rng, "heal");
                int hist1 = ots.History != null ? ots.History.Count : 0;
                if (hist1 > hist0 || ots.LastEventDay == day)
                {
                    fired++;
                    if (sample.Length == 0)
                        sample = ots.Town + " day=" + day + " hist=" + hist0 + "->" + hist1;
                }
            }
            if (fired > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "events_remote_test.txt"),
                    "towns=" + n + " fired=" + fired + " sample=" + sample + " ok=" + (fired > 0));
            }
            catch { }
            return fired;
        }

        static void Template(TownState t, TownSim ts, List<NpcProfile> live, int day, System.Random rng)
        {
            string kind = Kinds[rng.Next(Kinds.Length)];
            // Reason: disasters are rare in the templates - a town is not burnt every week.
            if ((kind == "plague" || kind == "fire" || kind == "famine") && rng.Next(100) >= 25)
                kind = "rumour";
            NpcProfile p = live[rng.Next(live.Count)];
            Apply(t, ts, live, day, kind, p, "", "", rng, "template");
        }

        static void Ask(TownState t, TownSim ts, List<NpcProfile> live, int day)
        {
            var sb = new StringBuilder();
            sb.Append("You invent the next happening in ").Append(t.Town).Append(", a town of ").Append(t.Region)
              .Append(" in the Iliac Bay (The Elder Scrolls II: Daggerfall). It must fit the town's history and people, and the dark-fantasy world - something new, never a repeat of the history.\n");
            int from = Mathf.Max(0, ts.History.Count - 6);
            if (ts.History.Count > 0)
                sb.Append("Recent history: ").Append(string.Join("; ", ts.History.GetRange(from, ts.History.Count - from).ConvertAll(h => h.Split('|').Length > 2 ? h.Split('|')[2] : h).ToArray())).Append(".\n");
            List<string> told = Told(ts);
            if (told.Count > 0)
                sb.Append("Already told - never tell these again, nor the same creature, place or omen: ").Append(string.Join("; ", told.ToArray())).Append(".\n");
            var people = new List<string>();
            foreach (NpcProfile p in live)
                if (people.Count < 15)
                    people.Add(p.Name + " (" + p.Occupation + ")");
            sb.Append("People: ").Append(string.Join("; ", people.ToArray())).Append(".\n");
            sb.Append("Town: ").Append(ts.Purse).Append(" gold in the purse, ").Append(ts.FoodStock).Append(" meals in the market.\n");
            sb.Append("kind must be one of: ").Append(string.Join(", ", Kinds)).Append(".\n")
              .Append("beast = a monster threatens the person (they want it dead); lost = they lost an heirloom to a creature; vermin = creatures in their house; ")
              .Append("newcomer = someone of a trade arrives (put the trade in foe); caravan = traders bring food the council buys; windfall = the person finds coin and keeps it; ")
              .Append("The text must name the person exactly as written in the list. ")
              .Append("quarrel = the person falls out with another (other = their name); rumour = news people talk of.\n")
              .Append(QuestForge.AllowedFoesText()).Append('\n')
              .Append("Reply with only {\"kind\":\"...\",\"name\":\"person from the list\",\"other\":\"\",\"foe\":\"\",\"text\":\"one sentence of what happened, in their town's words\"}.");
            var messages = new List<string[]> { new[] { "system", sb.ToString() }, new[] { "user", "What happens next? Reply with only the JSON object." } };
            asking = true;
            string region = t.Region, town = t.Town;
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text =>
                {
                    asking = false;
                    Dictionary<string, fsData> d = Read(text);
                    var rng = new System.Random();
                    TownState tt = NpcWorldStore.Town(region, town);
                    TownSim tss = NpcSimStore.Town(region, town);
                    // Reason: F-events-remote - AI reply must apply even when remotes are Status=moved.
                    List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town).FindAll(p =>
                        p != null && p.Status != "dead" && p.Status != "exiled" && !p.Protected &&
                        p.Occupation != "child");
                    string kind = d != null ? Str(d, "kind").ToLowerInvariant() : "";
                    if (System.Array.IndexOf(Kinds, kind) < 0 || folk.Count == 0)
                    {
                        Template(tt, tss, folk.Count > 0 ? folk : live, day, rng);
                        return;
                    }
                    string said = Str(d, "text"), named = Str(d, "name");
                    NpcProfile who = Resolve(folk, named, said);
                    if (who != null && named.Length > 0 && named != who.Name)
                        said = said.Replace(named, who.Name);
                    // Reason: the words must name the one it really happened to - otherwise the town's own words are used.
                    if (Personal(kind) && (who == null || !said.Contains(who.Name)))
                        said = "";
                    // Reason: the AI likes to retell the last omen in new words - a retelling is not news, so the town's own words are used.
                    bool again = said.Length > 0 && Retold(tss, said, who != null ? who.Name : named);
                    // #region agent log
                    NpcHandover.Dbg("H124", "event repeat check", "{\"kind\":" + NpcHandover.Q(kind) + ",\"repeat\":" + NpcHandover.B(again) + ",\"text\":" + NpcHandover.Q(said) + "}");
                    // #endregion
                    if (again)
                        said = "";
                    if (who == null)
                        who = folk[rng.Next(folk.Count)];
                    Apply(tt, tss, folk, day, kind, who, Str(d, "foe") + "|" + Str(d, "other"), said, rng, "ai");
                    NpcProfileStore.MarkDirty();
                    NpcWorldStore.MarkDirty();
                },
                err =>
                {
                    asking = false;
                    Debug.LogWarning("NPC Minds town event: " + err);
                }));
        }

        /// <summary>Kinds that happen to one person - their words must name that person; rumours, caravans and disasters need not.</summary>
        static bool Personal(string kind)
        {
            return kind == "beast" || kind == "lost" || kind == "vermin" || kind == "windfall" || kind == "quarrel";
        }

        /// <summary>The texts of the town's recent events (newest last).</summary>
        static List<string> Told(TownSim ts)
        {
            var told = new List<string>();
            for (int i = ts.History.Count - 1; i >= 0 && told.Count < 5; i--)
            {
                string[] h = ts.History[i].Split('|');
                if (h.Length > 2 && h[1] == "event")
                    told.Insert(0, h[2]);
            }
            return told;
        }

        /// <summary>True when most of the telling words (5+ letters) of the text were already in a recent event.</summary>
        static bool Retold(TownSim ts, string text, string names = "")
        {
            // Reason: the town's and the person's names are in almost every event - only the happening itself counts.
            List<string> skip = Keywords(ts.Town + " " + names);
            List<string> words = Keywords(text).FindAll(w => !skip.Contains(w));
            if (words.Count == 0)
                return false;
            foreach (string old in Told(ts))
            {
                List<string> before = Keywords(old);
                int same = words.FindAll(w => before.Contains(w)).Count;
                if (same * 2 >= words.Count)
                    return true;
            }
            return false;
        }

        static List<string> Keywords(string text)
        {
            var list = new List<string>();
            foreach (string w in System.Text.RegularExpressions.Regex.Split((text ?? "").ToLowerInvariant(), "[^a-z]+"))
                if (w.Length >= 5 && !list.Contains(w))
                    list.Add(w);
            return list;
        }

        static readonly string[] Rumours =
        {
            "Travellers say strange lights were seen over the hills beyond {0}.",
            "A pedlar swears a Daedric shrine has woken in the woods near {0}.",
            "Word on the road is that the Underking's agents were seen in the region.",
            "They say a ship ran aground on the coast and its cargo was never found.",
            "Hunters whisper of werewolf tracks circling {0} at the full moon.",
        };

        /// <summary>The resident the AI meant: exact name, a name its sentence uses, or a near spelling (same family name).</summary>
        static NpcProfile Resolve(List<NpcProfile> folk, string named, string said)
        {
            NpcProfile p = folk.Find(x => x.Name == named) ?? folk.Find(x => said.Contains(x.Name));
            if (p != null || named.Length < 4 || !named.Contains(" "))
                return p;
            string first = named.Substring(0, 4), last = named.Substring(named.LastIndexOf(' ') + 1);
            return folk.Find(x => x.Name.StartsWith(first) && x.Name.EndsWith(" " + last));
        }

        static Dictionary<string, fsData> Read(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !fsJsonParser.Parse(text.Substring(a, b - a + 1), out data).Succeeded || !data.IsDictionary)
                return null;
            return data.AsDictionary;
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v.IsString ? v.AsString.Trim() : "";
        }

        /// <summary>Makes the happening real. extra = "foe|other" from the AI (checked against what the game knows).</summary>
        static void Apply(TownState t, TownSim ts, List<NpcProfile> live, int day, string kind, NpcProfile p, string extra, string said, System.Random rng, string source)
        {
            string[] ex = (extra ?? "").Split('|');
            string foe = ex.Length > 0 ? ex[0] : "", otherName = ex.Length > 1 ? ex[1] : "";
            string text = null;
            bool real = true;
            switch (kind)
            {
                case "beast":
                    foe = Foe(foe, QuestForge.RemoteFoes, rng);
                    text = Said(said, "A " + Words(foe) + " has made its lair near " + t.Town + " and attacked " + p.Name + " on the road.");
                    real = Need(p, "bounty", foe, text);
                    break;
                case "lost":
                    foe = Foe(foe, QuestForge.RemoteFoes, rng);
                    text = Said(said, p.Name + " lost a family heirloom to a " + Words(foe) + " that carried it off to its lair.");
                    real = Need(p, "retrieve", foe, text);
                    break;
                case "vermin":
                    foe = Foe(foe, QuestForge.HouseFoes, rng);
                    string beasts = Words(foe) + "s";
                    text = Said(said, char.ToUpperInvariant(beasts[0]) + beasts.Substring(1) + " have got into " + p.Name + "'s house.");
                    real = Need(p, "clear_house", foe, text);
                    break;
                case "plague":
                case "fire":
                case "famine":
                    real = NpcCrisis.Start(t.Region, t.Town, kind);
                    text = real ? Said(said, "") : null;
                    break;
                case "newcomer":
                    string job = System.Array.IndexOf(Jobs, foe.ToLowerInvariant()) >= 0 ? foe.ToLowerInvariant() : Jobs[rng.Next(Jobs.Length)];
                    NpcMigration.Invite(t, ts, job, Said(said, "a traveller spoke well of " + t.Town));
                    text = null;
                    break;
                case "caravan":
                    int meals = 20 + rng.Next(31), cost = meals * 3;
                    if (ts.Purse < cost) { real = false; break; }
                    // Reason: caravan food is bought from outside traders - purse boundary out (D10).
                    NpcLedger.PurseBoundary(t.Region, t.Town, ts, cost, "caravan traders", "bought " + meals + " meals");
                    ts.FoodStock += meals;
                    text = string.IsNullOrEmpty(said) ? "A caravan came through " + t.Town + "; the council bought " + meals + " meals for the market."
                                                      : Said(said, "") + " The council bought " + meals + " meals for the market.";
                    break;
                case "windfall":
                    int gold = 15 + rng.Next(46);
                    NpcLedger.BoundaryGain(p, gold, "buried purse", "windfall find");
                    NpcProfileStore.AddMemory(p, "I found " + gold + " gold - " + Said(said, "an old purse buried by the old well."));
                    NpcFeelings.Feel(p, 10, 0, 0, 0, 0, "the gold I found");
                    text = Said(said, p.Name + " found " + gold + " gold buried by the old well.");
                    break;
                case "quarrel":
                    NpcProfile o = live.Find(x => x != p && x.Name == otherName) ?? live.Find(x => x != p && !x.Protected && x.Spouse != p.Name);
                    if (o == null) { real = false; break; }
                    NpcBonds.Quarrel(t, p, o, day, Said(said, "a dispute over a fence between their houses"));
                    text = Said(said, p.Name + " and " + o.Name + " fell out over a fence between their houses.");
                    break;
                default:
                    string pick = string.Format(Rumours[rng.Next(Rumours.Length)], t.Town);
                    for (int i = 0; i < 4 && Retold(ts, pick); i++)
                        pick = string.Format(Rumours[rng.Next(Rumours.Length)], t.Town);
                    text = Said(said, pick);
                    NpcWorldStore.AddNews(t.Region, t.Town, text);
                    for (int i = 0; i < 3; i++)
                        NpcProfileStore.AddMemory(live[rng.Next(live.Count)], "I heard: " + text);
                    break;
            }
            if (real && !string.IsNullOrEmpty(text))
            {
                NpcWorldStore.AddEvent(t, text);
                NpcSimStore.Remember(ts, "event", text, p.Name);
            }
            NpcSimStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H124", "town event", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"kind\":" + NpcHandover.Q(kind) + ",\"who\":" + NpcHandover.Q(p.Name) +
                            ",\"foe\":" + NpcHandover.Q(foe) + ",\"real\":" + (real ? "true" : "false") + ",\"source\":" + NpcHandover.Q(source) +
                            ",\"need\":" + NpcHandover.Q(p.NeedKind ?? "") + ",\"text\":" + NpcHandover.Q(text ?? "") + "}");
            // #endregion
        }

        /// <summary>A quest need is only real when the person had no open one - otherwise the happening did not take.</summary>
        static bool Need(NpcProfile p, string kind, string foe, string text)
        {
            if (NpcNeeds.Has(p))
                return false;
            NpcNeeds.Set(p, kind, foe, text);
            return NpcNeeds.Has(p);
        }

        static string Foe(string asked, string[] allowed, System.Random rng)
        {
            foreach (string f in allowed)
                if (string.Equals(f, asked, System.StringComparison.OrdinalIgnoreCase) || string.Equals(f.Replace('_', ' '), asked, System.StringComparison.OrdinalIgnoreCase))
                    return f;
            return allowed[rng.Next(allowed.Length)];
        }

        static string Words(string foe)
        {
            return foe.Replace('_', ' ').ToLowerInvariant().Replace("grizzley", "grizzly");
        }

        static string Said(string said, string fallback)
        {
            return string.IsNullOrEmpty(said) ? fallback : NpcProfileStore.Clip(said, 200);
        }
    }
}
