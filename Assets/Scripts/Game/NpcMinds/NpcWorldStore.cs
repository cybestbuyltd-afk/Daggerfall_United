// NPC Minds - shared world memory per character: town gossip about the player, town happenings,
// the player's recent deeds, and which NPC gave which generated quest
using System;
using System.Collections.Generic;
using System.IO;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class TownState
    {
        public string Key;
        public string Town;
        public string Region;
        public int Standing;                     // -100 .. 100, what townsfolk think of the player
        public int RenownDay = -1;               // last day the town thanked or hunted the player
        public int LastLifeDay = -1;             // last day the offline town-life simulation ran
        public int BanishedUntilDay = -1;        // townsfolk drove the player out until this day
        public int LastGuardsDay = -1;           // a resident last called the watch on this day
        public int LastGuardsMinute = -1;        // ...and at this game minute (short cooldown between calls)
        public List<string> Gossip = new List<string>();   // talk about the player
        public List<string> Events = new List<string>();   // happenings between townsfolk
        public List<TalkTopic> Talk = new List<TalkTopic>(); // things the player claimed, discussed by townsfolk
        public int HelpOfferedDay = -1;          // the player asked people to spread that they help anyone in need
        public int HelpVisits;                   // townsfolk who came to ask for help since then
        public int LastApproachMinute = -1;      // a townsperson last walked up to the player at this game minute
        public List<int> AskedTalk = new List<int>();   // town talk topics someone already came to ask about
        public List<string> Journal = new List<string>();  // "day|text" - everything that really happened in town
        public int JournalSeen;                  // journal entries the player has already been told about
        // Reason: T3.04 - legal/standing hit once per ledger incident even if many witnesses report.
        public List<int> IncidentHits = new List<int>();
    }

    /// <summary>Something the player claimed ("I am a spy, war is coming") that the town talks over.</summary>
    [Serializable]
    public class TalkTopic
    {
        public int Id;
        public string Claim;
        public string Source;                    // who the player told
        public int Day;
        public int Rounds;                       // discussions held so far
        public int LastRoundDay = -1;
        public List<string> Views = new List<string>();   // "Name|believe/doubt/unsure|what they said"
    }

    [Serializable]
    public class QuestGiverLink
    {
        public string QuestName;
        public string NpcKey;
        public string Title;
    }

    [Serializable]
    public class WorldState
    {
        public int QuestCounter;
        public int TalkCounter;
        public List<TownState> Towns = new List<TownState>();
        public List<string> Deeds = new List<string>();
        public List<QuestGiverLink> QuestGivers = new List<QuestGiverLink>();
        public List<string> News = new List<string>();      // "Region|Town|text" - big events that travel between towns
        public string CompanionKey = "";
        public int CompanionUntilDay = -1;
        public int CompanionKills;
        public string SharedHomeOwner = "";      // the partner whose house the player may use (lent, see NpcSharedHome)
        public int SharedHomeRegion = -1, SharedHomeKey;
        public string PartnerKey = "";           // the player's partner (shares her home with the player)
        public string OutingKey = "";            // who is walking with the player right now
        public string OutingDest = "";           // home | tavern | walk
        public int OutingBuilding;               // building key they are heading to (0 = none)
        public int OutingUntilMinute = -1;
        public bool OutingArrived;
        public string DateKey = "";              // who agreed to meet the player later
        public string DateDest = "";             // meet_tavern | meet_home
        public string DatePlace = "";
        public int DateBuilding;
        public int DateAtMinute = -1;            // the agreed time
        public bool DateMet;
        public string BodyKey = "";              // who stood beside the player when the game was saved...
        public int BodyScene;                    // ...in which building (0 = outdoors)...
        public float BodyX, BodyY, BodyZ;        // ...and where
        public ActivePlan Plan;                                    // saves before 1.6 (one plan); moved into Plans
        public List<ActivePlan> Plans = new List<ActivePlan>();
        public List<Nemesis> Nemeses = new List<Nemesis>();                     // enemies who swore revenge on the player
        public List<Crisis> Crises = new List<Crisis>();                         // raids, plague, fire, famine in towns
        public List<BookChapter> Book = new List<BookChapter>();                 // the player's story book, one chapter per day
        public int BookDay = -1;                                                 // last finished day queued for the book
        public List<string> StoryLog = new List<string>();                       // "day|minute|kind|place|text" - everything, as it happens
        public string StoryPlace = "";                                           // last place the story log saw the player arrive in
        public bool HelpSeen;                                                    // the player was told where the in-game help is
        public int CompanionMorale = -1;                                         // 0..100, -1 = not set yet
        public List<Stake> Stakes = new List<Stake>();                           // the player's shares in NPC businesses
        public RivalState Rival;                                                 // the adventurer competing with the player
        public string LetterKeys = "";                                           // who wrote lately ("key;key"), newest last
        public int LastLetterDay = -1;
        public Mystery Case;                                                     // the town mystery the player can solve (one at a time)                  // what the player is doing together with an NPC right now
        public List<SagaState> Sagas = new List<SagaState>();   // stories the player started (the last open one is live)
        public List<string> JournalTracked = new List<string>(); // journal entry ids the player pinned (Track)
        public List<string> SimQueue = new List<string>();       // T8.02: remote town keys still owed a catch-up batch
        // The player's true record, used by NPCs to see through boasts
        public int QuestsDone;
        public int QuestsFailed;
        public int KillCount;
        public List<string> FoesSlain = new List<string>();
        public int LastDailyDay = -1;            // last day the all-towns daily checks ran
        public int LiveMinute = -1;              // game minute these files were last written at (see NpcSaveSnapshot)
        public List<string> Framed = new List<string>();  // "Region|Town|TargetKey|day" - watch verdicts on the player's word that may yet come out as lies
        public List<string> Leads = new List<string>();   // "Region|Dungeon|treasure or foes|MobileType|count|Teller|TellerTown|day|open or found" - rumours made real
    }

    public static class NpcWorldStore
    {
        const int MaxGossip = 12;
        const int MaxEvents = 12;
        const int MaxDeeds = 20;
        const int MaxJournal = 200;

        static readonly fsSerializer Serializer = ModManager._serializer;
        static WorldState world;
        static string loadedFor;
        static bool dirty;

        static string StorePath
        {
            get
            {
                string dir = Path.Combine(NpcMindsConfig.Directory, "World");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return Path.Combine(dir, NpcProfileStore.Sanitize(NpcProfileStore.StoreName()) + ".json");
            }
        }

        public static WorldState World
        {
            get
            {
                EnsureLoaded();
                return world;
            }
        }

        static void EnsureLoaded()
        {
            string who = NpcProfileStore.StoreName();
            if (world != null && loadedFor == who)
                return;
            loadedFor = who;
            world = new WorldState();
            try
            {
                if (File.Exists(StorePath))
                {
                    fsData data;
                    if (fsJsonParser.Parse(File.ReadAllText(StorePath), out data).Succeeded)
                    {
                        WorldState loaded = null;
                        if (Serializer.TryDeserialize(data, ref loaded).Succeeded && loaded != null)
                            world = loaded;
                    }
                }
                ReconcileQuestRecord(world);
                // Reason: defer first dirty write so load does not freeze the street with a world serialize.
                nextSaveAt = Time.realtimeSinceStartup + 45f;
                if (dirty && Time.realtimeSinceStartup >= nextSaveAt)
                    Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds world load: " + ex.Message);
            }
        }

        /// <summary>
        /// Drop Creator-spawner fail deeds and soft-cap QuestsFailed inflated by those ends (audit R8).
        /// </summary>
        static void ReconcileQuestRecord(WorldState w)
        {
            if (w == null)
                return;
            int removed = 0;
            if (w.Deeds != null)
                removed = w.Deeds.RemoveAll(d => d != null &&
                    (d.IndexOf("abandoned or failed the task", StringComparison.Ordinal) >= 0 ||
                     d.IndexOf("completed the task", StringComparison.Ordinal) >= 0) &&
                    WorldEvents.IsBackgroundQuest(d, null));
            int realFails = 0;
            if (w.Deeds != null)
                foreach (string d in w.Deeds)
                    if (d != null && d.IndexOf("abandoned or failed the task", StringComparison.Ordinal) >= 0)
                        realFails++;
            // Reason: Deeds only keep recent lines; use them as a floor and drop the Creator-inflated total.
            int before = w.QuestsFailed;
            int cap = realFails + 3;
            if (w.QuestsFailed > cap)
                w.QuestsFailed = cap;
            if (removed > 0 || w.QuestsFailed != before)
            {
                dirty = true;
                // #region agent log
                NpcHandover.Dbg("H256", "quest record reconcile", "{\"removed\":" + removed +
                    ",\"before\":" + before + ",\"after\":" + w.QuestsFailed +
                    ",\"done\":" + w.QuestsDone + ",\"realFails\":" + realFails + "}");
                // #endregion
            }
        }

        public static void Save()
        {
            EnsureLoaded();
            try
            {
                fsData data;
                // Reason: tells a save with no NPC state that these files ran past it (only real changes count).
                if (dirty) world.LiveMinute = NpcProfileStore.CurrentMinute();
                Serializer.TrySerialize(world, out data);
                File.WriteAllText(StorePath, fsJsonPrinter.CompressedJson(data));
                dirty = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds world save: " + ex.Message);
            }
        }

        static float nextSaveAt;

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
            world = null;
            loadedFor = null;
            dirty = false;
        }

        /// <summary>Clean start for this character: no gossip, news, deeds, town talk or companion. Old file kept in Backup\.</summary>
        public static void ForgetAll()
        {
            EnsureLoaded();
            NpcProfileStore.BackupFile(StorePath);
            world = new WorldState();
            Save();
        }

        /// <summary>Saves only if something changed since the last save (used by background events).</summary>
        public static void SaveIfDirty()
        {
            // Reason: world serialize hitch freeze/unfreeze while standing; keep dirty in memory longer.
            if (!dirty || Time.realtimeSinceStartup < nextSaveAt)
                return;
            nextSaveAt = Time.realtimeSinceStartup + 45f;
            Save();
        }

        public static TownState Town(string region, string town)
        {
            EnsureLoaded();
            string key = region + "|" + town;
            for (int i = 0; i < world.Towns.Count; i++)
            {
                if (world.Towns[i].Key == key)
                    return world.Towns[i];
            }
            var t = new TownState { Key = key, Town = town, Region = region };
            world.Towns.Add(t);
            dirty = true;
            return t;
        }

        /// <summary>Gossip about the player spreads through the town and nudges its overall standing.</summary>
        public static void AddGossip(TownState t, string text, int standingChange)
        {
            if (t == null || string.IsNullOrEmpty(text))
                return;
            t.Gossip.Add(DayTag() + NpcProfileStore.Clip(text, 180));
            NpcProfileStore.TrimList(t.Gossip, MaxGossip);
            t.Standing = Mathf.Clamp(t.Standing + standingChange, -100, 100);
            dirty = true;
        }

        /// <summary>
        /// Reason: T3.04 - one town standing (+ optional legal) hit per ledger id; further reports return false.
        /// </summary>
        public static bool TakeIncidentHit(TownState t, int ledgerId, int standingChange)
        {
            if (t == null)
                return false;
            if (ledgerId > 0)
            {
                if (t.IncidentHits == null)
                    t.IncidentHits = new List<int>();
                if (t.IncidentHits.Contains(ledgerId))
                    return false;
                t.IncidentHits.Add(ledgerId);
                while (t.IncidentHits.Count > 48)
                    t.IncidentHits.RemoveAt(0);
            }
            t.Standing = Mathf.Clamp(t.Standing + standingChange, -100, 100);
            dirty = true;
            return true;
        }

        /// <summary>Rewrites the latest gossip line starting with the prefix (same speaker, today) without touching standing.</summary>
        public static void ReplaceGossip(TownState t, string prefix, string text)
        {
            if (t == null || string.IsNullOrEmpty(text))
                return;
            string tagged = DayTag() + prefix;
            for (int i = t.Gossip.Count - 1; i >= 0; i--)
            {
                if (t.Gossip[i].StartsWith(tagged, StringComparison.Ordinal))
                {
                    t.Gossip[i] = DayTag() + NpcProfileStore.Clip(text, 180);
                    dirty = true;
                    return;
                }
            }
        }

        public static void MarkDirty()
        {
            dirty = true;
        }

        public static void AddEvent(TownState t, string text)
        {
            if (t == null || string.IsNullOrEmpty(text))
                return;
            t.Events.Add(DayTag() + NpcProfileStore.Clip(text, 180));
            NpcProfileStore.TrimList(t.Events, MaxEvents);
            Record(t, text);
        }

        /// <summary>
        /// Writes to the town journal only. Reason: the short event list above feeds NPC prompts and is capped by a daily
        /// budget; the journal keeps every real happening so the player can read the town's history.
        /// </summary>
        public static void Record(TownState t, string text)
        {
            if (t == null || string.IsNullOrEmpty(text))
                return;
            int before = t.Journal.Count;
            t.Journal.Add(Today() + "|" + NpcProfileStore.Clip(text, 400));
            NpcProfileStore.TrimList(t.Journal, MaxJournal);
            // Reason: keep the "already told" counter pointing at the same entries after old ones are trimmed.
            t.JournalSeen = Mathf.Max(0, t.JournalSeen - (before + 1 - t.Journal.Count));
            NpcStoryLog.Add("town", t.Town, text);
            dirty = true;
        }

        /// <summary>Day being simulated during a catch-up (so entries get their real date), or -1 for today.</summary>
        public static int SimDay = -1;

        public static int Today()
        {
            return SimDay >= 0 ? SimDay : NpcProfileStore.CurrentDay();
        }

        public static void AddDeed(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            EnsureLoaded();
            world.Deeds.Add(DayTag() + NpcProfileStore.Clip(text, 160));
            NpcProfileStore.TrimList(world.Deeds, MaxDeeds);
            NpcStoryLog.Add("deed", "", text);
            dirty = true;
        }

        /// <summary>
        /// Replaces the latest deed when it is still <paramref name="was"/> (used to merge repeated kills into one line).
        /// Reason: another deed in between (a rescue, a wedding) was overwritten by the kill count.
        /// </summary>
        public static void ReplaceLastDeed(string was, string text)
        {
            EnsureLoaded();
            if (world.Deeds.Count == 0 || !world.Deeds[world.Deeds.Count - 1].EndsWith(NpcProfileStore.Clip(was, 160), StringComparison.Ordinal))
            {
                AddDeed(text);
                return;
            }
            world.Deeds[world.Deeds.Count - 1] = DayTag() + NpcProfileStore.Clip(text, 160);
            NpcStoryLog.ReplaceDeed(was, text);
            dirty = true;
        }

        // Reason: F-news-room - 30 headlines for the whole world erased regional word; keep a season of news.
        public const int NewsCap = 120;

        /// <summary>Big events (deaths, weddings, trials, new shops) that are told in other towns of the region.</summary>
        public static void AddNews(string region, string town, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            EnsureLoaded();
            world.News.Add(region + "|" + town + "|" + DayTag() + NpcProfileStore.Clip(text, 160));
            NpcProfileStore.TrimList(world.News, NewsCap);
            dirty = true;
        }

        /// <summary>Post news with an explicit day tag (heals that need road-time already elapsed).</summary>
        public static void AddNewsDay(string region, string town, string text, int day)
        {
            if (string.IsNullOrEmpty(text))
                return;
            EnsureLoaded();
            // Reason: NewsFor only returns other towns after Arrived; same-day AddNews never heeds.
            world.News.Add(region + "|" + town + "|Day " + day + ": " + NpcProfileStore.Clip(text, 160));
            NpcProfileStore.TrimList(world.News, NewsCap);
            dirty = true;
        }

        /// <summary>Latest news of this region told from other towns (T6.07: only after road-time delay).</summary>
        public static List<string> NewsFor(string region, string town, int count)
        {
            EnsureLoaded();
            int today = Today();
            var result = new List<string>();
            for (int i = world.News.Count - 1; i >= 0 && result.Count < count; i--)
            {
                string[] parts = world.News[i].Split(new[] { '|' }, 3);
                if (parts.Length != 3 || parts[0] != region || parts[1] == town)
                    continue;
                // Reason: T3.11/T6.07 - word follows the road; nearby towns hear sooner than far ones.
                int newsDay = NpcNewsTravel.NewsDay(parts[2]);
                if (!NpcNewsTravel.Arrived(region, parts[1], town, newsDay, today))
                    continue;
                result.Add("In " + parts[1] + " - " + parts[2]);
            }
            return result;
        }

        public static string NextQuestName()
        {
            EnsureLoaded();
            world.QuestCounter++;
            dirty = true;
            return "NPCM" + world.QuestCounter.ToString("0000");
        }

        public static void LinkQuest(string questName, string npcKey, string title)
        {
            EnsureLoaded();
            world.QuestGivers.Add(new QuestGiverLink { QuestName = questName, NpcKey = npcKey, Title = title });
            if (world.QuestGivers.Count > 30)
                world.QuestGivers.RemoveAt(0);
            dirty = true;
        }

        public static QuestGiverLink FindQuest(string questName)
        {
            EnsureLoaded();
            for (int i = 0; i < world.QuestGivers.Count; i++)
            {
                if (world.QuestGivers[i].QuestName == questName)
                    return world.QuestGivers[i];
            }
            return null;
        }

        public static List<string> Last(List<string> list, int count)
        {
            var result = new List<string>();
            if (list == null)
                return result;
            for (int i = Mathf.Max(0, list.Count - count); i < list.Count; i++)
                result.Add(list[i]);
            return result;
        }

        static string DayTag()
        {
            return "Day " + Today() + ": ";
        }

        public static string StandingWord(int standing)
        {
            if (standing >= 40) return "a local hero";
            if (standing >= 15) return "well liked";
            if (standing > -15) return "mostly unknown";
            if (standing > -40) return "distrusted";
            return "feared and hated";
        }
    }
}
