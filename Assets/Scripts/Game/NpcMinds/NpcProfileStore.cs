// NPC Minds - persistent NPC profiles (bio, traits, mood, memories) per player character
using System;
using System.Collections.Generic;
using System.IO;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class NpcProfile
    {
        public string Key;
        public string Name;
        public string Race;
        public string Gender;
        public string Role, Office = "";  // Office: the post the game itself gives them (NpcOffice)
        public string Town;
        public string Region;
        public string Bio;
        public string Personality;
        public string Goal;
        public string Secret;
        public string Mood = "calm";
        public int Disposition;          // -100 hostile .. 100 devoted
        public int TimesMet;
        public int LastMetDay = -1;
        public bool BioFromAi;
        public int QuestsGiven;
        public int GoldGiven;
        public bool Seeded;              // first opinion taken from vanilla faction reaction + town gossip
        public List<string> Memories = new List<string>();
        // Reason: T3.01 records in RAM; MemoryPacks = disk form after Compact (F-memory-pack).
        public List<MemoryRecord> MemoryRecords = new List<MemoryRecord>();
        public List<string> MemoryPacks = new List<string>();
        public List<string> Chat = new List<string>(), Openers = new List<string>(); // Openers: how this person began their last talks with the player
        public List<string> Relations = new List<string>();   // "rival: Name", "friend: Name"

        // Society simulation
        public string Occupation = "";
        public int Gold = 60;
        public int Skill = 20;                    // fighting ability 0..100
        public string Status = "home";            // home | away | injured | jailed | exiled | dead | hiding | kidnapped | with_player
        public int StatusUntilDay = -1;
        public string AwayPlace = "";
        public string Spouse = "";
        public string Home = "";
        public bool HasShop;
        public string ShopName = "";
        // Reason: T4.05 - shop till, hours, and hired keys (not the owner's private purse).
        public int ShopAccount;
        public int ShopOpenHour = 8, ShopCloseHour = 18;
        public List<string> ShopWorkers = new List<string>();
        // Reason: T4.06 - employment contract: who pays this person, and the agreed daily wage.
        public string EmployerKey = "";
        public int WageDay;
        public bool Protected;                    // quest / story / service / child NPCs: never harmed or removed
        public int RefuseUntil = -1;              // game minute until which they refuse to talk to the player
        public int LastMetMinute = -1;            // game minute the last conversation ended
        public string BuildingType = "";

        // Romance with the player
        public string Bond = "";                  // "" | sweetheart | partner
        public int BondSinceDay = -1;
        public int HomeKey;                       // building key of their house in Town (0 = not known yet)
        public string HomeName = "";
        public int WorkKey;                       // building key of their workplace in Town (0 = outdoor / none)
        public string WorkName = "";              // "the Armorer" when WorkKey is set
        public string WorkPlace = "";             // outdoor area when they work outside a building ("the fields near X")
        public int FaceRecord = -1;               // portrait/outfit of their walking body (street NPCs)
        public int Outfit = -1, FlatArchive = -1, FlatRecord = -1;   // walking outfit; their own standing picture (flat), -1 = none
        public string LookRace = "";            // the sprite race their walking body shows (Breton, Redguard or Nord) - kept indoors too
        public int FighterType = -1;              // the fighter they become (MobileTypes), fixed once chosen so they always look the same
        public string VoiceHeld = "";             // the voice chosen the first time they spoke, kept for this game (NpcVoiceLock)
        public List<string> Goods = new List<string>();     // goods kinds, turned into real items on trade
        public List<DaggerfallWorkshop.Game.Serialization.ItemData_v1> Held =
            new List<DaggerfallWorkshop.Game.Serialization.ItemData_v1>();   // real items the player gave or sold them
        public List<string> Beliefs = new List<string>();   // "claim|Name|strength", e.g. "witch|Anna Smith|60"

        // Long memory
        public string Story = "";                 // AI-written summary of the whole history with the player
        public List<NpcPromise> Promises = new List<NpcPromise>();
        public List<NpcPrize> Prizes = new List<NpcPrize>();   // a reward owed, taken only after the task is really done
        public List<string> Witnessed = new List<string>();  // "day|crime|place|open/silenced/reported"

        // Inner life
        public int GoalProgress = 10;             // 0..100 toward their life goal
        public int GoalAskDay = -1;
        public int Joy, Anger, Fear, Sadness, Jealousy;   // 0..100, fade day by day
        public string FeelingWhy = "";            // what caused the strongest feeling
        public string FearWhy = "", AngerWhy = "", SadWhy = "";  // what last frightened / angered / saddened them (a joy must not relabel a fear)
        public int SadDays;                       // days in a row with deep sadness (depression)
        public int LastFeelDay = -1;
        public string JealousOf = "";             // rival the player romanced
        public int LastNightDay = -1;             // last night the player slept at their home
        // Something that really happened to them that they want help with (becomes a quest for the player)
        public string NeedKind = "";              // retrieve | bounty | clear_house
        public string NeedFoe = "";
        public string NeedText = "";              // in their own words: "I lost my father's dagger fleeing the skeletons"
        public int NeedDay = -1;
        public string NeedQuest = "";             // quest started for it
        // Reason: T6.04 - real culprit key ("threat:id" / "ledger:E3"); empty = anonymous need.
        public string NeedCause = "";
        public string Guild = "";                 // the guild, order or temple they really belong to (set when a dream makes them a member)
        public bool SecretKnown;                  // the player learned their secret
        public bool SecretOut;                    // the player spread it around town
        public int HushPaid;                      // times they paid the player to keep quiet
        public int Age = -1, AgeDay = -1, GrownDay = -1;   // years; day the last birthday was counted; day they came of age (-1 = never a child here)
        public bool Estate, StoryPerson;          // their will was settled after death; the game's own quest/story person (never ages out of their part)
        public int ProposeDay = -1;               // last day they came to the player with a plan of their own
        public string OwnNews = "";               // news this NPC knows first-hand - made real only once they tell it
        public int OwnNewsDay = -1;
        public string OwnNewsKind = "";           // treasure | foes | sight
        public string OwnNewsPlace = "";          // the real dungeon, or the creature label near town
        public int OwnNewsType = -1;              // MobileTypes of the creatures
        public int OwnNewsCount;
        public bool OwnNewsTold;
        public List<string> Past = new List<string>();   // facts of their own past they told - fixed, never contradicted
        public string Origin = "", CameFor = "";  // newcomers: where they came from and why ("The Fighters Guild", "warn the hunters")
        public int ArrivedDay = -1;
        public float PriceShift = 1f;             // prices they said went up or down
        public int PriceUntilDay = -1;
        public int Discount;                      // percent off their shop prices, earned by a deed (a fetch task)
        public int DiscountUntilDay = -1;
    }

    public static partial class NpcProfileStore
    {
        static readonly fsSerializer Serializer = ModManager._serializer;
        static List<NpcProfile> profiles;
        static string loadedFor;

        internal static readonly string[] Personalities =
        {
            "warm but nosy", "gruff and impatient", "cheerful gossip", "suspicious of strangers",
            "pious and stern", "greedy, always counting coin", "melancholy dreamer", "boastful storyteller",
            "quiet and observant", "nervous and jumpy", "proud of their craft", "sarcastic and tired"
        };

        internal static readonly string[] Goals =
        {
            "save enough gold to leave this town", "win back a lost love", "pay off a debt to a dangerous man",
            "see the roads made safe from bandits", "earn a place in a guild", "see the capital with their own eyes",
            "open their own shop", "get revenge on a rival", "learn to read and write well", "be noticed by the local noble"
        };

        internal static readonly string[] Secrets =
        {
            "once stole from the temple", "owes money to the Thieves Guild", "is secretly in love with a neighbour",
            "hides a relic in their cellar", "is a former deserter", "spies for a rival faction",
            "knows where bandits hide their loot", "dabbles in forbidden magic", "once fled another town in the night"
        };

        static string StorePath
        {
            get
            {
                string dir = Path.Combine(NpcMindsConfig.Directory, "Profiles");
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                return Path.Combine(dir, Sanitize(StoreName()) + ".json");
            }
        }

        public static int CurrentDay()
        {
            if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                return 0;
            return (int)(DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime() / 1440u);
        }

        public static int CurrentMinute()
        {
            if (DaggerfallUnity.Instance == null || DaggerfallUnity.Instance.WorldTime == null)
                return 0;
            return (int)DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
        }

        public static bool Refuses(NpcProfile p)
        {
            return p != null && p.RefuseUntil > CurrentMinute();
        }

        static void EnsureLoaded()
        {
            string who = StoreName();
            if (profiles != null && loadedFor == who)
                return;
            loadedFor = who;
            profiles = new List<NpcProfile>();
            try
            {
                if (File.Exists(StorePath))
                {
                    fsData data;
                    if (fsJsonParser.Parse(File.ReadAllText(StorePath), out data).Succeeded)
                    {
                        List<NpcProfile> loaded = null;
                        if (Serializer.TryDeserialize(data, ref loaded).Succeeded && loaded != null)
                            { profiles = loaded; loaded.ForEach(NpcProfileTraits.Repair); }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds profiles load: " + ex.Message);
            }
            // Reason: Cap + drop duplicate Memories strings; hydrate RAM view; rewrite disk if trimmed.
            int cut = NpcMemory.CompactAll(profiles);
            NpcMemory.HydrateStrings(profiles);
            if (cut > 0)
                Save();
            nextSaveAt = Time.realtimeSinceStartup + 180f;
        }

        static bool dirty;
        static float nextSaveAt;

        public static void MarkDirty()
        {
            dirty = true;
        }

        // Reason: 180s matches Sim; Profiles TrySerialize is still ~400ms after MemoryRecords cap.
        public static void SaveIfDirty()
        {
            if (!dirty || Time.realtimeSinceStartup < nextSaveAt)
                return;
            nextSaveAt = Time.realtimeSinceStartup + 180f;
            dirty = false;
            Save();
        }

        public static void Save()
        {
            EnsureLoaded();
            try
            {
                // Reason: strip Memories that duplicate MemoryRecord.Text before TrySerialize; hydrate after for RAM readers.
                NpcMemory.CompactAll(profiles);
                float t0 = Time.realtimeSinceStartup;
                fsData data;
                Serializer.TrySerialize(profiles, out data);
                string json = fsJsonPrinter.CompressedJson(data);
                File.WriteAllText(StorePath, json);
                NpcMemory.HydrateStrings(profiles);
                dirty = false;
                nextSaveAt = Time.realtimeSinceStartup + 180f;
                int ms = Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f);
                Debug.Log("NPC Minds profiles save " + ms + "ms " + (json.Length / 1024) + "KB folk=" + profiles.Count);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds profiles save: " + ex.Message);
            }
        }

        public static void ForgetAll()
        {
            EnsureLoaded();
            BackupFile(StorePath);
            profiles = new List<NpcProfile>();
            Save();
        }

        public static void BackupFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return;
                string dir = Path.Combine(Path.GetDirectoryName(path), "Backup");
                System.IO.Directory.CreateDirectory(dir);
                string name = Path.GetFileNameWithoutExtension(path) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
                File.Copy(path, Path.Combine(dir, name), true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds backup: " + ex.Message);
            }
        }

        public static int Count
        {
            get
            {
                EnsureLoaded();
                return profiles.Count;
            }
        }

        public static NpcProfile GetOrCreate(NpcTarget target)
        {
            EnsureLoaded();
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i].Key == target.Key)
                {
                    NpcGuildLife.FromWorkplace(profiles[i], target);
                    return profiles[i];
                }
            }

            var rng = new System.Random(target.Key.GetHashCode());
            var p = new NpcProfile
            {
                Key = target.Key,
                Name = target.Name,
                Race = target.Race,
                Gender = target.Gender,
                Role = target.Role,
                Town = target.Town,
                Region = target.Region,
                Personality = Personalities[rng.Next(Personalities.Length)],
                Goal = Goals[rng.Next(Goals.Length)],
                Secret = Secrets[rng.Next(Secrets.Length)],
                Disposition = rng.Next(-10, 21),
                BuildingType = target.BuildingType ?? "",
                Protected = target.IsProtected, StoryPerson = target.Story,
                Home = target.Place,
            };
            p.Occupation = SocietySim.PickOccupation(target, rng);
            p.Skill = SocietySim.StartingSkill(p.Occupation, rng);
            p.Gold = 30 + rng.Next(0, 120);
            p.Bio = OfflineBio(p);
            NpcCharacter.Form(p);
            p.Bio = OfflineBio(p);
            NpcGuildLife.FromWorkplace(p, target);
            profiles.Add(p);
            MarkDirty(); // Reason: was Save() ~370ms/folk on heal/discovery (F-profile-create-save).
            return p;
        }

        public static List<NpcProfile> InTown(string region, string town, string excludeKey, int max)
        {
            EnsureLoaded();
            var result = new List<NpcProfile>();
            for (int i = profiles.Count - 1; i >= 0 && result.Count < max; i--)
            {
                NpcProfile o = profiles[i];
                if (o.Key != excludeKey && o.Region == region && o.Town == town && !NpcPlayerCouncil.IsPlayerKey(o.Key)) // Reason: L15 - the player's council record is no townsperson.
                    result.Add(o);
            }
            return result;
        }

        public static List<NpcProfile> AllInTown(string region, string town)
        {
            EnsureLoaded();
            // Reason: an archived person ("|past") no longer lives in town; they must not work, court, die or be blamed there.
            return profiles.FindAll(o => o.Region == region && o.Town == town && !o.Key.Contains("|past") && !NpcPlayerCouncil.IsPlayerKey(o.Key)); // Reason: L15 - nor the player's council record.
        }

        public static void Retire(NpcProfile p)
        {
            if (p == null)
                return;
            string old = p.Key;
            p.Key = old + "|past" + CurrentDay();
            NpcKeyMove.Move(p, old, p.Key, "they no longer live in " + p.Town);
            Save();
        }

        public static NpcProfile FindByKey(string key)
        {
            EnsureLoaded();
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i].Key == key)
                    return profiles[i];
            }
            return null;
        }

        public static NpcProfile PutNew(NpcProfile p)
        {
            if (p == null || string.IsNullOrEmpty(p.Key))
                return p;
            NpcProfile have = FindByKey(p.Key);
            if (have != null)
                return have;
            EnsureLoaded();
            profiles.Add(p);
            MarkDirty(); // Reason: same as GetOrCreate — SaveIfDirty (180s), not per PutNew hitch.
            return p;
        }

        public static NpcProfile FindByName(string region, string town, string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            EnsureLoaded();
            for (int i = 0; i < profiles.Count; i++)
            {
                NpcProfile o = profiles[i];
                if (o.Region == region && o.Town == town && string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase) && !NpcPlayerCouncil.IsPlayerKey(o.Key))
                    return o;
            }
            return null;
        }

        public static void SetRelation(NpcProfile p, string kind, string otherName)
        {
            if (p == null || string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(otherName) || otherName == p.Name)
                return;
            string suffix = ": " + otherName;
            // Reason: a quarrel or a new friendship never unmakes a parent, spouse or sweetheart.
            string k = kind.ToLowerInvariant();
            if (!Bond(k) && p.Relations.Exists(r => r.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && Bond(r.ToLowerInvariant())))
                return;
            p.Relations.RemoveAll(r => r.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
            p.Relations.Add(Clip(kind.ToLowerInvariant(), 16) + suffix);
            // Reason: family and marriage are lasting bonds - a new friend or rival pushes out the oldest passing tie, not a parent or spouse.
            // Reason: a parent, child, sibling or spouse is never pushed out to make room for a friend.
            while (p.Relations.Count > 8)
            {
                int i = p.Relations.FindIndex(r => !Bond(r.ToLowerInvariant()));
                if (i < 0)
                    break;
                p.Relations.RemoveAt(i);
            }
        }

        static bool Bond(string relation)
        {
            // Reason: T5.02 - parent/child/sibling are lasting kin roles, same as spouse and legacy "family".
            return relation.StartsWith("family") || relation.StartsWith("spouse") || relation.StartsWith("sweetheart") ||
                   relation.StartsWith("parent") || relation.StartsWith("child") || relation.StartsWith("sibling");
        }

        public static string OfflineBio(NpcProfile p)
        {
            string work = NpcWorkplace.Label(p);
            return p.Name + " is a " + p.Race + " " + (string.IsNullOrEmpty(p.Occupation) ? p.Role.ToLowerInvariant() : p.Occupation) +
                   " in " + p.Town +
                   (string.IsNullOrEmpty(work) ? "" : " who works at " + work) +
                   ". Known as " + p.Personality + ", they dream to " + NpcWords.Third(p.Goal) + ".";
        }

        public static void AddMemory(NpcProfile p, string memory)
        {
            // Reason: T3.01 - string list stays; structured MemoryRecord is written beside it.
            NpcMemory.Note(p, memory, "self", 70, "", p != null ? p.Town : "");
        }

        public static List<NpcProfile> All()
        {
            EnsureLoaded();
            return profiles;
        }

        public static string RandomGoal(System.Random rng)
        {
            return Goals[rng.Next(Goals.Length)];
        }

        public static bool IsStockPersonality(string s) { return Listed(Personalities, s); }
        public static bool IsStockGoal(string s) { return Listed(Goals, s); }
        public static bool IsStockSecret(string s) { return Listed(Secrets, s); }

        static bool Listed(string[] list, string s)
        {
            if (string.IsNullOrEmpty(s) || list == null)
                return false;
            string t = s.Trim();
            for (int i = 0; i < list.Length; i++)
                if (string.Equals(list[i], t, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static List<NpcProfile> AllBonded()
        {
            EnsureLoaded();
            return profiles.FindAll(x => !string.IsNullOrEmpty(x.Bond));
        }

        public static void AddChat(NpcProfile p, string speaker, string line)
        {
            if (p == null || string.IsNullOrEmpty(line))
                return;
            p.Chat.Add(speaker + ": " + Clip(line, 300));
            TrimList(p.Chat, 8); // Reason: Compact + prompts; was 16 (~28KB stale talk).
        }

        public static void TrimList(List<string> list, int max)
        {
            if (max < 1)
                max = 1;
            while (list.Count > max)
                list.RemoveAt(0);
        }

        public static string Clip(string s, int max)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            s = s.Trim();
            return s.Length <= max ? s : s.Substring(0, max - 3) + "...";
        }

        public static string Sanitize(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
