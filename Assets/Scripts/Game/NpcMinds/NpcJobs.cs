// NPC Minds - the jobs NPCs give. While a job is open its giver stays marked whenever the player is in their town
// (following them in the street, or at their house or workplace), so the player can always find them again. Telling
// the giver "I give up the job" ends it; the mark goes when the job is done or given up.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop;

namespace NpcMinds
{
    public static class NpcJobs
    {
        const float CheckSeconds = 2f;
        static float nextCheck;

        static readonly Regex GiveUp = new Regex(
            @"\b(cancel|abandon|quit|drop|give\s+up(\s+on)?|giving\s+up(\s+on)?|call\s+off|back\s+out\s+of|won'?t\s+do|not\s+doing)\b[^.?!]{0,30}\b(job|quest|task|contract|errand|work|plans?)\b",
            RegexOptions.IgnoreCase);

        class Job
        {
            public Quest Quest;
            public QuestGiverLink Link;
        }

        /// <summary>NPC jobs still running, each with the person who gave it.</summary>
        static List<Job> Open()
        {
            var open = new List<Job>();
            ulong[] uids = QuestMachine.Instance.GetAllActiveQuests();
            if (uids == null)
                return open;
            foreach (ulong uid in uids)
            {
                Quest q = QuestMachine.Instance.GetQuest(uid);
                if (q == null || q.QuestComplete || q.QuestTombstoned || string.IsNullOrEmpty(q.QuestName))
                    continue;
                QuestGiverLink link = NpcWorldStore.FindQuest(q.QuestName);
                if (link != null)
                    open.Add(new Job { Quest = q, Link = link });
            }
            return open;
        }

        /// <summary>Open NPC jobs and who gave each, for the Tasks journal.</summary>
        public static void ForTasks(List<Quest> quests, List<QuestGiverLink> links)
        {
            foreach (Job j in Open())
            {
                quests.Add(j.Quest);
                links.Add(j.Link);
            }
        }

        /// <summary>Where the giver can be found later, for the journal: their workplace, else their own house.</summary>
        public static string FindAt(NpcProfile giver)
        {
            try
            {
                string work = NpcWorkplace.Label(giver);
                if (!string.IsNullOrEmpty(work))
                    return work;
                int key = NpcPlanDeeds.BuildingOf(giver);
                if (key != 0)
                    return NpcPeopleFinder.BuildingName(key, giver);
                if (NpcRomance.EnsureHome(giver) && giver.HomeKey != 0 && !string.IsNullOrEmpty(giver.HomeName))
                    return giver.HomeName + " (their house)";
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds jobs: " + ex.Message);
            }
            return "the streets of " + giver.Town;
        }

        /// <summary>Keeps every open job's giver marked while the player is in the giver's town.</summary>
        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm.PlayerGPS;
            if (gm.PlayerEnterExit.IsPlayerInside || !gps.CurrentLocation.Loaded)
                return;
            try
            {
                foreach (Job j in Open())
                {
                    MarkTarget(j.Quest);
                    MarkPerson(NpcProfileStore.FindByKey(j.Link.NpcKey), gps);
                }
                // Reason: the one who holds the next chapter of a story is someone the player must find, like a job giver.
                SagaState saga = NpcSaga.Active;
                if (saga != null && saga.Next != null && saga.GiverKey.Length > 0)
                    MarkPerson(NpcProfileStore.FindByKey(saga.GiverKey), gps);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds jobs: " + ex.Message);
            }
        }

        /// <summary>Marks a person the player must find, in the street or at the building where they are.</summary>
        public static void MarkPerson(NpcProfile g, PlayerGPS gps)
        {
            if (g == null || g.Town != gps.CurrentLocation.Name || g.Region != gps.CurrentRegionName || NpcWaypoint.Has(g.Name))
                return;
            if (NpcCompanion.Active && NpcWorldStore.World.CompanionKey == g.Key)
                return;
            NpcPeopleFinder.Whereabouts w = NpcPeopleFinder.Where(g);
            if (w.Gone != null)
                return;
            if (w.Walker != null)
                NpcWaypoint.SetPerson(w.Walker.transform, g.Name, true);
            else if (w.Building != 0)
                NpcWaypoint.Set(w.Building, g.Name + " (" + w.Place + ")", true);
        }

