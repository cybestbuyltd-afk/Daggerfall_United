// NPC Minds - what a finished plan changes. Like a finished quest it has a result the player sees in a window and feels
// in the game: the AI judges what came of it from what really happened (the owner's life goal moves on, people think
// differently of the player, the town hears of it, a reward), and every effect is applied for real.
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcPlanOutcome
    {
        const int MaxGold = 150, MaxStanding = 10, MaxOpinion = 15, MaxPeople = 3;

        static readonly List<string[]> waiting = new List<string[]>();   // { title, text } to show once the HUD is up

        public static void Settle(ActivePlan plan, NpcProfile owner, bool success, string summary)
        {
            if (!success)
            {
                var failed = new List<string> { summary };
                StepLines(plan, failed);
                failed.Add("");
                failed.Add(OwnFailure(plan) != null ? "" : OwnerLine(owner, -5));
                Show((summary.StartsWith("Called off: ") ? "Plan called off: " : "Plan failed: ") + plan.Goal, failed, plan);
                return;
            }
            // Reason: "go tell the innkeeper I'm late" is a service the owner did ALONE for the player - judged as the
            // player's own deed it paid +12 opinion, town standing and news for nothing the player did, while the wage stayed unpaid.
            if (owner != null && IsService(plan))
            {
                // #region agent log
                NpcHandover.Dbg("H82", "errand is a service", "{\"npc\":" + NpcHandover.Q(owner.Name) + ",\"goal\":" + NpcHandover.Q(plan.Goal) + "}");
                // #endregion
                bool paid = plan.Steps.Exists(st => st.Do == "give" && st.Done);
                NpcProfileStore.AddMemory(owner, "I did the stranger's errand (" + plan.Goal + ")" + (paid ? " and they paid me as agreed." : "; they owe me whatever they promised for it."));
                Show("Errand done: " + plan.Goal, new List<string> { summary, "", owner.Name + " did this for you. " +
                    (paid ? "You paid what you agreed." : "Settle whatever you agreed when you see " + (owner.Gender == "Male" ? "him" : "her") + ".") }, plan);
                return;
            }
            // Reason: a story chapter is real work too - its giver pays from their own purse, like any plan.
            int baseGold = owner != null ? Mathf.Min(owner.Gold / 2, 20 + 10 * GameManager.Instance.PlayerEntity.Level) : 0;
            // Reason: a job's own reward, gold the owner already handed over, or a promised discount is the pay - not a second purse.
            if (plan.Steps.Exists(st => st.Done && !st.Skipped && (st.Do == "quest" || (st.Do == "give" && st.Name.Length == 0))) ||
                (owner != null && owner.Discount > 0 && owner.DiscountUntilDay >= NpcWorldStore.Today()) || plan.Paid)
                baseGold = -1;
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (owner == null || plan.Story || !s.AiEnabled || !NpcMindsConfig.HasKey)
            {
                Offline(plan, owner, summary, baseGold);
                return;
            }
            var messages = new List<string[]>
            {
                new[] { "system", Prompt(plan, owner, summary) },
                new[] { "user", "Judge the outcome now. Reply with only the JSON object." },
            };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text => { if (!Apply(plan, owner, text, baseGold)) Offline(plan, owner, summary, baseGold); },
                err => { Debug.LogWarning("NPC Minds plan outcome: " + err); Offline(plan, owner, summary, baseGold); }));
        }

        /// <summary>The owner did every step alone for the player (errands, then reporting back).</summary>
        public static bool IsService(ActivePlan plan)
        {
            return plan.Steps.Exists(st => st.Do == "errand" && st.Done) && Alone(plan);
        }

        /// <summary>
        /// The owner's own errand failed for a reason of the world (the person is in jail, dead, away): the line that says
        /// why, or null when the player had a part in it. Reason: "no step you took part in came off" and -5 opinion
        /// blamed the player for Vannolda being in jail.
        /// </summary>
        public static string OwnFailure(ActivePlan plan)
        {
            if (!Alone(plan) || !plan.Steps.Exists(st => st.Do == "errand" && st.Skipped) || plan.Progress == null || plan.Progress.Count == 0)
                return null;
            string last = plan.Progress[plan.Progress.Count - 1];
            return last.Length > 6 && last[2] == ':' ? last.Substring(6) : last;
        }

        /// <summary>Every step is the owner's errand, a report back, or the player's pay - nothing the player does with them.</summary>
        public static bool Alone(ActivePlan plan)
        {
            return plan.Steps.Exists(st => st.Do == "errand") &&
                   plan.Steps.TrueForAll(st => st.Skipped || st.Do == "errand" || st.Do == "report" || st.Do == "give");
        }

        /// <summary>
        /// "Carried out: ..." and "Did not happen: ..." from the real steps. Returns true when every step that achieves
        /// something was carried out. Reason: with the AI off, the window printed the hoped-for outcome ("the street
        /// is safe") even when half the steps were skipped.
        /// </summary>
        public static bool StepLines(ActivePlan plan, List<string> lines)
        {
            var done = new List<string>();
            var missed = new List<string>();
            foreach (PlanStep st in plan.Steps)
            {
                if (st.Do == "report" || st.Do == "follow" || st.Do == "rally")
                    continue;
                if (st.Done && NpcPlanTrack.Counts(st))
                    done.Add(NpcPlan.Describe(st));
                else if (st.Skipped || !st.Done)
                    missed.Add(NpcPlan.Describe(st));
            }
            if (done.Count > 0)
                lines.Add("Carried out: " + string.Join("; ", done.ToArray()) + ".");
            if (missed.Count > 0)
                lines.Add("Did not happen: " + string.Join("; ", missed.ToArray()) + ".");
            return missed.Count == 0;
        }

        static void Offline(ActivePlan plan, NpcProfile owner, string summary, int gold)
        {
            var lines = new List<string> { summary };
            bool all = StepLines(plan, lines);
            if (!string.IsNullOrEmpty(plan.Outcome))
                lines.Add(all ? plan.Outcome : "Not all of it came off, so this is not sure yet: " + plan.Outcome + ".");
            lines.Add("");
            lines.Add(OwnerLine(owner, 12));
            lines.Add("The town hears how you helped (+3 standing).");
            int paid = Pay(owner, gold);
            if (paid > 0)
                lines.Add(owner.Name + " gives you " + paid + " gold.");
            Show("Plan complete: " + plan.Goal, lines, plan);
        }

        static string OwnerLine(NpcProfile owner, int change)
        {
            return owner == null ? "" : owner.Name + (change >= 0 ? " thinks better of you (+" : " is disappointed (") + change + ").";
        }

        static int Pay(NpcProfile owner, int gold)
        {
            if (owner == null || gold <= 0)
                return 0;
            gold = Mathf.Min(gold, Mathf.Max(0, owner.Gold));
            owner.Gold -= gold;
            GameManager.Instance.PlayerEntity.GoldPieces += gold;
            return gold;
        }

        static string Prompt(ActivePlan plan, NpcProfile owner, string summary)
        {
            var sb = new StringBuilder();
            sb.Append("You judge the outcome of a finished plan in an Elder Scrolls II: Daggerfall game, in ").Append(plan.Town).Append(", 3E 405. ")
              .Append("Decide what REALLY came of it - grounded in what happened, never inventing fights or deaths that did not happen.\n");
            sb.Append("Plan with ").Append(owner.Name).Append(" (").Append(owner.Occupation).Append("): ").Append(plan.Goal).Append(".\n");
            if (!string.IsNullOrEmpty(plan.Outcome))
                sb.Append("What success was meant to bring: ").Append(plan.Outcome).Append(".\n");
            sb.Append(owner.Name).Append("'s life goal: ").Append(owner.Goal).Append(". Purse: ").Append(owner.Gold).Append(" gold.\n");
            sb.Append("Steps: ").Append(NpcPlan.Steps(plan)).Append('\n');
            if (plan.Progress != null && plan.Progress.Count > 0)
                sb.Append("What happened: ").Append(string.Join("; ", plan.Progress.ToArray())).Append(".\n");
            string[] helped = NpcCrew.Credited(plan);
            if (helped.Length > 0)
                sb.Append("Who helped: ").Append(string.Join(", ", helped)).Append(".\n");
            sb.Append("Summary: ").Append(summary).Append('\n');
            var people = new List<string>();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(owner.Region, owner.Town))
                if (o.Key != owner.Key && o.Status != "dead" && people.Count < 16)
                    people.Add(o.Name + " (" + o.Occupation + ")");
            if (people.Count > 0)
                sb.Append("Townsfolk: ").Append(string.Join("; ", people.ToArray())).Append(".\n");
            sb.Append("Reply JSON: {\"result\":\"2-4 sentences: what came of it, what changed in ").Append(owner.Name)
              .Append("'s life and the town - concrete and believable\",")
              .Append("\"goal\":\"achieved | closer | none\",\"new_goal\":\"").Append(owner.Name).Append("'s next life goal if achieved, else empty\",")
              .Append("\"gold\":0-").Append(MaxGold).Append(" (reward from ").Append(owner.Name).Append(", within their purse; 0 if it is not about money),")
              .Append("\"standing\":0-").Append(MaxStanding).Append(" (how much the town's view of the player rises),")
              .Append("\"people\":[{\"name\":\"a townsperson from the list touched by this\",\"opinion\":-").Append(MaxOpinion).Append("..").Append(MaxOpinion)
              .Append(",\"why\":\"few words\"}] (0-").Append(MaxPeople).Append("),")
              .Append("\"news\":\"one line the town tells each other, or empty\",")
              .Append("\"next\":\"one sentence: what ").Append(owner.Name).Append(" hopes to do next with the player, or empty\"}");
            return sb.ToString();
        }

        static bool Apply(ActivePlan plan, NpcProfile owner, string text, int baseGold)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            fsData data;
            if (a < 0 || b <= a || !fsJsonParser.Parse(text.Substring(a, b - a + 1), out data).Succeeded || !data.IsDictionary)
                return false;
            Dictionary<string, fsData> d = data.AsDictionary;
            string result = Str(d, "result");
            if (result.Length == 0)
                return false;

            TownState town = NpcWorldStore.Town(plan.Region, plan.Town);
            var lines = new List<string> { result, "", OwnerLine(owner, 12) };

            string goal = Str(d, "goal").ToLowerInvariant();
            if (goal == "achieved")
            {
                // Reason: words alone never make a dream come true - close enough, the owner really tries; else it is a big step.
                string dream = owner.Goal, tried = NpcLife.Achieved(owner, town);
                lines.Add(tried.Length > 0 ? tried : owner.Name + " is much closer to " + (owner.Gender == "Male" ? "his" : "her") + " goal: " + dream + ".");
                NpcProfileStore.AddMemory(owner, tried.Length > 0 ? tried : "Thanks to the stranger I am much closer to my goal: " + dream + ".");
            }
            else if (goal == "closer")
            {
                NpcProfileStore.AddMemory(owner, "Thanks to the stranger I am closer to my goal: " + owner.Goal + ".");
                // Reason: "closer" must be real - progress the daily life acts on (a dreamer near the goal really tries).
                owner.GoalProgress = Mathf.Min(95, owner.GoalProgress + 20);
                lines.Add(owner.Name + " is closer to " + (owner.Gender == "Male" ? "his" : "her") + " goal: " + owner.Goal + ".");
            }

            int standing = Mathf.Clamp(Int(d, "standing"), 0, MaxStanding);
            if (standing > 0)
            {
                town.Standing = Mathf.Clamp(town.Standing + standing, -100, 100);
                lines.Add("Your name in " + plan.Town + " rises (+" + standing + ").");
            }

            fsData people;
            if (d.TryGetValue("people", out people) && people.IsList)
            {
                int n = 0;
                foreach (fsData item in people.AsList)
                {
                    if (!item.IsDictionary || n >= MaxPeople)
                        continue;
                    Dictionary<string, fsData> pd = item.AsDictionary;
                    NpcProfile o = NpcProfileStore.FindByName(plan.Region, plan.Town, Str(pd, "name"));
                    int change = Mathf.Clamp(Int(pd, "opinion"), -MaxOpinion, MaxOpinion);
                    if (o == null || o.Key == owner.Key || change == 0)
                        continue;
                    string why = Str(pd, "why");
                    o.Disposition = Mathf.Clamp(o.Disposition + change, -100, 100);
                    NpcProfileStore.AddMemory(o, "What the stranger did with " + owner.Name + " (" + plan.Goal + "): " + (why.Length > 0 ? why : "I heard of it") + ".");
                    lines.Add(o.Name + (change > 0 ? " thinks better of you (+" : " thinks worse of you (") + change + ")" + (why.Length > 0 ? ": " + why : "") + ".");
                    n++;
                }
            }

            string news = Str(d, "news");
            if (news.Length > 0)
            {
                NpcWorldStore.AddNews(plan.Region, plan.Town, NpcProfileStore.Clip(news, 160));
                lines.Add("The town says: \"" + NpcProfileStore.Clip(news, 160) + "\"");
            }

            int gold = Pay(owner, baseGold < 0 ? 0 : Mathf.Clamp(Int(d, "gold"), 0, Mathf.Max(baseGold, Mathf.Min(MaxGold, owner.Gold / 2))));
            if (gold > 0)
                lines.Add(owner.Name + " gives you " + gold + " gold.");

            string next = Str(d, "next");
            if (next.Length > 0)
            {
                NpcProfileStore.AddMemory(owner, "Next I want to ask the stranger: " + next);
                lines.Add("");
                lines.Add(owner.Name + " has more in mind: " + next);
            }
            NpcProfileStore.AddMemory(owner, "What came of it: " + NpcProfileStore.Clip(result, 200));
            NpcWorldStore.Record(town, "What came of it: " + NpcProfileStore.Clip(result, 200));
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            Show("Plan complete: " + plan.Goal, lines, plan);
            return true;
        }

        /// <summary>The result goes into the notebook and the story, and opens as a window once the HUD is up.</summary>
        static void Show(string title, List<string> lines, ActivePlan plan)
        {
            lines.RemoveAll(l => l == null);
            string body = string.Join("\n", lines.ToArray()).Trim();
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Plan result", plan.OwnerName + ", " + plan.Town, title + ". " + body.Replace("\n\n", " ").Replace("\n", " "));
            NpcHud.Say(title, 5f);
            waiting.Add(new[] { title, body });
        }

        /// <summary>Opens waiting results when no other window is up.</summary>
        public static void Tick()
        {
            if (waiting.Count == 0 || GameManager.IsGamePaused)
                return;
            var top = DaggerfallUI.UIManager.TopWindow;
            if (top != null && !(top is DaggerfallHUD))
                return;
            string[] r = waiting[0];
            waiting.RemoveAt(0);
            var rows = new List<string> { r[0].ToUpperInvariant(), "" };
            // Reason: the message box draws each row as-is; a long result sentence ran off the screen unread.
            foreach (string l in r[1].Split('\n'))
                rows.AddRange(l.Length == 0 ? new List<string> { "" } : NpcHud.Wrap(l));
            // #region agent log
            NpcHandover.Dbg("H35", "result window shown", "{\"title\":" + NpcHandover.Q(r[0]) + ",\"rows\":" + rows.Count + "}");
            // #endregion
            var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, top, true);
            box.SetText(rows.ToArray());
            box.ClickAnywhereToClose = true;
            box.Show();
        }

        public static void Reset()
        {
            waiting.Clear();
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString.Trim() : "";
        }

        static int Int(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v) || v == null) return 0;
            if (v.IsInt64) return (int)v.AsInt64;
            if (v.IsDouble) return (int)v.AsDouble;
            int n;
            return v.IsString && int.TryParse(v.AsString, out n) ? n : 0;
        }
    }
}
