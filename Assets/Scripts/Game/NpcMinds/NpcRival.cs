// NPC Minds - a rival adventurer. Once the player has made a name with a few jobs, another adventurer starts
// chasing the same glory: they roam the region, claim bounties, turn up in taverns to boast, and race the player
// for jobs. Over time they can become a friend, a sworn enemy or more - the AI plays them like anyone else.
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public class RivalState
    {
        public string Key = "";
        public int Score, PlayerScore;
        public string RaceQuest = "";   // a job the rival is racing the player for
        public int RaceDeadline = -1;
        public int NewsDay = -100;      // the last day the region heard of the rival's own exploits
    }

    public static class NpcRival
    {
        const int QuestsBeforeRival = 3, RaceDays = 3, NewsEveryDays = 7;
        const float RaceChance = 0.25f, MoveChance = 0.4f, ClaimChance = 0.25f;

        static RivalState R { get { return NpcWorldStore.World.Rival; } }

        public static NpcProfile Profile()
        {
            return R != null && R.Key.Length > 0 ? NpcProfileStore.FindByKey(R.Key) : null;
        }

        /// <summary>The player's fame draws a rival once they have finished enough jobs.</summary>
        public static void OnQuestEnded(string questName, bool success)
        {
            WorldState w = NpcWorldStore.World;
            NpcProfile rival = Profile();
            if (R != null && R.RaceQuest.Length > 0 && R.RaceQuest == questName)
            {
                R.RaceQuest = "";
                if (success && rival != null)
                {
                    NpcProfileStore.AddMemory(rival, "The stranger beat me to a job I wanted. Next time it will be me.");
                    NpcHud.Say("You beat " + rival.Name + " to it!", 5f);
                }
            }
            if (success && rival != null)
                R.PlayerScore++;
            if (success && (R == null || R.Key.Length == 0) && w.QuestsDone >= QuestsBeforeRival)
                Create();
        }

        static void Create()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (!gps.CurrentLocation.Loaded || !NpcMindsConfig.Settings.SocietySim)
                return;
            var rng = new System.Random(System.Environment.TickCount);
            bool female = rng.NextDouble() < 0.45;
            string name = NpcNames.Fresh(female);
            string[] races = { "Breton", "Redguard", "Nord" };
            var target = new NpcTarget
            {
                Key = gps.CurrentRegionName + "|" + gps.CurrentLocation.Name + "|street|" + name,
                Name = name, Race = races[rng.Next(races.Length)], Gender = female ? "Female" : "Male", Role = "adventurer",
                Town = gps.CurrentLocation.Name, Region = gps.CurrentRegionName, Place = gps.CurrentLocation.Name,
            };
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            p.Occupation = "adventurer";
            p.Skill = 55 + rng.Next(0, 25);
            p.Personality = "proud, ambitious, quick-witted";
            p.Goal = "to be the most famous adventurer in the Iliac Bay - more famous than the stranger";
            p.Bio = name + " is a sellsword who heard of the stranger's deeds and swore to outdo them.";
            p.Disposition = -5;
            p.Gold = 200;
            NpcWorldStore.World.Rival = new RivalState { Key = p.Key };
            NpcWorldStore.AddNews(p.Region, p.Town, "A sellsword named " + name + " is boasting they will outdo the stranger.");
            NpcHud.Say("Word reaches you: an adventurer named " + name + " has sworn to outdo you.", 6f);
            Note(name + " - a rival adventurer - has sworn to outdo you. Watch the taverns.");
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>A new job from a townsperson: the rival may want it too.</summary>
        public static string OnJobStarted(string questName)
        {
            NpcProfile rival = Profile();
            if (rival == null || rival.Status == "dead" || rival.Status == "jailed" || R.RaceQuest.Length > 0 ||
                string.IsNullOrEmpty(questName) || UnityEngine.Random.value > RaceChance)
                return "";
            R.RaceQuest = questName;
            R.RaceDeadline = NpcProfileStore.CurrentDay() + RaceDays;
            NpcWorldStore.MarkDirty();
            return "(Word is " + rival.Name + " is after this job too - finish it within " + RaceDays + " days or they will take the glory.)";
        }

        /// <summary>Each day the rival roams, claims bounties and may win a race for a job.</summary>
        public static void Daily(int today)
        {
            NpcProfile rival = Profile();
            if (rival == null || rival.Status == "dead")
                return;
            if (R.RaceQuest.Length > 0 && today > R.RaceDeadline)
            {
                // Reason: the race is real - the rival finishing first takes the player's job away, or there was no race to win.
                string raced = R.RaceQuest;
                R.RaceQuest = "";
                string lost = SocietySim.CanAct(rival) || rival.Status == "away" ? NpcJobs.Lose(raced) : null;
                if (lost != null)
                {
                    R.Score++;
                    NpcWorldStore.AddNews(rival.Region, rival.Town, rival.Name + " finished a job before the stranger could - and won't stop boasting about it.");
                    NpcProfileStore.AddMemory(rival, "I beat the stranger to a job. They are not so great.");
                    NpcHud.Say(rival.Name + " got there first - your job '" + lost + "' is gone.", 6f);
                    Note(rival.Name + " got there first and took the job '" + lost + "' - it is gone from your journal.");
                }
            }
            if (!SocietySim.CanAct(rival) && rival.Status != "away")
                return;
            if (UnityEngine.Random.value < MoveChance)
                Move(rival);
            // Reason: the rival's own exploits are news once in a while, not every few days in every town.
            if (UnityEngine.Random.value < ClaimChance && today - R.NewsDay >= NewsEveryDays)
            {
                R.Score++;
                R.NewsDay = today;
                NpcWorldStore.AddNews(rival.Region, rival.Town, rival.Name + " came back from a dungeon with a bounty and a fresh scar.");
            }
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Goes to another town the player knows in the same region (so the paths cross).</summary>
        static void Move(NpcProfile rival)
        {
            var towns = NpcWorldStore.World.Towns.FindAll(t => t.Region == rival.Region && t.Town != rival.Town && t.Journal.Count > 0);
            if (towns.Count == 0)
                return;
            TownState to = towns[UnityEngine.Random.Range(0, towns.Count)];
            rival.Town = to.Town;
            rival.Status = "home";
            rival.HomeKey = 0;
            NpcWorldStore.Record(to, rival.Name + ", the adventurer who rivals the stranger, arrived in town.");
        }

        /// <summary>The rival drinks in the tavern of the town they are in.</summary>
        public static NpcProfile InTavern(int building)
        {
            GameManager gm = GameManager.Instance;
            NpcProfile rival = Profile();
            if (rival == null || building == 0 || gm.PlayerEnterExit.BuildingType != DFLocation.BuildingTypes.Tavern ||
                !SocietySim.CanAct(rival) || rival.Town != gm.PlayerGPS.CurrentLocation.Name || rival.Region != gm.PlayerGPS.CurrentRegionName)
                return null;
            return rival;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            NpcProfile rival = Profile();
            if (rival == null)
                return;
            if (p == rival)
                sb.Append("YOU ARE THE PLAYER'S RIVAL ADVENTURER. Glory won so far - you: ").Append(R.Score).Append(", the player: ").Append(R.PlayerScore)
                  .Append(". Boast, tease, compete, propose a wager or a contest; respect grows if they best you fairly, hatred if they shame you. ")
                  .Append("Over time you may become friends, sworn enemies or even lovers - let it grow from how they treat you.\n");
            else if (p.Region == rival.Region && rival.Status != "dead")
                sb.Append("People talk of ").Append(rival.Name).Append(", an adventurer trying to outdo the player.\n");
        }

        static void Note(string text)
        {
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Rival", "", text);
        }
    }
}
