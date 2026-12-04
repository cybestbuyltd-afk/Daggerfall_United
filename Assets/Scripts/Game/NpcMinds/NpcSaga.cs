// NPC Minds - living stories. When the player starts something big with a townsperson (a plot against the king,
// thieves to stop, a hunt), it becomes a story of its own, like a second main quest. Each time a chapter ends the AI
// story director writes what happens next in this real town: who brings the next task (a plan that really runs),
// which other townsfolk are drawn in and need help (side missions that become real quests), and what the town hears.
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    [Serializable]
    public class SagaState
    {
        public string Title = "";
        public string Premise = "";
        public string Region = "";
        public string Town = "";
        public int Chapter;
        public List<string> Chapters = new List<string>();   // "day|chapter title|what happened"
        public string Objective = "";
        public string GiverKey = "";
        public string GiverName = "";
        public ActivePlan Next;                              // the task the giver hands over when you next talk
        public List<string> Cast = new List<string>();      // names of the people drawn into it
        public bool Ended;
        public int DirectingMinute = -1;                     // the director is writing (retry after a while)
    }

    public static class NpcSaga
    {
        const int MaxChapters = 8, RetryMinutes = 30;

        public static SagaState Active
        {
            get
            {
                List<SagaState> all = NpcWorldStore.World.Sagas;
                for (int i = all.Count - 1; i >= 0; i--)
                    if (!all[i].Ended)
                        return all[i];
                return null;
            }
        }

        // ------------------------------------------------------------------ beginning and progress

        public static void OnPlanStarted(ActivePlan plan, NpcProfile owner, string playerLine)
        {
            NpcHabits.Started(plan, owner, playerLine);
            SagaState s = Active;
            if (s != null)
            {
                plan.Story = plan.Story || s.Cast.Contains(owner.Name);
                if (plan.Story)
                    s.Objective = plan.Goal + ": " + NpcPlan.Describe(NpcPlan.Next(plan));
                return;
            }
            bool big = plan.Steps.Exists(x => x.Do == "fight" || x.Do == "quest");
            if (!big || !NpcMindsConfig.Settings.AllowStories)
                return;
            s = new SagaState
            {
                Title = Title(plan.Goal), Region = plan.Region, Town = plan.Town, Chapter = 1,
                Premise = (string.IsNullOrEmpty(playerLine) ? "" : "The player told " + owner.Name + ": \"" + NpcProfileStore.Clip(playerLine, 160) + "\". ") +
                          owner.Name + " (" + owner.Occupation + ") agreed to act: " + plan.Goal + ".",
                Objective = plan.Goal + ": " + NpcPlan.Describe(NpcPlan.Next(plan)),
                GiverKey = owner.Key, GiverName = owner.Name,
            };
            s.Chapters.Add(NpcWorldStore.Today() + "|Chapter 1 - It Begins|" + owner.Name + " and you set out: " + plan.Goal + ".");
            s.Cast.Add(owner.Name);
            plan.Story = true;
            NpcWorldStore.World.Sagas.Add(s);
            // Reason: finished stories are kept for the journal, but not without end.
            while (NpcWorldStore.World.Sagas.Count > 12)
            {
                int old = NpcWorldStore.World.Sagas.FindIndex(x => x.Ended);
                if (old < 0)
                    break;
                NpcWorldStore.World.Sagas.RemoveAt(old);
            }
            NpcWorldStore.Record(NpcWorldStore.Town(s.Region, s.Town), "A story begins: " + s.Title + ".");
            NpcHud.Say("A new story begins: " + s.Title + ". Press " + NpcMindsConfig.Settings.JournalKey + " to follow it.", 6f);
        }

        public static void OnPlanEnded(ActivePlan plan, bool success, string summary)
        {
            NpcHabits.Learn(plan, success, summary);
            NpcReputation.FromPlan(plan, success, summary);
            SagaState s = Active;
            if (s == null || !plan.Story)
                return;
            s.Chapters.Add(NpcWorldStore.Today() + "|" + (success ? "Done" : "A setback") + "|" + summary);
            Direct(s, summary);
        }

        /// <summary>A side mission of someone in the story ended: it becomes part of the tale.</summary>
        public static void OnQuestEnded(NpcProfile giver, string title, bool success)
        {
            SagaState s = Active;
            if (s == null || giver == null || !s.Cast.Contains(giver.Name))
                return;
            s.Chapters.Add(NpcWorldStore.Today() + "|Side story|" + (success ? "You helped " : "You failed ") + giver.Name + ": " + title + ".");
            NpcWorldStore.MarkDirty();
        }

        /// <summary>After talking with the one who brings the next part, their task begins for real.</summary>
        public static void OnTalkEnded(NpcProfile p, NpcTarget target)
        {
            SagaState s = Active;
            if (s == null || s.Next == null || s.GiverKey != p.Key || NpcPlan.Of(p.Key) != null)
                return;
            ActivePlan plan = s.Next;
            s.Next = null;
            plan.Story = true;
            string line = NpcPlan.Start(p, target, plan, "");
            if (line.Length > 0)
                NpcHud.Say("Story - " + s.Title + ": " + line, 7f);
            else
                s.Next = plan;   // Reason: the task could not start now (low trust, stories off); it waits for the next talk.
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Every few seconds: a story never stays stuck - a lost director reply is asked again, a giver who died
        /// is replaced by someone else in the story, and a story with nothing running moves on.</summary>
        public static void Tick()
        {
            SagaState s = Active;
            if (s == null || GameManager.Instance.PlayerEntity == null || !NpcMindsConfig.Settings.AllowStories)
                return;
            if (s.Next != null)
            {
                NpcProfile giver = NpcProfileStore.FindByKey(s.GiverKey);
                if (giver != null && giver.Status != "dead" && giver.Status != "exiled")
                    return;
                NpcProfile other = null;
                foreach (string name in s.Cast)
                {
                    NpcProfile c = NpcProfileStore.FindByName(s.Region, s.Town, name);
                    if (c != null && c != giver && c.Status != "dead" && c.Status != "exiled" && c.Occupation != "child")
                    {
                        other = c;
                        break;
                    }
                }
                ActivePlan next = s.Next;
                SetNext(s, other, next);
                NpcWorldStore.MarkDirty();
                return;
            }
            if (NpcPlan.All.Exists(x => x.Story))
                return;
            if (s.DirectingMinute >= 0 && NpcProfileStore.CurrentMinute() - s.DirectingMinute < RetryMinutes)
                return;
            string[] last = s.Chapters.Count > 0 ? s.Chapters[s.Chapters.Count - 1].Split(new[] { '|' }, 3) : new string[0];
            Direct(s, last.Length == 3 ? last[2] : s.Premise);
        }

        public static void Abandon()
        {
            SagaState s = Active;
            if (s == null)
                return;
            s.Ended = true;
            s.Objective = "You walked away from this story.";
            s.Chapters.Add(NpcWorldStore.Today() + "|The End|You walked away from it.");
            // Reason: the page says the giver will remember it, and their marker must not keep leading the player to them.
            NpcProfile giver = NpcProfileStore.FindByKey(s.GiverKey);
            if (giver != null)
            {
                NpcProfileStore.AddMemory(giver, "The stranger walked away from our story: " + s.Title + ".");
                NpcWaypoint.Forget(giver.Name);
            }
            foreach (ActivePlan plan in NpcPlan.All.ToArray())
                if (plan.Story)
                    NpcPlan.Abandon(plan);
            NpcWorldStore.MarkDirty();
        }

        // ------------------------------------------------------------------ the director

        static void Direct(SagaState s, string happened)
        {
            if (s.Chapter >= MaxChapters)
            {
                End(s, "And so the tale of " + s.Title + " comes to its end.");
                return;
            }
            NpcMindsSettings set = NpcMindsConfig.Settings;
            if (!set.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
            {
                Offline(s);
                return;
            }
            if (s.DirectingMinute >= 0 && NpcProfileStore.CurrentMinute() - s.DirectingMinute < RetryMinutes)
                return;
            s.DirectingMinute = NpcProfileStore.CurrentMinute();
            var messages = new List<string[]>
            {
                new[] { "system", DirectorPrompt(s, happened) },
                new[] { "user", "Write chapter " + (s.Chapter + 1) + " now. Reply with only the JSON object." },
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text => { s.DirectingMinute = -1; if (!Apply(s, text)) Offline(s); },
                err => { s.DirectingMinute = -1; Debug.LogWarning("NPC Minds story director: " + err); Offline(s); }));
        }

        static string DirectorPrompt(SagaState s, string happened)
        {
            var sb = new StringBuilder();
            sb.Append("You are the story director of a living Elder Scrolls II: Daggerfall adventure (3E 405). The player started a story ")
              .Append("with the townsfolk; you write what happens next, grounded in the REAL town, people and places below. ")
              .Append("Grow it like a real tale: clues, people drawn in, betrayals, allies, danger, a final confrontation and an ending ")
              .Append("within ").Append(MaxChapters).Append(" chapters. Every chapter gives the player one concrete task through a townsperson, and may give ")
              .Append("up to 2 other townsfolk a problem of their own caused by the events (side missions). Never touch the main quest. ")
              .Append("No graphic gore. Use only names and places from the lists.\n\n");
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            sb.Append("Player: ").Append(pe.Name).Append(", level ").Append(pe.Level).Append(' ').Append(pe.Career != null ? pe.Career.Name : "adventurer").Append(".\n");
            sb.Append("Story: ").Append(s.Title).Append(". How it began: ").Append(s.Premise).Append('\n');
            // Reason: Living World Main Quest - the pack's campaign writer gives the stories one greater tale to lean toward.
            sb.Append(NpcCampaign.Backdrop(s.Chapter));
            sb.Append("Chapters so far:\n");
            for (int i = Mathf.Max(0, s.Chapters.Count - 8); i < s.Chapters.Count; i++)
            {
                string[] c = s.Chapters[i].Split(new[] { '|' }, 3);
                sb.Append("- ").Append(c.Length == 3 ? c[1] + ": " + c[2] : s.Chapters[i]).Append('\n');
            }
            sb.Append("What just happened: ").Append(happened).Append('\n');
            sb.Append("People of ").Append(s.Town).Append(" (name, work, personality):\n");
            int n = 0;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(s.Region, s.Town))
            {
                if (p.Status == "dead" || p.Status == "exiled" || p.Occupation == "child" || n >= 14)
                    continue;
                sb.Append("- ").Append(p.Name).Append(", ").Append(p.Occupation).Append(", ").Append(p.Personality)
                  .Append(s.Cast.Contains(p.Name) ? " (already in the story)" : "").Append('\n');
                n++;
            }
            List<string> places = NpcTownGuide.PlaceNames(14);
            if (places.Count > 0)
                sb.Append("Places in town: ").Append(string.Join(", ", places.ToArray())).Append(".\n");
            List<string> dungeons = SocietySim.NearbyDungeons(3);
            if (dungeons.Count > 0)
                sb.Append("Dangerous places nearby (reachable with a quest step): ").Append(string.Join(", ", dungeons.ToArray())).Append(".\n");
            sb.Append("\nTask steps (\"do\"): follow (the giver comes along and fights), rally (count 1-3 helpers, who), guards (the watch joins), ")
              .Append("go (place), fight (place, foe, count 1-4, who), talk (name), spread (text), ")
              .Append("quest (kind bounty|retrieve|clear_house, foe, title max 4 words, text = brief) - a real journal quest at a dungeon or a house, ")
              .Append("errand (the giver goes ALONE to place, text, count + who = people they bring), meet (place + hour 0-23 where the giver waits), ")
              .Append("accuse (name + text: report a townsperson to the watch), tell (name + text: pass word to someone), give (count gold, name), ")
              .Append("report (back to the giver). Foes: ").Append(NpcPlanParty.FoeList()).Append(".\n");
            sb.Append("Side mission kinds: bounty, retrieve, clear_house; foes: ").Append(QuestForge.AllowedFoesText()).Append('\n');
            // Reason: a description in the skeleton came back word for word as the title ("story title (keep the same once set)").
            sb.Append("\nReply with ONLY this JSON:\n{\"title\":").Append(fsJsonPrinter.CompressedJson(new fsData(s.Title))).Append(",\"chapter\":\"a short chapter name\",")
              .Append("\"story\":\"what happens next, 2-4 sentences\",\"giver\":\"townsperson who brings the task\",\"objective\":\"the task in one line\",")
              .Append("\"steps\":[{\"do\":\"...\"}],\"side\":[{\"giver\":\"name\",\"kind\":\"bounty\",\"foe\":\"\",\"text\":\"their problem in their words\"}],")
              .Append("\"news\":\"one line the town hears\",\"ending\":false}\n")
              .Append("Set ending true (with empty steps) only when the story has reached its natural end.\n");
            return sb.ToString();
        }

        static bool Apply(SagaState s, string text)
        {
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !NpcJsonSafe.Parse(text.Substring(a, b - a + 1), out data) || !data.IsDictionary)
                return false;
            Dictionary<string, fsData> d = data.AsDictionary;
            string story = Str(d, "story");
            if (story.Length == 0)
                return false;
            string title = Str(d, "title");
            if (title.Length > 2 && s.Chapter <= 1 && title.IndexOf('(') < 0)
                s.Title = NpcProfileStore.Clip(title, 40);
            s.Chapter++;
            // Reason: the AI names it "Chapter 2 - Shadows Gather" itself; the game adds the number, so it showed twice.
            string name = System.Text.RegularExpressions.Regex.Replace(Str(d, "chapter"), @"^\s*chapter\s+\w+\s*[-:.]*\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            string chapter = "Chapter " + s.Chapter + " - " + NpcProfileStore.Clip(name.Length > 0 ? name : "What Came Next", 40);
            Tell(s, chapter, story, Str(d, "news"));
            fsData endFlag;
            if (d.TryGetValue("ending", out endFlag) && endFlag.IsBool && endFlag.AsBool)
            {
                End(s, story);
                return true;
            }

            NpcProfile giver = NpcProfileStore.FindByName(s.Region, s.Town, Str(d, "giver"));
            if (giver == null || giver.Status == "dead" || giver.Occupation == "child")
                giver = NpcProfileStore.FindByKey(s.GiverKey);
            var planData = new Dictionary<string, fsData>();
            planData["goal"] = new fsData(Str(d, "objective"));
            fsData steps;
            if (d.TryGetValue("steps", out steps))
                planData["steps"] = steps;
            ActivePlan next = NpcPlan.Parse(planData) ?? FallbackPlan(chapter, story);
            SetNext(s, giver, next);

            fsData side;
            if (d.TryGetValue("side", out side) && side.IsList)
            {
                int count = 0;
                foreach (fsData item in side.AsList)
                {
                    if (!item.IsDictionary || count >= 2)
                        continue;
                    Dictionary<string, fsData> m = item.AsDictionary;
                    NpcProfile who = NpcProfileStore.FindByName(s.Region, s.Town, Str(m, "giver"));
                    if (who == null || who == giver || who.Status == "dead" || NpcNeeds.Has(who))
                        continue;
                    string kind = Str(m, "kind").ToLowerInvariant();
                    if (kind != "bounty" && kind != "retrieve" && kind != "clear_house")
                        kind = "bounty";
                    NpcNeeds.Set(who, kind, Str(m, "foe"), Str(m, "text").Length > 0 ? Str(m, "text") : "Since " + s.Title + " began, I need help.");
                    NpcProfileStore.AddMemory(who, "I am caught up in what is happening: " + s.Title + ".");
                    if (!s.Cast.Contains(who.Name))
                        s.Cast.Add(who.Name);
                    count++;
                }
            }
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            return true;
        }

        /// <summary>Without the AI the story still moves: the one behind it fled to a hideout, then it ends.</summary>
        static void Offline(SagaState s)
        {
            if (s.Chapter >= 3)
            {
                End(s, "With the ringleader gone, " + s.Town + " breathes again. The tale of " + s.Title + " is told in every tavern.");
                return;
            }
            s.Chapter++;
            string chapter = "Chapter " + s.Chapter + " - The Ringleader";
            string story = "Word comes that the one behind it all has fled to a hideout outside " + s.Town + ". It will not be over until they are dealt with.";
            Tell(s, chapter, story, "They say the stranger is hunting the one behind the trouble in " + s.Town + ".");
            SetNext(s, NpcProfileStore.FindByKey(s.GiverKey), FallbackPlan(chapter, story));
            NpcWorldStore.MarkDirty();
        }

        static ActivePlan FallbackPlan(string chapter, string story)
        {
            var plan = new ActivePlan { Goal = "end it at the hideout" };
            plan.Steps.Add(new PlanStep { Do = "quest", Kind = "bounty", Foe = "Rogue", Title = "The Ringleader", Text = NpcProfileStore.Clip(story, 200) });
            plan.Steps.Add(new PlanStep { Do = "report" });
            return plan;
        }

        static void SetNext(SagaState s, NpcProfile giver, ActivePlan next)
        {
            if (giver == null)
            {
                End(s, "No one is left to carry the story on.");
                return;
            }
            s.Next = next;
            s.GiverKey = giver.Key;
            s.GiverName = giver.Name;
            s.Objective = "Talk to " + giver.Name + " in " + s.Town + " (marked whenever you are there) - " + next.Goal + ".";
            if (!s.Cast.Contains(giver.Name))
                s.Cast.Add(giver.Name);
            NpcProfileStore.AddMemory(giver, "I have the next part of " + s.Title + " to tell the stranger: " + next.Goal + ".");
            NpcHud.Say("Next: " + s.Objective, 6f);
        }

        static void Tell(SagaState s, string chapter, string story, string news)
        {
            s.Chapters.Add(NpcWorldStore.Today() + "|" + chapter + "|" + NpcProfileStore.Clip(story, 500));
            TownState t = NpcWorldStore.Town(s.Region, s.Town);
            NpcWorldStore.Record(t, s.Title + " - " + chapter + ": " + NpcProfileStore.Clip(story, 160));
            if (news.Length > 0)
                NpcWorldStore.AddNews(s.Region, s.Town, NpcProfileStore.Clip(news, 150));
            NpcHud.Say(s.Title + " - " + chapter, 6f);
            NpcHud.Say(NpcProfileStore.Clip(story, 160), 8f);
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Story", s.Title, chapter + "\n" + story);
        }

        static void End(SagaState s, string words)
        {
            s.Ended = true;
            s.Next = null;
            s.Objective = "The story is over.";
            s.Chapters.Add(NpcWorldStore.Today() + "|The End|" + NpcProfileStore.Clip(words, 400));
            NpcWorldStore.Record(NpcWorldStore.Town(s.Region, s.Town), "The story of " + s.Title + " has ended.");
            NpcWorldStore.AddDeed("saw the story of " + s.Title + " through to its end");
            NpcCampaign.Ended(s);
            NpcHud.Say("The story of " + s.Title + " has ended.", 6f);
            NpcWorldStore.MarkDirty();
        }

        // ------------------------------------------------------------------ what people know

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            SagaState s = Active;
            if (s == null || s.Chapters.Count == 0)
                return;
            string[] last = s.Chapters[s.Chapters.Count - 1].Split(new[] { '|' }, 3);
            string latest = last.Length == 3 ? last[2] : "";
            if (s.Next != null && s.GiverKey == p.Key)
                sb.Append("A STORY IS UNFOLDING: \"").Append(s.Title).Append("\". Latest: ").Append(latest).Append('\n')
                  .Append("YOU bring the player the next part now: ").Append(s.Next.Goal).Append(". Tell them in your own words what is going on ")
                  .Append("and what must be done (it starts when this talk ends). Do not fill plan for it.\n");
            else if (s.Cast.Contains(p.Name))
                sb.Append("You are part of the story \"").Append(s.Title).Append("\" unfolding around the player. Latest: ").Append(latest)
                  .Append(" The player's task now: ").Append(s.Objective).Append('\n');
            else if (p.Town == s.Town)
                sb.Append("Talk of the town (you only know rumours): ").Append(NpcProfileStore.Clip(latest, 160)).Append('\n');
        }

        static string Title(string goal)
        {
            string g = NpcProfileStore.Clip(goal ?? "A Dangerous Matter", 40).Trim();
            return g.Length == 0 ? "A Dangerous Matter" : char.ToUpperInvariant(g[0]) + g.Substring(1);
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString.Trim() : "";
        }
    }
}
