// NPC Minds - where the living town is kept: NpcMinds/Sim/<character>.json, versioned so older files are brought
// up to date on load. Each person's LifeState and each town's TownSim are made on first use.
using System;
using System.Collections.Generic;
using System.IO;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcSimStore
    {
        public const int Version = 2;
        const int MaxHistory = 120, MaxLessons = 8;
        static readonly fsSerializer Serializer = ModManager._serializer;
        static SimState state;
        static string loadedFor;
        static bool dirty;
        static readonly Dictionary<string, LifeState> byKey = new Dictionary<string, LifeState>();

        static string StorePath
        {
            get
            {
                string dir = Path.Combine(NpcMindsConfig.Directory, "Sim");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return Path.Combine(dir, NpcProfileStore.Sanitize(NpcProfileStore.StoreName()) + ".json");
            }
        }

        public static SimState State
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
            state = new SimState();
            byKey.Clear();
            try
            {
                fsData data;
                if (File.Exists(StorePath) && fsJsonParser.Parse(File.ReadAllText(StorePath), out data).Succeeded)
                {
                    SimState loaded = null;
                    if (Serializer.TryDeserialize(data, ref loaded).Succeeded && loaded != null)
                        state = loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds sim load: " + ex.Message);
            }
            Migrate(state);
            foreach (LifeState l in state.People)
                byKey[l.Key] = l;
            // Reason: one rewrite after preferential ledger trim so disk matches RAM without waiting 180s.
            if (dirty)
                Save();
            // Reason: first DayLife MarkDirty after load must not dump a 200ms+ serialize hitch on the first SlowTick.
            nextSaveAt = Time.realtimeSinceStartup + 180f;
        }

        /// <summary>Brings an older file up to this version. Reason: saves must keep loading as the town life grows.</summary>
        static void Migrate(SimState s)
        {
            // Reason: version 1 files and saves have no ledger; it starts empty and its ids start at 1.
            if (s.Ledger == null)
                s.Ledger = new List<LedgerEvent>();
            if (s.NextEventId < 1)
                s.NextEventId = 1;
            // Reason: preferential routine trim (transfer/boundary) was missing; old saves ballooned Sim JSON ~1MB.
            if (NpcLedger.Compact(s) > 0)
                dirty = true;
            if (s.Version >= Version)
                return;
            s.Version = Version;
            dirty = true;
        }

        public static void Save()
        {
            EnsureLoaded();
            try
            {
                // Reason: Compact before serialize so a dirty load writes the smaller ledger once.
                NpcLedger.Compact(state);
                // Reason: rewrite same-town ties to "~|…" before TrySerialize (ties were ~600KB of Sim JSON).
                NpcTies.CompactAll(state);
                float t0 = Time.realtimeSinceStartup;
                fsData data;
                Serializer.TrySerialize(state, out data);
                // Reason: PrettyJson of a multi-MB sim hitch for frames; compact is enough for reload.
                string json = fsJsonPrinter.CompressedJson(data);
                File.WriteAllText(StorePath, json);
                dirty = false;
                int ms = Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f);
                // Reason: lone SlowTick save= is almost all TrySerialize; log size so hitch cuts are measurable.
                Debug.Log("NPC Minds sim save " + ms + "ms " + (json.Length / 1024) + "KB ledger=" + state.Ledger.Count);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds sim save: " + ex.Message);
            }
        }

        static float nextSaveAt;

        /// <summary>Test sandbox: write RAM to disk now and return that file.</summary>
        public static string SnapshotPath()
        {
            Save();
            return StorePath;
        }

        /// <summary>This playthrough's file, as it is on disk now (nothing is written first).</summary>
        public static string FilePath { get { return StorePath; } }

        /// <summary>Test sandbox: forget RAM so the next read loads the restored file.</summary>
        public static void DropCache()
        {
            state = null;
            loadedFor = null;
            dirty = false;
            byKey.Clear();
        }

        public static void SaveIfDirty()
        {
            // Reason: Sim serialize ~hundreds of ms; rare background saves, not every few SlowTicks.
            if (!dirty || Time.realtimeSinceStartup < nextSaveAt)
                return;
            // Reason: TrySerialize of SimState is ~200–300ms even with CompressedJson; 180s between disk dumps.
            nextSaveAt = Time.realtimeSinceStartup + 180f;
            Save();
        }

        public static void MarkDirty()
        {
            dirty = true;
        }

        /// <summary>Clean start for this character: the old file is kept in Backup\.</summary>
        public static void ForgetAll()
        {
            EnsureLoaded();
            NpcProfileStore.BackupFile(StorePath);
            state = new SimState();
            byKey.Clear();
            Save();
        }

        /// <summary>This person's body and character; made (with traits from who they are) on first use.</summary>
        public static LifeState Life(NpcProfile p)
        {
            EnsureLoaded();
            LifeState l;
            if (!byKey.TryGetValue(p.Key, out l))
            {
                l = new LifeState { Key = p.Key };
                state.People.Add(l);
                byKey[p.Key] = l;
                dirty = true;
            }
            if (l.Courage < 0)
                NpcTraits.Seed(p, l);
            // Reason: people of older saves have their traits but no trust yet.
            if (l.Trust < 0)
                NpcTraits.SeedTrust(p, l);
            // Reason: older saves seeded everyone near the middle, so they all spoke with one voice.
            NpcTraits.EnsureSpread(p, l);
            if (l.Treated == null)
                l.Treated = new List<string>();
            if (string.IsNullOrEmpty(l.Was))
                NpcSelfKnow.Baseline(l);
            NpcCharacter.Apply(p, l);
            return l;
        }

        /// <summary>A game was loaded: take the living towns saved with it, or (older saves) rewind any town that lived
        /// past the save's day so it lives those days again instead of standing still.</summary>
        public static void Restore(SimState saved)
        {
            EnsureLoaded();
            if (saved != null)
            {
                state = saved;
                Migrate(state);
                byKey.Clear();
                foreach (LifeState l in state.People)
                    byKey[l.Key] = l;
            }
            int today = NpcProfileStore.CurrentDay(), now = NpcProfileStore.CurrentMinute();
            int rewound = 0;
            foreach (TownSim t in state.Towns)
                if (t.LastDay > today)
                {
                    t.LastDay = today;
                    rewound++;
                }
            // Reason: a town that had lived past the loaded save's day stood still until the clock caught up with
            // the other timeline - no wages, no food bought, no council.
            int lifeRewound = 0;
            foreach (TownState w in NpcWorldStore.World.Towns)
                if (w.LastLifeDay > today)
                {
                    w.LastLifeDay = today;
                    lifeRewound++;
                }
            if (lifeRewound > 0)
                NpcWorldStore.Save();
            foreach (LifeState l in state.People)
                if (l.LastHourMinute > now)
                    l.LastHourMinute = now;
            NpcDayLife.Reset();
            NpcSites.Clear();
            NpcTrips.Reconcile();
            dirty = true;
            Save();
            // #region agent log
            NpcHandover.Dbg("H112", "sim restored", "{\"fromSave\":" + NpcHandover.B(saved != null) + ",\"towns\":" + state.Towns.Count + ",\"rewound\":" + rewound + ",\"lifeRewound\":" + lifeRewound + ",\"day\":" + today + "}");
            // #endregion
        }

        public static void Rekey(LifeState l, string key)
        {
            byKey.Remove(l.Key);
            l.Key = key;
            byKey[key] = l;
            dirty = true;
        }

        public static TownSim Town(string region, string town)
        {
            EnsureLoaded();
            string key = region + "|" + town;
            TownSim t = state.Towns.Find(x => x.Key == key);
            if (t == null)
            {
                t = new TownSim { Key = key, Region = region, Town = town };
                state.Towns.Add(t);
                dirty = true;
            }
            return t;
        }

        public static int NextId()
        {
            dirty = true;
            return State.NextId++;
        }

        /// <summary>Something the town will remember (kinds: defence, crisis, built, elected, law, festival, deed).</summary>
        public static void Remember(TownSim t, string kind, string text, string names = "")
        {
            t.History.Add(NpcWorldStore.Today() + "|" + kind + "|" + NpcProfileStore.Clip(text, 200).Replace("|", "/") + "|" + (names ?? "").Replace("|", "/"));
            // Reason: T8.07 - history length follows configurable MaxHistory.
            NpcProfileStore.TrimList(t.History, NpcLimits.History > 0 ? NpcLimits.History : MaxHistory);
            dirty = true;
        }

        /// <summary>A lesson from experience, kept with the day it was learned (newest last).</summary>
        public static void Lesson(LifeState l, string text)
        {
            l.Lessons.RemoveAll(x => x.EndsWith("|" + text));
            l.Lessons.Add(NpcWorldStore.Today() + "|" + NpcProfileStore.Clip(text, 120));
            NpcProfileStore.TrimList(l.Lessons, MaxLessons);
            dirty = true;
        }

        public static int Year()
        {
            return NpcProfileStore.CurrentDay() / 360;
        }

        public static int DayOfYear(int day)
        {
            return ((day % 360) + 360) % 360;
        }

        public static int DaysUntil(int dayOfYear)
        {
            return ((dayOfYear - DayOfYear(NpcProfileStore.CurrentDay())) % 360 + 360) % 360;
        }

        /// <summary>Prompt lines from the living town: nature, body, reputation, council, feasts and true history.</summary>
        public static void Describe(System.Text.StringBuilder sb, NpcProfile p)
        {
            if (!NpcEconomy.On || p == null)
                return;
            NpcTraits.Describe(sb, p);
            NpcReputation.Describe(sb, p);
            NpcCouncil.Describe(sb, p);
            NpcFestivals.Describe(sb, p);
            TownSim t = Town(p.Region, p.Town);
            if (NpcProperty.RoadBlocked(t))
                sb.Append("Hard times: ").Append(NpcProperty.BlockText(t)).Append("; food is short and dear (").Append(t.FoodPrice).Append(" gold a meal).\n");
            Project own = t.Projects.Find(x => x.OwnerKey == p.Key && x.Status != "refused");
            if (own != null)
                sb.Append("You are having ").Append(own.Name).Append(" built - ").Append(own.Status).Append(", ").Append(own.Progress).Append("% done.\n");
            Loan loan = t.Loans.Find(x => x.BorrowerKey == p.Key && !x.Closed);
            if (loan != null)
                sb.Append("You owe the town ").Append(loan.Owed).Append(" gold for ").Append(loan.For).Append(".\n");
        }

        /// <summary>Bio rows: their body, character, trade and lessons, and the state of their town.</summary>
        public static void BioRows(NpcProfile p, List<string> rows)
        {
            LifeState l = Life(p);
            rows.Add("- Doing: " + (l.Doing.Length > 0 ? l.Doing + (l.Why.Length > 0 ? " (" + l.Why + ")" : "") : "nothing in particular") +
                     (string.IsNullOrEmpty(l.Place) ? "" : " @ " + l.Place));
            rows.Add("- Hunger " + l.Hunger + "/100, rest " + l.Energy + "/100, " + l.Food + " meals at home, " + p.Gold + " gold; practice at their trade: " + l.Xp + " days");
            rows.Add("- Character: " + NpcTraits.Words(l, 4));
            Loan loan = Town(p.Region, p.Town).Loans.Find(x => x.BorrowerKey == p.Key && !x.Closed);
            if (loan != null)
                rows.Add("- Owes the town " + loan.Owed + " gold for " + loan.For + " (" + loan.PerWeek + " a week" + (loan.Missed > 0 ? ", " + loan.Missed + " missed" : "") + ")");
            // Reason: T2.10 - Bio "Today" is the ledger timeline for this day (oldest first), not only the last two.
            List<LedgerEvent> today = NpcLedger.TodayOf(p.Key, NpcWorldStore.Today(), 12);
            if (today.Count > 0)
            {
                rows.Add("- Today:");
                for (int i = 0; i < today.Count; i++)
                    rows.Add("  " + NpcLedger.TodayLine(today[i]));
            }
            foreach (LedgerEvent e in NpcLedger.Of(p.Key, 2))
                rows.Add("- Record: " + NpcProfileStore.Clip(NpcLedger.Line(e), 110));
            if (l.Lessons.Count > 0)
                rows.Add("- Learned: " + NpcProfileStore.Clip(l.Lessons[l.Lessons.Count - 1].Substring(l.Lessons[l.Lessons.Count - 1].IndexOf('|') + 1), 90));
            TownSim t = Town(p.Region, p.Town);
            if (t.Purse < 0)
                return;
            rows.Add("");
            string pools = NpcResources.Summary(t);
            rows.Add(p.Town + ": purse " + t.Purse + " gold, " + t.FoodStock + " meals in the market at " + t.FoodPrice + " gold, tax " + t.TaxPercent + "%" +
                     (pools.Length > 0 ? ". " + pools : "") +
                     (t.GuardFund > 0 ? ", extra watch " + t.GuardFund + " days" : ""));
            if (t.Council.Count > 0)
                rows.Add("- Council: " + NpcCouncil.Names(t));
            foreach (Project pr in t.Projects)
                if (pr.Status == "building" || pr.Status == "permit" || pr.Status == "stalled")
                    rows.Add("- Works: " + pr.Name + " - " + pr.Status + " " + pr.Progress + "%");
            foreach (Festival f in t.Festivals)
                rows.Add("- Feast: " + f.Name + " (day " + f.DayOfYear + " of the year, for " + NpcProfileStore.Clip(f.Why, 60) + ")");
        }
    }
}
