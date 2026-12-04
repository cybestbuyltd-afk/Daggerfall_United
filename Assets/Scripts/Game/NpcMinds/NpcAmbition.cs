// NPC Minds - a dream that comes true changes a life for real. The AI says what the person becomes (any goal: a guild
// member, a healer, a master, a crook...), and the game applies it: new occupation, a title, a next ambition that builds
// on it (apprentice -> member -> master), and the town and the journal know. Without the AI the dream still counts.
// T3.07: lasting value/fear/aim text; ambitious folk seed a real own-deed plan from their aim every week or so.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FullSerializer;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAmbition
    {
        const int AimGapDays = 7, AimAmbition = 50;

        static readonly System.Text.RegularExpressions.Regex GuildWords = new System.Text.RegularExpressions.Regex(
            @"\b(fighters?|mages?|thie(f|ves)|knights?|dark\s+brotherhood|merchants?)'?\s+guild\b|\btemple\s+of\s+\w+|\border\s+of\s+(the\s+)?\w+|\b(fighters?|mages?)\s+guild\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Called when a dream comes true; the change lands when the answer arrives.</summary>
        public static void Become(NpcProfile p, TownState t, string dream, bool helped)
        {
            // Reason: membership is real even without the AI - a dream that names a guild makes them part of it.
            var m = GuildWords.Match(dream ?? "");
            if (p != null && m.Success && string.IsNullOrEmpty(p.Guild))
                p.Guild = Canon(m.Value);
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (p == null || !s.AiEnabled || !NpcMindsConfig.HasKey)
                return;
            var messages = new List<string[]>
            {
                new[] { "system", Prompt(p, dream, helped) },
                new[] { "user", "Say what changes now. Reply with only the JSON object." },
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text => Apply(p, t, dream, text),
                err => Debug.LogWarning("NPC Minds ambition: " + err)));
        }

        const string HouseValue = "feed my household well", KinValue = "honour my trade and kin";
        const string FarmValue = "a full barn and a good harvest", FishValue = "a good catch and a sound boat";

        /// <summary>What a person with no kin on record holds dear: their own strongest side, else good work.</summary>
        static string OwnValue(LifeState l)
        {
            if (l.Honesty >= 62) return "an honest name and honest work";
            if (l.Curiosity >= 62) return "learning how things are made and done";
            if (l.Sociability >= 62) return "good company and a good name among neighbours";
            if (l.Generosity >= 62) return "being of use to my neighbours";
            if (l.Patience >= 62) return "a quiet life and work done properly";
            return "good work done well";
        }

        /// <summary>Reason: T3.07 - fill lasting value/fear/aim once from who they are.</summary>
        public static void SeedDrive(NpcProfile p, LifeState l)
        {
            // Reason: L15 - no value, fear or aim in life is made up for the player's council record.
            if (p == null || l == null || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return;
            // Reason: "feed my household well" and "honour my trade and kin" were what nearly everybody valued, also
            // people with no household and no kin on record - the talk then had them all providing for a family.
            // A value that names a household or kin is kept only by a person the records give one.
            string job = (p.Occupation ?? "").ToLowerInvariant();
            // Nor does somebody who left the field or the boat for another trade still live for the harvest or the catch.
            if ((l.DriveValue == HouseValue && NpcKinFacts.Dependents(p) == 0) || (l.DriveValue == KinValue && !NpcKinFacts.HasKin(p)) ||
                (l.DriveValue == FarmValue && job != "farmer") || (l.DriveValue == FishValue && job != "fisher"))
                l.DriveValue = "";
            if (!string.IsNullOrEmpty(l.DriveAim) && !string.IsNullOrEmpty(l.DriveValue) && !string.IsNullOrEmpty(l.DriveFear))
                return;
            string per = (p.Personality ?? "").ToLowerInvariant();
            if (string.IsNullOrEmpty(l.DriveValue))
            {
                if (job == "priest" || job == "healer" || per.Contains("pious"))
                    l.DriveValue = "care for the sick and the faith";
                else if (job == "guard" || job == "adventurer" || per.Contains("brave"))
                    l.DriveValue = "keep the streets safe";
                else if (job == "merchant" || job == "banker" || per.Contains("greedy"))
                    l.DriveValue = "build wealth and standing";
                else if (job == "farmer" || job == "fisher")
                    l.DriveValue = NpcKinFacts.Dependents(p) > 0 ? HouseValue : job == "farmer" ? FarmValue : FishValue;
                else
                    l.DriveValue = NpcKinFacts.HasKin(p) ? KinValue : OwnValue(l);
            }
            if (string.IsNullOrEmpty(l.DriveFear))
            {
                if (per.Contains("cautious") || per.Contains("timid") || l.Caution >= 60)
                    l.DriveFear = "bandits on the road and empty cupboards";
                else if (job == "thief" || per.Contains("sly"))
                    l.DriveFear = "the watch catching me";
                else
                    l.DriveFear = "shame before my neighbours";
            }
            if (string.IsNullOrEmpty(l.DriveAim))
            {
                if (l.Ambition >= 60 || job == "merchant")
                    l.DriveAim = "open a stall of my own";
                else if (job == "guard" || job == "adventurer")
                    l.DriveAim = "earn a name as a trusted watchman";
                else if (job == "priest" || job == "healer")
                    l.DriveAim = "serve at the temple as a known healer";
                else
                    l.DriveAim = "be known for skill at my trade";
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>F-ambition-aim: among eligible adults, prefer highest Ambition.</summary>
        public static NpcProfile AmongAimers(List<NpcProfile> folk, int day)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                // Reason: F-ambition-remote - remotes are often Status=moved; CanAct would starve aim→plan forever.
                if (p == null || p.Status == "dead" || p.Status == "exiled" || p.Occupation == "child")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.Ambition < AimAmbition || NpcPlan.Of(p.Key) != null || HasOwnDeed(p.Key))
                    continue;
                if (l.AimDay >= 0 && day - l.AimDay < AimGapDays)
                    continue;
                // Reason: F-ambition-aim — first Find ignored Ambition ranking.
                if (l.Ambition > bestScore)
                {
                    bestScore = l.Ambition;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Town day: once a week, the most ambitious free adult may turn their aim into a plan.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null)
                return;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x != null && x.Status != "dead" && x.Status != "exiled")
                    SeedDrive(x, NpcSimStore.Life(x));
            }
            NpcProfile p = AmongAimers(folk, day);
            if (p == null || (rng != null && rng.Next(3) != 0))
                return;
            BeginAimPlan(t, p, NpcSimStore.Life(p), day);
        }

        /// <summary>F-ambition-remote: remote adults get DriveAim→Goal; at most OwnCap live Begin plans.</summary>
        public static int HealAimTowns(string hereR, string hereT)
        {
            int n = 0, aimed = 0, began = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            // Reason: prior heal Begin'd every remote and flooded OwnDeeds past MaxOwnDeeds=3.
            TrimExcessAimDeeds();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                // Reason: F-ambition-aim — first Find ignored Ambition; Among picks the hungriest.
                NpcProfile p = AmongAimers(folk, day);
                if (p == null)
                {
                    p = folk.Find(x => x != null && x.Status != "dead" && x.Status != "exiled" &&
                        x.Occupation != "child" && NpcPlan.Of(x.Key) == null && !HasOwnDeed(x.Key));
                }
                if (p == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                LifeState l = NpcSimStore.Life(p);
                SeedDrive(p, l);
                l.Ambition = Mathf.Max(l.Ambition, AimAmbition + 10);
                l.AimDay = day;
                string aim = string.IsNullOrEmpty(l.DriveAim) ? "advance my standing" : l.DriveAim;
                p.Goal = NpcProfileStore.Clip(aim, 120);
                p.GoalProgress = Mathf.Max(p.GoalProgress, 15);
                NpcProfileStore.AddMemory(p, "My lasting aim is to " + aim + ".");
                if (NpcAgentTick.OwnRoom())
                {
                    BeginAimPlan(ot, p, l, day);
                    began++;
                }
                else if (ot != null)
                    NpcWorldStore.Record(ot, p.Name + " set a lasting aim: " + NpcWords.Third(aim) + ".");
                aimed++;
                if (sample.Length == 0)
                    sample = ots.Town + " " + p.Name + " " + (p.Goal ?? "");
            }
            if (aimed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
                NpcHabits.MarkDirty();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "ambition_remote_test.txt"),
                    "towns=" + n + " aimed=" + aimed + " began=" + began + " sample=" + sample +
                    " ok=" + (aimed > 0));
            }
            catch { }
            return aimed;
        }

        static void TrimExcessAimDeeds()
        {
            if (NpcHabits.State == null || NpcHabits.State.OwnDeeds == null)
                return;
            int cap = NpcAgentTick.OwnCap;
            if (NpcHabits.State.OwnDeeds.Count <= cap)
                return;
            // Reason: drop oldest ambition deeds first so agent room reopens after a flood heal.
            for (int i = NpcHabits.State.OwnDeeds.Count - 1; i >= 0 && NpcHabits.State.OwnDeeds.Count > cap; i--)
            {
                ActivePlan o = NpcHabits.State.OwnDeeds[i];
                if (o != null && o.Source == "ambition")
                    NpcHabits.State.OwnDeeds.RemoveAt(i);
            }
            while (NpcHabits.State.OwnDeeds.Count > cap)
                NpcHabits.State.OwnDeeds.RemoveAt(0);
            NpcHabits.MarkDirty();
        }

        static bool HasOwnDeed(string key)
        {
            if (NpcHabits.State == null || NpcHabits.State.OwnDeeds == null)
                return false;
            foreach (ActivePlan o in NpcHabits.State.OwnDeeds)
                if (o != null && o.OwnerKey == key)
                    return true;
            return false;
        }

        static void BeginAimPlan(TownState t, NpcProfile p, LifeState l, int day)
        {
            string aim = string.IsNullOrEmpty(l.DriveAim) ? "advance my standing" : l.DriveAim;
            p.Goal = NpcProfileStore.Clip(aim, 120);
            p.GoalProgress = Mathf.Max(p.GoalProgress, 15);
            l.AimDay = day;
            var plan = new ActivePlan
            {
                Goal = NpcWords.Third(p.Goal), // Reason: the plan's name is read by others ("X set out to ...")
                Source = "ambition",
                Situation = "aim: " + aim + "; fear: " + l.DriveFear
            };
            plan.Steps.Add(new PlanStep { Do = "spread", Text = "I mean to " + aim });
            plan.Steps.Add(new PlanStep { Do = "go", Place = "the town square" });
            NpcAgentTick.Begin(p, plan, "ambition", plan.Situation);
            NpcProfileStore.AddMemory(p, "My lasting aim is to " + aim + ". I value " + l.DriveValue +
                " and I fear " + l.DriveFear + ".");
            if (t != null)
                NpcWorldStore.Record(t, p.Name + " set a plan toward: " + NpcWords.Third(aim) + ".");
            NpcSimStore.MarkDirty();
        }

        /// <summary>Prompt lines: lasting value, fear and aim.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            SeedDrive(p, l);
            sb.Append("You value: ").Append(l.DriveValue).Append(". You fear: ").Append(l.DriveFear)
              .Append(". Your long aim: ").Append(l.DriveAim).Append(".\n");
        }

        /// <summary>T3.07 chord: drive seeded; ambition week creates Goal + own plan.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            string result = "ambition ok=False";
            try
            {
                NpcProfile p = folk != null ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                if (t == null || p == null)
                {
                    result = "ambition ok=False need folk";
                    return WriteTest(result);
                }
                LifeState l = NpcSimStore.Life(p);
                l.DriveValue = l.DriveFear = l.DriveAim = "";
                SeedDrive(p, l);
                bool seeded = l.DriveValue.Length > 0 && l.DriveFear.Length > 0 && l.DriveAim.Length > 0;
                l.Ambition = 70;
                l.AimDay = -1;
                ActivePlan was = NpcPlan.Of(p.Key);
                if (was != null)
                    NpcHabits.State.OwnDeeds.RemoveAll(x => x != null && x.OwnerKey == p.Key);
                BeginAimPlan(t, p, l, NpcWorldStore.Today());
                bool aimed = p.Goal == l.DriveAim || (p.Goal != null && p.Goal.Contains(l.DriveAim.Substring(0, Math.Min(12, l.DriveAim.Length))));
                ActivePlan plan = null;
                foreach (ActivePlan o in NpcHabits.State.OwnDeeds)
                    if (o != null && o.OwnerKey == p.Key && o.Source == "ambition")
                    { plan = o; break; }
                bool planned = plan != null && plan.Steps.Count >= 1;
                bool ok = seeded && aimed && planned && l.AimDay >= 0;
                if (plan != null)
                    NpcHabits.State.OwnDeeds.Remove(plan);
                result = "ambition seeded=" + seeded + " aimed=" + aimed + " planned=" + planned + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "ambition ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteTest(result);
        }

        static string WriteTest(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "ambition_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>One change, once. "since open their own shop" was being pasted on every time the dream landed.</summary>
        static void Grew(NpcProfile p, string dream, bool dark)
        {
            string tail = NpcWords.Third(dream);
            if (string.IsNullOrEmpty(tail))
                return;
            if (!tail.StartsWith("they ", System.StringComparison.OrdinalIgnoreCase))
                tail = "they managed to " + tail;
            string have = p.Personality ?? "";
            if (have.IndexOf(tail, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return;
            string bit = (dark ? "hardened and ruthless since " : "proud and generous since ") + tail;
            p.Personality = NpcProfileStore.Clip(have.Length == 0 ? bit : have + ", " + bit, 200);
        }

        static string Prompt(NpcProfile p, string dream, bool helped)
        {
            var sb = new StringBuilder();
            sb.Append("In the Daggerfall world, ").Append(p.Name).Append(" (").Append(p.Race).Append(", ").Append(p.Occupation)
              .Append(", personality: ").Append(p.Personality).Append(") of ").Append(p.Town).Append(" has just managed to ").Append(dream)
              .Append(helped ? ", with the stranger's help" : "").Append(".\n")
              .Append("Decide what really changes in their life, true to who they are and to Daggerfall (guilds, temples, knightly orders, ")
              .Append("trades, nobles, thieves and dark brotherhoods). Their path may turn good or dark.\n")
              .Append("Reply JSON: {\"occupation\":\"their work now, 1-3 words\",\"title\":\"a rank or title, or empty\",")
              .Append("\"guild\":\"a real Daggerfall guild, knightly order or temple they now belong to (e.g. The Fighters Guild), or empty\",")
              .Append("\"path\":\"good|neutral|dark\",")
              .Append("\"next_goal\":\"their next ambition, building on this (a higher rank, a bigger deed), lower case, short\"}");
            return sb.ToString();
        }

        static void Apply(NpcProfile p, TownState t, string dream, string text)
        {
            fsData data;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            if (a < 0 || b <= a || !NpcJsonSafe.Parse(text.Substring(a, b - a + 1), out data) || !data.IsDictionary)
                return;
            Dictionary<string, fsData> d = data.AsDictionary;
            string job = Str(d, "occupation"), title = Str(d, "title"), path = Str(d, "path").ToLowerInvariant(),
                   next = Str(d, "next_goal"), guild = Str(d, "guild");
            if (Canon(guild).Length > 0)
                p.Guild = Canon(guild);
            if (job.Length > 0)
                p.Occupation = NpcProfileStore.Clip(job.ToLowerInvariant(), 40);
            if (title.Length > 0)
                p.Bio = NpcProfileStore.Clip((p.Bio ?? "") + " Now " + title + ".", 600);
            if (path == "dark" || path == "good")
                Grew(p, dream, path == "dark");
            if (next.Length > 0)
            {
                p.Goal = NpcProfileStore.Clip(next, 120);
                p.GoalProgress = 5;
                LifeState l = NpcSimStore.Life(p);
                l.DriveAim = p.Goal;
            }
            string line = p.Name + " is now " + (title.Length > 0 ? title : NpcWords.A(p.Occupation)) +
                          (string.IsNullOrEmpty(p.Guild) ? "" : " of " + p.Guild) + ".";
            NpcWorldStore.Record(t, line + (next.Length > 0 ? " Next, " + p.Name + " hopes to " + NpcWords.Third(p.Goal) + "." : ""));
            NpcWorldStore.AddNews(p.Region, p.Town, line);
            NpcWorldStore.AddGossip(t, line, 4);
            NpcProfileStore.AddMemory(p, "My life changed: I am now " + (title.Length > 0 ? title : NpcWords.A(p.Occupation)) + ". Next I want to " + NpcWords.First(p.Goal) + ".");
            NpcHandover.Dbg("H28", "ambition applied", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"job\":" + NpcHandover.Q(p.Occupation) + ",\"title\":" + NpcHandover.Q(title) + ",\"path\":" + NpcHandover.Q(path) + ",\"next\":" + NpcHandover.Q(p.Goal) + "}");
            NpcProfileStore.MarkDirty(); // Reason: ambition apply runs in Day and chord Test; defer dump.
            NpcWorldStore.MarkDirty();
        }

        static readonly string[] RealGuilds =
        {
            "The Fighters Guild", "The Mages Guild", "The Thieves Guild", "The Dark Brotherhood",
            "The Order of the Hour", "The Knights of the Dragon", "The Knights of the Rose", "The Order of the Raven",
            "The Knights of the Wheel", "The Knights of the Owl", "The Order of the Candle", "The Knights of the Flame",
            "The Temple of Arkay", "The Temple of Dibella", "The Temple of Julianos", "The Temple of Kynareth",
            "The Temple of Mara", "The Temple of Stendarr", "The Temple of Zenithar", "The Temple of Akatosh",
        };

        static string Canon(string name)
        {
            string n = System.Text.RegularExpressions.Regex.Replace((name ?? "").ToLowerInvariant(), @"[^a-z ]", " ");
            n = System.Text.RegularExpressions.Regex.Replace(n, @"\b(the|s)\b|\s+", " ").Trim();
            n = n.Replace("fighter ", "fighters ").Replace("mage ", "mages ").Replace("thief ", "thieves ").Replace("knight ", "knights ");
            if (n.Length == 0)
                return "";
            foreach (string g in RealGuilds)
            {
                string k = System.Text.RegularExpressions.Regex.Replace(g.ToLowerInvariant(), @"\bthe\b", " ");
                k = System.Text.RegularExpressions.Regex.Replace(k, @"\s+", " ").Trim();
                if (n.Contains(k))
                    return g;
            }
            return "";
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString.Trim() : "";
        }
    }
}