        /// <summary>A job giver marked at their own house is there when the player walks in.</summary>
        public static NpcProfile GiverAt(int building)
        {
            if (building == 0)
                return null;
            foreach (Job j in Open())
            {
                NpcProfile g = NpcProfileStore.FindByKey(j.Link.NpcKey);
                if (AtHome(g, building) && g.Status != "dead" && g.Status != "away" && g.Status != "jailed" && g.Status != "exiled")
                    return g;
            }
            // Reason: street folk waiting for fetched items are marked at home too, so they must be there.
            foreach (ActivePlan plan in NpcPlan.All)
            {
                NpcProfile o = NpcProfileStore.FindByKey(plan.OwnerKey);
                if (AtHome(o, building) && NpcPlanFetch.OpenFor(o) != null)
                    return o;
            }
            return null;
        }

        /// <summary>True when this building is the house of somebody who is found at home (no workplace of their own).</summary>
        internal static bool AtHome(NpcProfile g, int building)
        {
            // Reason: the building the player walked into is known by its door - a built house has its own.
            return g != null && building != 0 && NpcSiteDoors.HomeDoor(g) == building && NpcPlanDeeds.BuildingOf(g) == 0;
        }

        /// <summary>The player tells the giver they give up: the job ends (as failed). Returns a line, or empty.</summary>
        public static string OnSaid(NpcProfile p, NpcReply r, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine))
                return "";
            bool words = GiveUp.IsMatch(playerLine) &&
                !Regex.IsMatch(playerLine, @"\b(won'?t|will\s+not|never|not\s+going\s+to|don'?t|until)\b[^.?!]{0,20}\b(quit|cancel|abandon|drop|give\s+up)\b", RegexOptions.IgnoreCase);
            bool giveUp = NpcMeaning.Judged ? NpcMeaning.Now.Player == NpcMeaning.GiveUp : words;
            // #region agent log
            if (giveUp || words)
                NpcHandover.Dbg("H48", "job give up judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"judged\":" + NpcHandover.B(NpcMeaning.Judged) +
                    ",\"words\":" + NpcHandover.B(words) + ",\"giveUp\":" + NpcHandover.B(giveUp) + "}");
            // #endregion
            bool planWords = words && Regex.IsMatch(playerLine, @"\bplans?\b", RegexOptions.IgnoreCase);
            if (giveUp && !planWords)
                foreach (Job j in Open())
                {
                    if (j.Link.NpcKey != p.Key)
                        continue;
                    j.Quest.EndQuest();
                    NpcWaypoint.Forget(p.Name);
                    return "(You gave up the job '" + j.Link.Title + "'. It is removed from your journal, and " + p.Name + " is no longer marked.)";
                }
            // Reason: "let us call off the plan" said to its owner must really end it - before, the owner agreed in words
            // while the plan ran on. Only the plain words count: a judged "give up" may be about something else.
            ActivePlan plan = planWords ? NpcPlan.Of(p.Key) : null;
            if (plan == null)
                return "";
            NpcPlan.Abandon(plan);
            // Reason: the same reply must not set the called-off plan up again.
            r.Plan = null;
            return "(You called off the plan '" + plan.Goal + "' with " + p.Name + ".)";
        }

        /// <summary>Someone else finished this job first: it ends (as failed). Returns its title, or null if it is not open.</summary>
        public static string Lose(string questName)
        {
            foreach (Job j in Open())
            {
                if (j.Quest.QuestName != questName)
                    continue;
                NpcProfile giver = NpcProfileStore.FindByKey(j.Link.NpcKey);
                j.Quest.EndQuest();
                if (giver != null)
                    NpcWaypoint.Forget(giver.Name);
                return j.Link.Title;
            }
            return null;
        }

        /// <summary>The job ended (done, failed or given up): the giver is no longer marked unless another job is open.</summary>
        public static void Ended(NpcProfile giver)
        {
            if (giver != null)
                NpcWaypoint.Forget(giver.Name);
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            foreach (Job j in Open())
                if (j.Link.NpcKey == p.Key)
                {
                    if (Done(j.Quest))
                        sb.Append("The player has DONE your job '").Append(j.Link.Title)
                          .Append("' and came back: thank them in your own words - the game pays them from your purse (the town purse adds what you lack) right now; do not name a sum yourself.\n");
                    else
                        sb.Append("The player is doing your job '").Append(j.Link.Title)
                          .Append("'. It is not done yet. If they clearly give it up (meaning.player give_up), accept it in your own words; the game ends the job.\n");
                }
        }

        /// <summary>F-quest-aware / D17: open jobs recognised next to player words; closed past jobs blocked.</summary>
        public static string Truth(NpcProfile p)
        {
            // Reason: Describe alone was ignored — amnesia on follow-up. Truth beside the player's line is heard.
            if (p == null)
                return "";
            List<string> open = new List<string>();
            foreach (Job j in Open())
                if (j.Link.NpcKey == p.Key && j.Link.Title != null && j.Link.Title.Length > 0)
                    open.Add(j.Link.Title);
            if (open.Count > 0)
                return OpenAwareTruth(open);
            bool gaveBefore = NpcWorldStore.World.QuestGivers.Exists(l => l.NpcKey == p.Key);
            // #region agent log
            NpcHandover.Dbg("H71", "job truth", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"gaveBefore\":" + NpcHandover.B(gaveBefore) + "}");
            // #endregion
            if (!gaveBefore)
                return "";
            // Reason: past giver, no open job — stop inventing progress on a job that is not running.
            return "\n(The truth the game knows: the stranger is NOT doing any job for you right now - any job you spoke of before is over or " +
                   "was never taken up. Do not ask how it went or what they found there, and do not act as if they went anywhere for you. " + NpcBrain.GameTag + ")";
        }

        /// <summary>F-quest-aware: Truth line when this person still has open job titles (live Open + heal).</summary>
        public static string OpenAwareTruth(List<string> titles)
        {
            if (titles == null || titles.Count == 0)
                return "";
            string first = titles[0];
            string more = titles.Count > 1 ? " (and " + (titles.Count - 1) + " more)" : "";
            return "\n(The truth the game knows: the stranger IS still on your open job '" + first + "'" + more +
                   ". Recognise follow-up about it; do not act puzzled or ask what job they mean. " + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// The player is back with the giver after doing the job: the quest's hand-in runs and the game pays the reward.
        /// Returns the line for the talk window, or empty.
        /// </summary>
        public static string HandIn(NpcProfile p)
        {
            if (p == null)
                return "";
            // Reason: a herb job forged as a dungeon quest, whose herbs the player already brought in a deal, is done too.
            if (p.Memories.Exists(m => m.Contains("brought me everything I asked for")))
            {
                string herbs = FulfilledByHerbs(p);
                if (herbs.Length > 0)
                    return herbs;
            }
            foreach (Job j in Open())
            {
                if (j.Link.NpcKey != p.Key || !Done(j.Quest))
                    continue;
                DaggerfallWorkshop.Game.Questing.Task paid = j.Quest.GetTask(new Symbol(QuestForge.PaidTask));
                // #region agent log
                NpcHandover.Dbg("H18", "job hand-in", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"quest\":" + NpcHandover.Q(j.Quest.QuestName) + ",\"hasPaidTask\":" + NpcHandover.B(paid != null) + "}");
                // #endregion
                if (paid == null || paid.IsTriggered)
                    continue;
                string from;
                int gold = PayReward(p, j, out from);
                if (gold <= 0)
                    return Broke(p, j);
                j.Quest.StartTask(new Symbol(QuestForge.PaidTask));
                NpcProfileStore.AddMemory(p, "The stranger came back and told me the job '" + j.Link.Title + "' is done. I paid them " + gold + " gold " + Mine(from) + ".");
                string made = NpcCraft.Made(p, j.Link.Title, "what they brought back for '" + j.Link.Title + "'");
                return "(You report the job '" + j.Link.Title + "' done. " + p.Name + " pays you " + gold + " gold " + Theirs(p, from) + "." + made + ")";
            }
            return "";
        }

        /// <summary>Herbs the player really brought fulfil this giver's open herb-gathering job: it pays and ends. Returns a line, or "".</summary>
        public static string FulfilledByHerbs(NpcProfile p)
        {
            if (p == null)
                return "";
            foreach (Job j in Open())
            {
                if (j.Link.NpcKey != p.Key || !NpcRemedy.IsGathering(new QuestRequest { Title = j.Link.Title }, ""))
                    continue;
                string from;
                int gold = PayReward(p, j, out from);
                if (gold <= 0)
                    return Broke(p, j);
                if (!Done(j.Quest))
                    j.Quest.StartTask(new Symbol(QuestForge.DoneTask));
                j.Quest.StartTask(new Symbol(QuestForge.PaidTask));
                NpcWaypoint.Forget(p.Name);
                NpcProfileStore.AddMemory(p, "The herbs the stranger brought fulfilled the job '" + j.Link.Title + "'. I paid them " + gold + " gold " + Mine(from) + ".");
                return "(The herbs you brought fulfil the job '" + j.Link.Title + "'. " + p.Name + " pays you " + gold + " gold " + Theirs(p, from) + ".)";
            }
            return "";
        }

        /// <summary>
        /// Takes the job's reward from the giver's purse, then the town purse, and records the ledger transfer.
        /// Returns the gold really paid (0 = nobody had coin); <paramref name="from"/> says who paid, for memory and talk.
        /// </summary>
        static int PayReward(NpcProfile p, Job j, out string from)
        {
            from = "";
            Item reward = j.Quest.GetItem(new Symbol("_reward_"));
            if (reward == null || reward.DaggerfallUnityItem == null)
                return 0;
            int promised = reward.DaggerfallUnityItem.stackCount;
            int own = Mathf.Clamp(p.Gold, 0, promised);
            TownSim ts = NpcEconomy.On ? NpcSimStore.Town(p.Region, p.Town) : null;
            int town = ts != null && ts.Purse > 0 ? Mathf.Min(ts.Purse, promised - own) : 0;
            int paid = own + town;
            if (paid <= 0)
                return 0;
            p.Gold -= own;
            if (town > 0)
                ts.Purse -= town;
            // Reason: "give pc _reward_" hands over this very stack, and the quest texts read its size, so the player
            // gets - and is told of - only the coin that really left a purse.
            reward.DaggerfallUnityItem.stackCount = paid;
            // Reason: "@" is the giver - "my" in their own memory, their name in the talk window and the ledger.
            from = own > 0 && town > 0 ? "(" + own + " from @ own purse, " + town + " from the town purse of " + p.Town + ")"
                 : own > 0 ? "from @ own purse" : "from the town purse of " + p.Town;
            if (paid < promised)
                from += " - all there was of the " + promised + " promised";
            int id = NpcLedger.Record("transfer", "completed", p.Key, p.Name, p.Region, p.Town,
                                      "reward: " + p.Name + " -> the stranger", paid + " gold for the job '" + j.Link.Title + "' " + Theirs(p, from) + ".", 0);
            // #region agent log
            NpcHandover.Dbg("H174", "job reward", "{\"id\":" + id + ",\"npc\":" + NpcHandover.Q(p.Name) + ",\"promised\":" + promised + ",\"own\":" + own +
                            ",\"town\":" + town + ",\"giverLeft\":" + p.Gold + ",\"purseLeft\":" + (ts != null ? ts.Purse : -1) + "}");
            // #endregion
            return paid;
        }

        static string Mine(string from) { return from.Replace("@", "my"); }
        static string Theirs(NpcProfile p, string from) { return from.Replace("@", p.Name + "'s"); }

        /// <summary>Neither the giver nor the town has a coin: the job stays open and the giver says so.</summary>
        static string Broke(NpcProfile p, Job j)
        {
            string memory = "The stranger finished the job '" + j.Link.Title + "', but I had no coin to pay them yet.";
            if (!p.Memories.Exists(m => m.Contains(memory)))
                NpcProfileStore.AddMemory(p, memory);
            return "(" + p.Name + " has not a coin to pay the reward for '" + j.Link.Title + "' right now - the job stays open until they can pay.)";
        }

        static bool Done(Quest q)
        {
            DaggerfallWorkshop.Game.Questing.Task done = q.GetTask(new Symbol(QuestForge.DoneTask));
            return done != null && done.IsTriggered;
        }

        /// <summary>A town job's building stays marked until the deed there is done.</summary>
        static void MarkTarget(Quest q)
        {
            Place place = q.GetPlace(new Symbol("_target_"));
            if (place == null || place.SiteDetails.buildingKey == 0 || place.SiteDetails.locationName != GameManager.Instance.PlayerGPS.CurrentLocation.Name)
                return;
            string name = place.SiteDetails.buildingName;
            if (string.IsNullOrEmpty(name))
                return;
            if (Done(q))
            {
                NpcWaypoint.Forget(name);
                return;
            }
            // Reason: sticky - a plain mark is dropped on arrival, and this tick would set it again and again.
            if (!NpcWaypoint.Has(name))
                NpcWaypoint.Set(place.SiteDetails.buildingKey, name, true);
        }
    }
}
