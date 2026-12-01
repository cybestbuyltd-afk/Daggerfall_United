// NPC Minds - habits: every deed an NPC really carried out is kept as a reusable action template. What set it off,
// the steps, how often it worked and what it taught them. A habit that worked is copied into the town's shared
// library so others can try it; one that failed twice is avoided. Stored per character in NpcMinds/Habits/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class ActionTemplate
    {
        public string Id = "";
        public string OwnerKey = "";      // "" = the town's shared habit
        public string OwnerName = "";
        public string Region = "";
        public string Town = "";
        public string Source = "player_asked";   // player_asked | feeling | need
        public string Situation = "";     // the words or feeling that set it off
        public int MinFear, MinAnger;     // feeling gates for habits set off by a feeling
        public string Goal = "";
        public string Outcome = "";
        public bool OwnerComes;
        public List<PlanStep> Steps = new List<PlanStep>();
        public List<string> PlaceKinds = new List<string>();   // per step: "tavern", "temple"... to find the same kind elsewhere
        public int Uses, Wins, Losses;
        public string Lesson = "";        // how it went the last time
        public int FeelJoy, FeelAnger, FeelFear;   // how it changed the owner's feelings
        public int LastDay;

        /// <summary>Tried at least twice and never worked: they learned not to do it that way.</summary>
        public bool Avoided() { return Losses >= 2 && Wins == 0; }

        /// <summary>T3.08: one recent failure cools the habit off for a few days before retry.</summary>
        public bool CoolingOff(int today, int days)
        {
            return Losses > Wins && today - LastDay >= 0 && today - LastDay < days;
        }

        public float WinRate() { return (Wins + 1f) / (Uses + 2f); }
    }

    [Serializable]
    public class HabitState
    {
        public List<ActionTemplate> Habits = new List<ActionTemplate>();
        public List<ActivePlan> OwnDeeds = new List<ActivePlan>();   // deeds NPCs set out on by themselves
        public int LastAgentMinute = -1;
        public int LastAgentAiMinute = -1;
        public int NextId = 1;
        public List<string> Acted = new List<string>();   // "key|day" - who already set out on a deed of their own that day
    }

    public static class NpcHabits
    {
        const int MaxPerNpc = 12, MaxPerTown = 40;
        const float SameHabit = 0.5f;

        static readonly fsSerializer Serializer = ModManager._serializer;
        static HabitState state;
        static string loadedFor;
        static bool dirty;

        static readonly HashSet<string> Stop = new HashSet<string>
        {
            "please", "could", "would", "will", "shall", "them", "they", "their", "that", "this", "with", "what", "then", "there",
            "here", "have", "your", "from", "about", "want", "need", "were", "when", "where", "which", "while", "some", "just",
            "also", "into", "than", "very", "much", "more", "after", "before", "stranger", "right", "away", "back",
        };

        static string StorePath
        {
            get
            {
                string dir = Path.Combine(NpcMindsConfig.Directory, "Habits");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return Path.Combine(dir, NpcProfileStore.Sanitize(NpcProfileStore.StoreName()) + ".json");
            }
        }

        public static HabitState State
        {
            get
            {
                EnsureLoaded();
                return state;
            }
        }

        static void EnsureLoaded()
        {
            string who = NpcProfileStore.StoreName();
            if (state != null && loadedFor == who)
                return;
            loadedFor = who;
            dirty = false;   // Reason: what was unsaved belonged to the game that was left, not to this one.
            state = new HabitState();
            try
            {
                fsData data;
                if (File.Exists(StorePath) && fsJsonParser.Parse(File.ReadAllText(StorePath), out data).Succeeded)
                {
                    HabitState loaded = null;
                    if (Serializer.TryDeserialize(data, ref loaded).Succeeded && loaded != null)
                        state = loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds habits load: " + ex.Message);
            }
            nextSaveAt = Time.realtimeSinceStartup + 45f;
        }

        /// <summary>Test sandbox: write RAM to disk now and return that file.</summary>
        public static string SnapshotPath()
        {
            Save();
            return StorePath;
        }
        public static string FilePath { get { return StorePath; } }

        /// <summary>Test sandbox: forget RAM so the next read loads the restored file.</summary>
        public static void DropCache()
        {
            state = null;
            loadedFor = null;
            dirty = false;
        }

        public static void Save()
        {
            EnsureLoaded();
            try
            {
                fsData data;
                Serializer.TrySerialize(state, out data);
                File.WriteAllText(StorePath, fsJsonPrinter.CompressedJson(data));
                dirty = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds habits save: " + ex.Message);
            }
        }

        /// <summary>After a load: the habits as they were in that save (null in older saves: left as they are).</summary>
        public static void Restore(HabitState saved)
        {
            if (saved == null)
                return;
            EnsureLoaded();
            state = saved;
            Save();
        }

        static float nextSaveAt;

        public static void SaveIfDirty()
        {
            if (!dirty || Time.realtimeSinceStartup < nextSaveAt)
                return;
            nextSaveAt = Time.realtimeSinceStartup + 45f;
            Save();
        }

        /// <summary>Chord/heal end: write deferred FromCycle habits now (ignore 45s throttle).</summary>
        public static void FlushDirty()
        {
            if (!dirty) return;
            nextSaveAt = 0f;
            Save();
        }

        public static void MarkDirty()
        {
            dirty = true;
        }

        /// <summary>Clean start for this character: habits and own deeds forgotten, the old file kept in Backup\.</summary>
        public static void ForgetAll()
        {
            EnsureLoaded();
            NpcProfileStore.BackupFile(StorePath);
            state = new HabitState();
            Save();
        }

        public static List<ActionTemplate> Of(NpcProfile p)
        {
            return State.Habits.FindAll(h => h.OwnerKey == p.Key);
        }

        public static List<ActionTemplate> TownLibrary(string region, string town)
        {
            return State.Habits.FindAll(h => h.OwnerKey.Length == 0 && h.Region == region && h.Town == town);
        }

        /// <summary>A plan begins: how the owner feels now and what set it off, so its end can teach them.</summary>
        public static void Started(ActivePlan plan, NpcProfile owner, string line)
        {
            if (plan == null || owner == null)
                return;
            plan.StartJoy = owner.Joy;
            plan.StartAnger = owner.Anger;
            plan.StartFear = owner.Fear;
            if (plan.Source.Length == 0)
                plan.Source = "player_asked";
            if (plan.Situation.Length == 0)
                plan.Situation = NpcProfileStore.Clip(line ?? "", 160);
        }

        /// <summary>True when a successful cycle habit matches goal fragment (Wins&gt;0, not avoided).</summary>
        public static bool HasCycleWin(NpcProfile p, string goalPart)
        {
            if (p == null || string.IsNullOrEmpty(goalPart)) return false;
            List<ActionTemplate> mine = Of(p);
            for (int i = 0; i < mine.Count; i++)
            {
                ActionTemplate h = mine[i];
                if (h == null || h.Source != "cycle" || h.Avoided() || h.Wins < 1)
                    continue;
                if (h.Goal != null && h.Goal.IndexOf(goalPart, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>F-cycle-habit: PersonCycle deed becomes a reusable habit without a full ActivePlan.</summary>
        /// <param name="deferSave">Reason: chord heals call FromCycle dozens of times — batch disk via SaveIfDirty.</param>
        public static ActionTemplate FromCycle(NpcProfile p, string situation, string goal, bool success, bool deferSave)
        {
            if (p == null || string.IsNullOrEmpty(goal))
                return null;
            string g = NpcProfileStore.Clip(goal, 80);
            ActionTemplate h = null;
            List<ActionTemplate> mine = Of(p);
            for (int i = 0; i < mine.Count; i++)
            {
                ActionTemplate x = mine[i];
                if (x == null || x.Source != "cycle") continue;
                if (string.Equals(x.Goal, g, StringComparison.OrdinalIgnoreCase))
                {
                    h = x;
                    break;
                }
            }
            if (h == null)
            {
                h = new ActionTemplate
                {
                    Id = "h" + (State.NextId++),
                    OwnerKey = p.Key,
                    OwnerName = p.Name,
                    Region = p.Region,
                    Town = p.Town,
                    Source = "cycle",
                    Situation = NpcProfileStore.Clip(situation ?? "", 160),
                    Goal = g,
                };
                State.Habits.Add(h);
            }
            h.Uses++;
            if (success) h.Wins++; else h.Losses++;
            h.LastDay = NpcProfileStore.CurrentDay();
            h.Lesson = success ? "It worked when I " + g + "." : "It failed when I tried to " + g + ".";
            Trim(p.Key, p.Region, p.Town);
            dirty = true;
            if (!deferSave)
                Save();
            return h;
        }

        /// <summary>Live PersonCycle path — deferSave false so a single deed persists immediately.</summary>
        public static ActionTemplate FromCycle(NpcProfile p, string situation, string goal, bool success)
        {
            return FromCycle(p, situation, goal, success, false);
        }

        /// <summary>A plan ended: the owner's habit for it is made or updated, and a success is shared with the town.</summary>
        public static void Learn(ActivePlan plan, bool success, string summary)
        {
            NpcProfile owner = plan != null ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
            if (owner == null || !Worth(plan))
                return;
            ActionTemplate h = State.Habits.Find(x => x.Id == plan.HabitId && x.OwnerKey == owner.Key) ?? Same(Of(owner), plan);
            bool isNew = h == null;
            if (isNew)
            {
                h = FromPlan(plan, owner.Key, owner.Name);
                State.Habits.Add(h);
            }
            bool wasAvoided = h.Avoided();
            h.Uses++;
            if (success) h.Wins++; else h.Losses++;
            h.Lesson = NpcProfileStore.Clip(summary ?? "", 200);
            h.FeelJoy = owner.Joy - plan.StartJoy;
            h.FeelAnger = owner.Anger - plan.StartAnger;
            h.FeelFear = owner.Fear - plan.StartFear;
            h.LastDay = NpcProfileStore.CurrentDay();
            if (h.Avoided() && !wasAvoided)
                NpcProfileStore.AddMemory(owner, "I tried to " + h.Goal + " more than once and it never worked - I will not do it that way again.");
            else if (success && h.Wins == 1)
                NpcProfileStore.AddMemory(owner, "I learned that this helps when I want to " + h.Goal + ": " + NpcProfileStore.Clip(NpcPlan.Steps(plan), 120).TrimEnd('.') + ".");
            if (success)
                Share(h, plan);
            Trim(owner.Key, plan.Region, plan.Town);
            dirty = true;
            Save();
            // #region agent log
            NpcHandover.Dbg("H99", "habit learned", "{\"npc\":" + NpcHandover.Q(owner.Name) + ",\"id\":" + NpcHandover.Q(h.Id) + ",\"new\":" + NpcHandover.B(isNew) +
                ",\"goal\":" + NpcHandover.Q(h.Goal) + ",\"source\":" + NpcHandover.Q(h.Source) + ",\"uses\":" + h.Uses + ",\"wins\":" + h.Wins + ",\"losses\":" + h.Losses +
                ",\"avoid\":" + NpcHandover.B(h.Avoided()) + ",\"steps\":" + NpcHandover.Q(NpcPlan.Steps(plan)) + "}");
            // #endregion
        }

        /// <summary>A plan of only "come along" / "report back" taught nothing worth repeating.</summary>
        static bool Worth(ActivePlan plan)
        {
            foreach (PlanStep s in plan.Steps)
                if (s.Do != "report" && s.Do != "follow" && s.Do != "quest")
                    return true;
            return false;
        }

        static ActionTemplate Same(List<ActionTemplate> list, ActivePlan plan)
        {
            HashSet<string> goal = Words(plan.Goal + " " + plan.Situation);
            ActionTemplate best = null;
            float bestScore = SameHabit;
            foreach (ActionTemplate h in list)
            {
                float score = Overlap(goal, Words(h.Goal + " " + h.Situation));
                if (score >= bestScore)
                {
                    bestScore = score;
                    best = h;
                }
            }
            return best;
        }

        static ActionTemplate FromPlan(ActivePlan plan, string ownerKey, string ownerName)
        {
            var h = new ActionTemplate
            {
                Id = "h" + (State.NextId++),
                OwnerKey = ownerKey,
                OwnerName = ownerName,
                Region = plan.Region,
                Town = plan.Town,
                Source = plan.Source.Length > 0 ? plan.Source : "player_asked",
                Situation = plan.Situation,
                Goal = plan.Goal,
                Outcome = plan.Outcome,
                OwnerComes = plan.OwnerComes,
                MinFear = plan.Source == "feeling" && plan.StartFear >= 50 ? 50 : 0,
                MinAnger = plan.Source == "feeling" && plan.StartAnger >= 50 ? 50 : 0,
            };
            bool sameTown = DaggerfallWorkshop.Game.GameManager.Instance.PlayerGPS.CurrentLocation.Loaded &&
                            DaggerfallWorkshop.Game.GameManager.Instance.PlayerGPS.CurrentLocation.Name == plan.Town;
            foreach (PlanStep s in plan.Steps)
            {
                if (s.Do == "report" || s.Do == "quest")
                    continue;
                h.Steps.Add(Copy(s));
                h.PlaceKinds.Add(sameTown ? NpcTownGuide.KindOf(s.Building) : "");
            }
            return h;
        }

        /// <summary>A clean copy of a step: what to do, never how far it got.</summary>
        public static PlanStep Copy(PlanStep s)
        {
            return new PlanStep
            {
                Do = s.Do, Place = s.Place, Foe = s.Foe, Count = s.Count, Who = s.Who, Name = s.Name, Kind = s.Kind,
                Title = s.Title, Text = s.Text, Hour = s.Hour,
            };
        }

        /// <summary>What worked for one townsperson becomes something the whole town knows to try.</summary>
        static void Share(ActionTemplate h, ActivePlan plan)
        {
            List<ActionTemplate> town = TownLibrary(plan.Region, plan.Town);
            ActionTemplate shared = Same(town, plan);
            if (shared != null)
            {
                shared.Uses++;
                shared.Wins++;
                shared.Lesson = h.Lesson;
                shared.LastDay = h.LastDay;
                return;
            }
            ActionTemplate copy = FromPlan(plan, "", h.OwnerName);
            copy.Uses = 1;
            copy.Wins = 1;
            copy.Lesson = h.Lesson;
            copy.LastDay = h.LastDay;
            State.Habits.Add(copy);
        }

        /// <summary>Keeps each library small: the least useful, oldest habit goes first.</summary>
        static void Trim(string ownerKey, string region, string town)
        {
            TrimList(State.Habits.FindAll(h => h.OwnerKey == ownerKey), MaxPerNpc);
            TrimList(TownLibrary(region, town), MaxPerTown);
        }

        static void TrimList(List<ActionTemplate> list, int max)
        {
            if (list.Count <= max)
                return;
            list.Sort((a, b) => (a.WinRate() * 100 + a.LastDay).CompareTo(b.WinRate() * 100 + b.LastDay));
            for (int i = 0; i < list.Count - max; i++)
                State.Habits.Remove(list[i]);
        }

        /// <summary>Prompt lines: what they really did before and how it went - true, so they speak of it truthfully.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            List<ActionTemplate> mine = Of(p);
            if (mine.Count == 0)
                return;
            mine.Sort((a, b) => b.LastDay.CompareTo(a.LastDay));
            sb.Append("Things you really did before (true): ");
            for (int i = 0; i < mine.Count && i < 3; i++)
                sb.Append(i > 0 ? "; " : "").Append(mine[i].Goal).Append(" (worked ").Append(mine[i].Wins).Append(" of ").Append(mine[i].Uses)
                  .Append(mine[i].Avoided() ? ", you will not try it that way again" : "").Append(')');
            sb.Append(".\n");
            ActionTemplate last = mine[0];
            if (last.Lesson.Length > 0)
                sb.Append("What the last one taught you: ").Append(NpcProfileStore.Clip(last.Lesson, 160)).Append('\n');
        }

        /// <summary>Rows for the Bio & memories window.</summary>
        public static void BioRows(NpcProfile p, List<string> rows)
        {
            List<ActionTemplate> mine = Of(p);
            if (mine.Count == 0)
                return;
            mine.Sort((a, b) => b.LastDay.CompareTo(a.LastDay));
            rows.Add("");
            rows.Add("Habits (what they have really done):");
            for (int i = 0; i < mine.Count && i < 3; i++)
                rows.Add("- " + NpcProfileStore.Clip(mine[i].Goal, 60) + " - worked " + mine[i].Wins + "/" + mine[i].Uses + (mine[i].Avoided() ? " (avoids it now)" : ""));
        }

        /// <summary>The main words of a text, endings trimmed, so "warned the hunters" and "warn a hunter" match.</summary>
        public static HashSet<string> Words(string text)
        {
            var set = new HashSet<string>();
            if (string.IsNullOrEmpty(text))
                return set;
            string player = NpcProfileStore.PlayerName().ToLowerInvariant();
            foreach (string raw in text.ToLowerInvariant().Split(new[] { ' ', ',', '.', '!', '?', ';', ':', '"', '(', ')', '-', '\'', '\u2019' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (raw.Length < 4 || Stop.Contains(raw) || raw == player)
                    continue;
                string w = raw;
                if (w.EndsWith("ing") && w.Length > 6) w = w.Substring(0, w.Length - 3);
                else if (w.EndsWith("ed") && w.Length > 5) w = w.Substring(0, w.Length - 2);
                else if (w.EndsWith("s") && w.Length > 4) w = w.Substring(0, w.Length - 1);
                set.Add(w);
            }
            return set;
        }

        /// <summary>How much two word sets share, 0..1 (Dice coefficient).</summary>
        public static float Overlap(HashSet<string> a, HashSet<string> b)
        {
            if (a.Count == 0 || b.Count == 0)
                return 0f;
            int common = 0;
            foreach (string w in a)
                if (b.Contains(w))
                    common++;
            return 2f * common / (a.Count + b.Count);
        }

        /// <summary>H262: a fresh loss cools off; after five days the cool-off ends.</summary>
        public static string TestCooloff()
        {
            int today = NpcProfileStore.CurrentDay();
            var h = new ActionTemplate { Losses = 1, Wins = 0, LastDay = today };
            bool cool = h.CoolingOff(today, 5);
            bool done = !h.CoolingOff(today + 5, 5);
            bool ok = cool && done;
            NpcHandover.Dbg("H262", "habit cooloff", "{\"cool\":" + NpcHandover.B(cool) +
                ",\"done\":" + NpcHandover.B(done) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "cool=" + cool + " done=" + done + " ok=" + ok;
        }
    }
}
