// NPC Minds - builds real Daggerfall quests from AI-written text using safe, tested QBN templates
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public class QuestRequest
    {
        public string Kind = "";      // clear_house | bounty | retrieve
        public string Foe = "";
        public string Title = "";
        public string Brief = "";
        public string Success = "";
    }

    public static class QuestForge
    {
        public const string QuestPrefix = "NPCM";
        public const int MaxActiveQuests = 2;

        // Reason: only foes known to Quests-Foes.txt; invalid names would make the quest fail to parse.
        public static readonly string[] HouseFoes = { "Giant_rat", "Giant_bat", "Spider", "Imp", "Thief", "Burglar", "Rogue", "Zombie", "Skeletal_warrior" };
        public static readonly string[] RemoteFoes =
        {
            "Rogue", "Thief", "Assassin", "Barbarian", "Warrior", "Nightblade", "Sorcerer", "Mage", "Orc", "Orc_sergeant",
            "Orc_shaman", "Harpy", "Werewolf", "Wereboar", "Skeletal_warrior", "Zombie", "Ghost", "Mummy", "Spriggan", "Grizzley_bear"
        };

        public static string AllowedFoesText()
        {
            return "clear_house foes: " + string.Join(", ", HouseFoes) + ". bounty/retrieve foes: " + string.Join(", ", RemoteFoes) + ".";
        }

        public static int CountActive()
        {
            ulong[] uids = QuestMachine.Instance.GetAllActiveQuests();
            if (uids == null)
                return 0;
            int n = 0;
            foreach (ulong uid in uids)
            {
                Quest q = QuestMachine.Instance.GetQuest(uid);
                if (q != null && !string.IsNullOrEmpty(q.QuestName) && q.QuestName.StartsWith(QuestPrefix, StringComparison.OrdinalIgnoreCase))
                    n++;
            }
            return n;
        }

        /// <summary>Builds, parses and starts the quest. Returns the started quest's title, or null on failure.</summary>
        public static string TryStart(NpcProfile giver, QuestRequest req)
        {
            bool inTown = GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.CurrentLocation.Loaded;
            string kind = (req.Kind ?? "").ToLowerInvariant();
            if (kind != "clear_house" && kind != "bounty" && kind != "retrieve")
                kind = inTown ? "clear_house" : "bounty";
            // Reason: "keep watch at Privateer's Hold" came back as clear_house and sent the player to a house in town.
            NpcWorldPlaces.Place named = NpcWorldPlaces.ByName((req.Title ?? "") + " " + (req.Brief ?? ""));
            if (kind == "clear_house" && (!inTown || named != null))
                kind = "bounty";

            string foe = PickFoe(req.Foe, kind == "clear_house" ? HouseFoes : RemoteFoes, kind);
            string title = CleanTitle(req.Title, kind);
            string brief = CleanText(req.Brief, 320);
            // Reason: the job is sent to the real dungeon the NPC named ("watch Privateer's Hold" went to some other ruin);
            // only when that one cannot hold a quest does the quest pick its own and the journal drop the name.
            DaggerfallConnect.DFLocation aim = kind != "clear_house" && named != null ? Dungeon(named.Name) : new DaggerfallConnect.DFLocation();
            if (aim.Loaded)
                named = null;
            if (named != null)
            {
                string any = System.Text.RegularExpressions.Regex.Escape(named.Name);
                title = System.Text.RegularExpressions.Regex.Replace(title, any, "the Hideout", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                brief = System.Text.RegularExpressions.Regex.Replace(brief, any, "___target_", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }
            if (brief.Length == 0)
                brief = DefaultBrief(kind, foe);
            string success = CleanText(req.Success, 200);
            if (success.Length == 0)
                success = "It is done. " + giver.Name + " will be glad to hear it.";

            string questName = NpcWorldStore.NextQuestName();
            string[] source = Build(questName, kind, foe, title, brief, success, CleanText(giver.Name, 40), CleanText(giver.Town, 40),
                                    CleanText(NpcJobs.FindAt(giver), 60));

            Quest quest = QuestMachine.Instance.ParseQuest(questName, source);
            // #region agent log
            NpcHandover.Dbg("H18", "quest parse", "{\"quest\":" + NpcHandover.Q(questName) + ",\"kind\":" + NpcHandover.Q(kind) + ",\"ok\":" + NpcHandover.B(quest != null) + "}");
            // #endregion
            if (quest == null)
            {
                Debug.LogWarning("NPC Minds: generated quest failed to parse:\n" + string.Join("\n", source));
                return null;
            }
            if (aim.Loaded)
                AimAt(quest, aim);
            QuestMachine.Instance.StartQuest(quest);
            NpcWorldStore.LinkQuest(questName, giver.Key, title);
            NpcWorldStore.Save();
            LastQuestName = questName;
            LastPlace = PlaceOf(quest);
            MarkTarget(quest);
            return title;
        }

        /// <summary>The region's dungeon of that name (not Loaded when there is none).</summary>
        static DaggerfallConnect.DFLocation Dungeon(string name)
        {
            DaggerfallConnect.DFLocation loc = new DaggerfallConnect.DFLocation();
            bool found = EnumMarkers != null &&
                         DaggerfallWorkshop.DaggerfallUnity.Instance.ContentReader.GetLocation(GameManager.Instance.PlayerGPS.CurrentRegionName, name, out loc) && loc.HasDungeon;
            return found ? loc : new DaggerfallConnect.DFLocation();
        }

        // Reason: DFU only picks a random dungeon for "remote dungeon"; its own marker scan is private.
        static readonly System.Reflection.MethodInfo EnumMarkers = typeof(Place).GetMethod("EnumerateDungeonQuestMarkers",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        /// <summary>Points the parsed quest's _target_ at this dungeon, before it starts and places its foe there.</summary>
        static void AimAt(Quest quest, DaggerfallConnect.DFLocation loc)
        {
            Place place = quest.GetPlace(new Symbol("_target_"));
            if (place == null)
                return;
            object[] args = { loc, null, null };
            try
            {
                EnumMarkers.Invoke(place, args);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds quest aim: " + ex.Message);
                return;
            }
            // #region agent log
            NpcHandover.Dbg("H69", "quest aim", "{\"dungeon\":" + NpcHandover.Q(loc.Name) + ",\"spawn\":" + NpcHandover.B(args[1] != null) + ",\"item\":" + NpcHandover.B(args[2] != null) + "}");
            // #endregion
            if (args[1] == null && args[2] == null)
                return;
            var s = new DaggerfallWorkshop.SiteDetails();
            s.questUID = quest.UID;
            s.siteType = DaggerfallWorkshop.SiteTypes.Dungeon;
            s.mapId = loc.MapTableData.MapId;
            s.locationId = loc.Exterior.ExteriorData.LocationId;
            s.regionIndex = loc.RegionIndex;
            s.regionName = loc.RegionName;
            s.locationName = loc.Name;
            s.questSpawnMarkers = (DaggerfallWorkshop.QuestMarker[])args[1];
            s.questItemMarkers = (DaggerfallWorkshop.QuestMarker[])args[2];
            place.SiteDetails = s;
        }

        /// <summary>Name and real place of the last quest started, so the giver's story can name where it is.</summary>
        public static string LastQuestName = "", LastPlace = "";

        static string PlaceOf(Quest quest)
        {
            try
            {
                Place place = quest.GetPlace(new Symbol("_target_"));
                if (place == null)
                    return "";
                SiteDetails site = place.SiteDetails;
                return !string.IsNullOrEmpty(site.buildingName) ? site.buildingName : site.locationName ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        static string[] Build(string name, string kind, string foe, string title, string brief, string success, string giver, string town, string findAt)
        {
            string foeName = foe.Replace('_', ' ').ToLowerInvariant();
            var l = new List<string>();
            l.Add("Quest: " + name);
            l.Add("DisplayName: " + title);
            l.Add("");
            l.Add("QRC:");
            l.Add("");
            l.Add("QuestComplete:  [1004]");
            l.Add("<ce>" + success + " You take _reward_ gold.");
            l.Add("");
            l.Add("Message:  1020");
            l.Add("%qdt:");
            l.Add(" JOB: " + title);
            foreach (string line in Wrap("GIVEN BY: " + giver + " of " + town + ". Find them at " + findAt +
                                         " - marked for you whenever you are in " + town + ", until the job is done or you give it up.", 56))
                l.Add(" " + line);
            if (kind == "clear_house")
                l.Add(" GO TO: _target_ (a building HERE in " + town + ", marked on your map)");
            else
                l.Add(" GO TO: ___target_ in ____target_ (marked on your travel map)");
            l.Add(" WHAT HAPPENED:");
            foreach (string line in Wrap(brief, 56))
                l.Add(" " + line);
            if (kind == "retrieve")
                l.Add(" DO: find the lost item there and pick it up. A " + foeName + " guards the place.");
            else if (kind == "clear_house")
                l.Add(" DO: go inside and kill the " + foeName + ".");
            else
                l.Add(" DO: find the " + foeName + " there and kill it.");
            l.Add(" REWARD: _reward_ gold - go back to " + giver + " and talk to them to be paid.");
            l.Add(kind == "clear_house" ? " TIME: 2 days." : " TIME: =timeLimit_ days.");
            l.Add(" TO GIVE UP: tell " + giver + " you give up the job.");
            l.Add("");
            l.Add("Message:  1030");
            l.Add("<ce>" + success);
            l.Add("<ce>Go back to " + giver + " for your reward.");
            l.Add("");
            // Reason: like a vanilla quest, the deed is only half of it - the giver pays when the player returns.
            l.Add("Message:  1031");
            l.Add("%qdt:");
            l.Add(" JOB DONE: " + title);
            foreach (string line in Wrap("Now return to " + giver + " of " + town + " - at " + findAt +
                                         ", marked whenever you are in " + town + " - and talk to them to collect _reward_ gold.", 56))
                l.Add(" " + line);
            l.Add("");
            l.Add("QBN:");
            l.Add("");
            l.Add("Item _reward_ gold");
            if (kind == "retrieve")
                l.Add("Item _relic_ trinket");
            if (kind == "clear_house")
            {
                l.Add("Place _target_ local house2");
                l.Add("Clock _timeLimit_ 2.00:00");
            }
            else
            {
                l.Add("Place _target_ remote dungeon");
                l.Add("Clock _timeLimit_ 00:00 0 flag 17 range 0 2");
            }
            l.Add("Foe _foe_ is " + foe);
            l.Add("");
            l.Add("\tstart timer _timeLimit_");
            l.Add("\treveal _target_");
            l.Add("\tlog 1020 step 0");
            if (kind == "retrieve")
                l.Add("\tplace item _relic_ at _target_");
            l.Add("\tplace foe _foe_ at _target_");
            l.Add("");
            l.Add("_timeLimit_ task:");
            l.Add("\tend quest");
            l.Add("");
            l.Add("_done_ task:");
            l.Add(kind == "retrieve" ? "\tclicked item _relic_ say 1030" : "\tkilled 1 _foe_ saying 1030");
            l.Add("\tstop timer _timeLimit_");
            l.Add("\tlog 1031 step 1");
            l.Add("");
            l.Add("variable " + PaidTask);
            l.Add("_handin_ task:");
            l.Add("\twhen " + DoneTask + " and " + PaidTask);
            l.Add("\tgive pc _reward_");
            l.Add("\tend quest");
            return l.ToArray();
        }

        public const string DoneTask = "_done_", PaidTask = "_paid_";

        /// <summary>A town job's building is shown on the map and guided to, as the journal promises.</summary>
        static void MarkTarget(Quest quest)
        {
            try
            {
                Place place = quest.GetPlace(new Symbol("_target_"));
                int key = place != null ? place.SiteDetails.buildingKey : 0;
                // #region agent log
                NpcHandover.Dbg("H18", "quest target", "{\"quest\":" + NpcHandover.Q(quest.QuestName) + ",\"building\":" + key + ",\"name\":" + NpcHandover.Q(place != null ? place.SiteDetails.buildingName : "") + "}");
                // #endregion
                if (key != 0 && place.SiteDetails.locationName == GameManager.Instance.PlayerGPS.CurrentLocation.Name)
                    NpcWaypoint.Set(key, place.SiteDetails.buildingName, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds quest mark: " + ex.Message);
            }
        }

        static string PickFoe(string wanted, string[] allowed, string kind)
        {
            string w = (wanted ?? "").Trim().Replace(' ', '_');
            foreach (string f in allowed)
            {
                if (string.Equals(f, w, StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            if (kind == "clear_house") return "Giant_rat";
            if (kind == "retrieve") return "Skeletal_warrior";
            return "Rogue";
        }

        static string DefaultBrief(string kind, string foe)
        {
            string f = foe.Replace('_', ' ').ToLowerInvariant();
            if (kind == "clear_house") return "Something foul has moved in. Clear out the " + f + ".";
            if (kind == "retrieve") return "Recover a keepsake taken to that place. A " + f + " guards it.";
            return "A " + f + " has been troubling folk. End it.";
        }

        /// <summary>Removes characters that QBN treats as macros or markup (_ = % [ ] &lt; &gt; etc).</summary>
        public static string CleanText(string s, int max)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '\n' || c == '\r' || c == '\t')
                    sb.Append(' ');
                else if (char.IsLetterOrDigit(c) || c == ' ' || ".,!?'-:;()\"".IndexOf(c) >= 0)
                    sb.Append(c);
            }
            string clean = sb.ToString().Trim();
            while (clean.Contains("  "))
                clean = clean.Replace("  ", " ");
            return NpcProfileStore.Clip(clean, max);
        }

        static string CleanTitle(string s, string kind)
        {
            string t = CleanText(s, 32).Replace(":", "").Replace("\"", "");
            if (t.Length >= 3)
                return t;
            if (kind == "clear_house") return "Unwanted Guests";
            if (kind == "retrieve") return "A Lost Keepsake";
            return "A Debt in Blood";
        }

        public static List<string> Wrap(string text, int width)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text))
                return lines;
            var line = new StringBuilder();
            foreach (string word in text.Split(' '))
            {
                if (word.Length == 0)
                    continue;
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    lines.Add(line.ToString());
                    line.Length = 0;
                }
                if (line.Length > 0)
                    line.Append(' ');
                line.Append(word);
            }
            if (line.Length > 0)
                lines.Add(line.ToString());
            return lines;
        }
    }
}
